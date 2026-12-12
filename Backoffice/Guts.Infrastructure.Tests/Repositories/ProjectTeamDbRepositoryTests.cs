using System.Linq;
using System.Threading.Tasks;
using Guts.Application;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Common;
using Guts.Domain.TopicAggregate.ProjectAggregate;
using Guts.Infrastructure.Repositories;
using Moq;
using NUnit.Framework;

namespace Guts.Infrastructure.Tests.Repositories;

[TestFixture]
internal class ProjectTeamDbRepositoryTests : RepositoryTestsBase
{
    private int _projectId;
    private int _teamId;
    private int _user1Id;
    private int _user2Id;

    [SetUp]
    public async Task SetUpSeedData()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync();
        var user1 = await Seeder.SeedUserAsync("Alice");
        var user2 = await Seeder.SeedUserAsync("Bob");

        _user1Id = user1.Id;
        _user2Id = user2.Id;

        var project = await Seeder.SeedProjectAsync(
            course.Id,
            period.Id,
            teams: ("Team Alpha", [_user1Id, _user2Id]));

        _projectId = project.Id;
        _teamId = project.Teams.First().Id;
    }

    [Test]
    public async Task GetByProjectWithUsersAsync_And_GetByUserAsync_ShouldReturnExpectedTeams()
    {
        await using var context = CreateDbContext();
        var repo = new ProjectTeamDbRepository(context);

        var byProject = await repo.GetByProjectWithUsersAsync(_projectId);
        Assert.That(byProject, Has.Count.EqualTo(1));
        Assert.That(byProject[0].TeamUsers, Has.Count.EqualTo(2));

        var byUser = await repo.GetByUserAsync(_user1Id);
        Assert.That(byUser, Has.Count.EqualTo(1));
        Assert.That(byUser[0].Id, Is.EqualTo(_teamId));
    }

    [Test]
    public async Task LoadByIdAsync_ShouldValidateIdAndLoadRelations()
    {
        await using var context = CreateDbContext();
        var repo = new ProjectTeamDbRepository(context);

        var loaded = await repo.LoadByIdAsync(_teamId);
        Assert.That(loaded.Project, Is.Not.Null);
        Assert.That(loaded.TeamUsers, Has.Count.EqualTo(2));

        await Assert.ThatAsync(async () => await repo.LoadByIdAsync(0), Throws.InstanceOf<ContractException>());
        await Assert.ThatAsync(async () => await repo.LoadByIdAsync(99999), Throws.InstanceOf<DataNotFoundException>());
    }

    [Test]
    public async Task AddUserToTeam_And_RemoveUserFromTeam_ShouldUpdateMembersAndCascadePeerAssessments()
    {
        var user3 = await Seeder.SeedUserAsync("Charlie");
        var projectAssessment = await Seeder.SeedProjectAssessmentAsync(_projectId);
        await Seeder.SeedProjectTeamAssessmentAsync(projectAssessment.Id, _teamId, (_user1Id, _user2Id));

        await using (var context = CreateDbContext())
        {
            var repo = new ProjectTeamDbRepository(context);
            await repo.AddUserToTeam(_teamId, user3.Id);
        }

        await using (var context = CreateDbContext())
        {
            var repo = new ProjectTeamDbRepository(context);
            var loaded = await repo.LoadByIdAsync(_teamId);
            Assert.That(loaded.TeamUsers, Has.Count.EqualTo(3));

            await repo.RemoveUserFromTeam(_teamId, _user1Id);

            await Assert.ThatAsync(async () => await repo.RemoveUserFromTeam(_teamId, 99999),
                Throws.InstanceOf<ContractException>());
        }

        await using (var context = CreateDbContext())
        {
            var repo = new ProjectTeamDbRepository(context);
            var loaded = await repo.LoadByIdAsync(_teamId);
            Assert.That(loaded.TeamUsers, Has.Count.EqualTo(2));
            Assert.That(context.PeerAssessments.ToList(), Is.Empty);

            var assessmentRepo = new ProjectTeamAssessmentDbRepository(context);
            var loadedAssessment = await assessmentRepo.LoadAsync(projectAssessment.Id, _teamId);
            Assert.That(loadedAssessment.Peers.Select(p => p.Id), Is.EquivalentTo([_user2Id, user3.Id]));
        }
    }

    [Test]
    public async Task RemoveUserFromTeam_And_AddUserToTeam_WhenTeamAssessmentIsComplete_ShouldPreservePeersAndPeerAssessments()
    {
        var user3 = await Seeder.SeedUserAsync("Charlie");
        var projectAssessment = await Seeder.SeedProjectAssessmentAsync(_projectId);
        await Seeder.SeedProjectTeamAssessmentAsync(projectAssessment.Id, _teamId);

        await using (var context = CreateDbContext())
        {
            var assessmentRepo = new ProjectTeamAssessmentDbRepository(context);
            var loadedAssessment = await assessmentRepo.LoadAsync(projectAssessment.Id, _teamId);
            loadedAssessment.AddOrUpdatePeerAssessment(_user1Id, _user1Id, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, "");
            loadedAssessment.AddOrUpdatePeerAssessment(_user1Id, _user2Id, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, "");
            loadedAssessment.AddOrUpdatePeerAssessment(_user2Id, _user1Id, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, "");
            loadedAssessment.AddOrUpdatePeerAssessment(_user2Id, _user2Id, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, Domain.ValueObjects.AssessmentScore.Average, "");
            await assessmentRepo.UpdateAsync(loadedAssessment);
        }

        await using (var context = CreateDbContext())
        {
            var teamRepo = new ProjectTeamDbRepository(context);
            await teamRepo.RemoveUserFromTeam(_teamId, _user1Id);
            await teamRepo.AddUserToTeam(_teamId, user3.Id);
        }

        await using (var context = CreateDbContext())
        {
            var assessmentRepo = new ProjectTeamAssessmentDbRepository(context);
            var loadedAssessment = await assessmentRepo.LoadAsync(projectAssessment.Id, _teamId);
            Assert.That(loadedAssessment.IsComplete, Is.True);
            Assert.That(loadedAssessment.PeerAssessments, Has.Count.EqualTo(4));
            Assert.That(loadedAssessment.Peers.Select(p => p.Id), Is.EquivalentTo([_user1Id, _user2Id]));
        }
    }

    [Test]
    public async Task GenerateTeamsForProject_WhenPersistingMultipleGeneratedTeams_ShouldSaveAllTeamsWithoutError()
    {
        int courseId;
        await using (var seedLookupContext = CreateDbContext())
        {
            var seededProject = await seedLookupContext.Projects.FindAsync(_projectId);
            courseId = seededProject!.CourseId;
        }

        await using (var context = CreateDbContext())
        {
            var service = CreateProjectService(context);
            await service.GenerateTeamsForProject(courseId, "Proj1", "Test", 7, 10);
        }

        await using (var overlappingContext = CreateDbContext())
        {
            var service = CreateProjectService(overlappingContext);
            await service.GenerateTeamsForProject(courseId, "Proj1", "Test", 9, 11);
        }

        await using (var verifyContext = CreateDbContext())
        {
            var teamRepo = new ProjectTeamDbRepository(verifyContext);
            var allTeams = await teamRepo.GetByProjectWithUsersAsync(_projectId);
            Assert.That(
                allTeams.Select(t => t.Name),
                Is.EquivalentTo(["Team Alpha", "Test 07", "Test 08", "Test 09", "Test 10", "Test 11"]));
        }
    }

    private static ProjectService CreateProjectService(GutsContext context)
    {
        return new ProjectService(
            new ProjectDbRepository(context),
            new CourseDbRepository(context),
            new PeriodDbRepository(context),
            new TopicDbRepository(context),
            new ProjectTeamDbRepository(context),
            Mock.Of<ISolutionFileRepository>(),
            Mock.Of<IAssignmentService>(),
            Mock.Of<IProjectAssessmentRepository>(),
            Mock.Of<IProjectAssessmentFactory>(),
            Mock.Of<ITestRunRepository>(),
            new ProjectTeamAssessmentDbRepository(context));
    }
}

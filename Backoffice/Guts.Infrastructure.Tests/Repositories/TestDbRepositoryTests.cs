using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Converters;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Infrastructure.Repositories;
using Moq;
using NUnit.Framework;

namespace Guts.Infrastructure.Tests.Repositories;

[TestFixture]
internal class TestDbRepositoryTests : RepositoryTestsBase
{
    [Test]
    public async Task FindByAssignmentId_ShouldReturnTestsOfAssignment()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync();
        var chapter = await Seeder.SeedChapterAsync(course.Id, period.Id, "Ch1", "Chapter 1", "Ex1", "Test_A", "Test_B");
        var assignmentId = chapter.Assignments.First().Id;

        await using var context = CreateDbContext();
        var repo = new TestDbRepository(context);

        var tests = await repo.FindByAssignmentId(assignmentId);
        Assert.That(tests.Select(t => t.TestName), Is.EquivalentTo(["Test_A", "Test_B"]));
    }

    [Test]
    public async Task LoadOrCreateTestsForAssignmentAsync_WhenTrackedAssignmentAddsMultipleTests_ShouldPersistAllTestsWithoutError()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync();
        var chapter = await Seeder.SeedChapterAsync(course.Id, period.Id, "Ch1", "Chapter 1", assignmentCode: null);

        int assignmentId;
        await using (var createContext = CreateDbContext())
        {
            var service = CreateAssignmentService(createContext);
            var assignment = await service.GetOrCreateAssignmentAsync(chapter.Id, "ExNew");
            assignmentId = assignment.Id;

            await service.LoadOrCreateTestsForAssignmentAsync(assignment, ["Test_1", "Test_2", "Test_3"]);
            Assert.That(assignment.Tests.All(t => t.Id > 0), Is.True);
        }

        await using (var updateContext = CreateDbContext())
        {
            var assignmentRepo = new AssignmentDbRepository(updateContext);
            var service = CreateAssignmentService(updateContext);
            var trackedAssignment = await assignmentRepo.GetSingleAsync(chapter.Id, "ExNew");

            await service.LoadOrCreateTestsForAssignmentAsync(trackedAssignment, ["Test_2", "Test_3", "Test_4", "Test_5"]);
            Assert.That(trackedAssignment.Tests.All(t => t.Id > 0), Is.True);
        }

        await using (var verifyContext = CreateDbContext())
        {
            var testRepo = new TestDbRepository(verifyContext);
            var persistedTests = await testRepo.FindByAssignmentId(assignmentId);
            Assert.That(
                persistedTests.Select(t => t.TestName),
                Is.EquivalentTo(["Test_1", "Test_2", "Test_3", "Test_4", "Test_5"]));
        }
    }

    private static AssignmentService CreateAssignmentService(GutsContext context)
    {
        return new AssignmentService(
            new AssignmentDbRepository(context),
            Mock.Of<ITopicService>(),
            new TestDbRepository(context),
            Mock.Of<ITestResultRepository>(),
            Mock.Of<ITestRunRepository>(),
            Mock.Of<ISolutionFileRepository>(),
            Mock.Of<IAssignmentWithResultsConverter>());
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Dtos.Gamification;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Common;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.CourseAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.GamificationAggregate.Competitions;
using Guts.Domain.GamificationAggregate.Configuration;
using Guts.Domain.GamificationAggregate.Profiles;
using Guts.Domain.PeriodAggregate;
using Guts.Domain.ProjectTeamAggregate;
using Guts.Domain.TestAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate.ChapterAggregate;
using Guts.Domain.TopicAggregate.ProjectAggregate;
using Guts.Domain.UserAggregate;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;

namespace Guts.Application.Tests.Services;

[TestFixture]
public class GamificationServiceTests
{
    private GamificationService _service;
    private Mock<IStudentCourseProfileRepository> _studentCourseProfileRepositoryMock;
    private Mock<ICourseGamificationConfigRepository> _courseGamificationConfigRepositoryMock;
    private Mock<ICourseClassGroupRepository> _courseClassGroupRepositoryMock;
    private Mock<ICourseRepository> _courseRepositoryMock;
    private Mock<IProjectTeamRepository> _projectTeamRepositoryMock;
    private Mock<IAssignmentRepository> _assignmentRepositoryMock;
    private Mock<IPeriodRepository> _periodRepositoryMock;
    private Mock<IStudentCourseProfileFactory> _studentCourseProfileFactoryMock;
    private Mock<ICourseClassGroupFactory> _courseClassGroupFactoryMock;
    private Mock<IAssignmentAuthenticityService> _authenticityServiceMock;
    private Mock<ILogger<GamificationService>> _loggerMock;

    private Mock<IPeriod> _periodMock;

    [SetUp]
    public void Setup()
    {
        _studentCourseProfileRepositoryMock = new Mock<IStudentCourseProfileRepository>();
        _courseGamificationConfigRepositoryMock = new Mock<ICourseGamificationConfigRepository>();
        _courseClassGroupRepositoryMock = new Mock<ICourseClassGroupRepository>();
        _courseRepositoryMock = new Mock<ICourseRepository>();
        _projectTeamRepositoryMock = new Mock<IProjectTeamRepository>();
        _assignmentRepositoryMock = new Mock<IAssignmentRepository>();
        _periodRepositoryMock = new Mock<IPeriodRepository>();
        _studentCourseProfileFactoryMock = new Mock<IStudentCourseProfileFactory>();
        _courseClassGroupFactoryMock = new Mock<ICourseClassGroupFactory>();
        _authenticityServiceMock = new Mock<IAssignmentAuthenticityService>();
        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(
                It.IsAny<Assignment>(),
                It.IsAny<int>(),
                It.IsAny<IReadOnlySet<int>>(),
                It.IsAny<DateTime?>()))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(
                IsCompleted: true,
                IsAuthentic: true,
                CodeChangeRunsCount: 2,
                ProgressRunsCount: 2,
                ElapsedTime: TimeSpan.FromMinutes(10),
                FirstActivityUtc: DateTime.UtcNow.AddMinutes(-10),
                FirstCompletionUtc: DateTime.UtcNow,
                UsedFallbackProgressCount: false));
        _authenticityServiceMock
            .Setup(s => s.GetCourseTopicsWithAssignmentsAndTestsAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync([]);
        _loggerMock = new Mock<ILogger<GamificationService>>();
        _loggerMock.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

        _periodMock = new Mock<IPeriod>();
        _periodMock.SetupGet(p => p.Id).Returns(1);
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(It.IsAny<int?>())).ReturnsAsync(_periodMock.Object);

        _service = new GamificationService(
            _studentCourseProfileRepositoryMock.Object,
            _courseGamificationConfigRepositoryMock.Object,
            _courseClassGroupRepositoryMock.Object,
            _courseRepositoryMock.Object,
            _projectTeamRepositoryMock.Object,
            _assignmentRepositoryMock.Object,
            _periodRepositoryMock.Object,
            _studentCourseProfileFactoryMock.Object,
            _courseClassGroupFactoryMock.Object,
            _authenticityServiceMock.Object,
            _loggerMock.Object);
    }

    [Test]
    public async Task ProcessTestRunAsync_NoPassedTests_ShouldDoNothing()
    {
        var testRun = new TestRun
        {
            TestResults = (List<TestResult>)[new() { Passed = false }]
        };

        await _service.ProcessTestRunAsync(testRun);

        _assignmentRepositoryMock.Verify(r => r.GetSingleWithTestsAndCourseAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task ProcessTestRunAsync_AssignmentCompleted_FirstStudent_ShouldAwardQuickBonusAndSpeedDemonBadge()
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 5;

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc),
            TestResults = (List<TestResult>)[new() { TestId = 101, Passed = true }]
        };

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = 7,
            Topic = chapter,
            Tests = (List<Test>)[new() { Id = 101 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsBadgesEnabled = true,
                IsWeeklyStreakEnabled = true
            });

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);

        // 0 students have completed it before => this student is 1st!
        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(assignmentId, courseId, periodId))
            .ReturnsAsync(0);

        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(7))
            .ReturnsAsync((List<Assignment>)
                [assignment, new() { Id = 99, Tests = (List<Test>)[new() { Id = 202 }] }]);

        await _service.ProcessTestRunAsync(testRun);

        // 10 XP (pass test) + 20 XP (FirstSpark) + 50 XP (assignment bonus) + 20 XP (FirstVictory) + 50 XP (quick bonus for 1st) + 60 XP (SpeedDemon) = 210 XP
        Assert.That(profile.TotalXp, Is.EqualTo(210));
        Assert.That(profile.Badges.Any(b => b.Badge == Badge.SpeedDemon), Is.True);
        Assert.That(profile.Events.Any(e => e.EventType == GamificationEventType.AssignmentCompletedQuickly && e.XpEarned == 50), Is.True);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile), Times.Once);
    }

    [TestCase(2026, 11, 16, 23, 30, true, false, TestName = "ProcessTestRunAsync_CET_00_30_ShouldAwardNightOwl")]
    [TestCase(2026, 11, 17, 4, 30, false, true, TestName = "ProcessTestRunAsync_CET_05_30_ShouldAwardEarlyBird")]
    [TestCase(2026, 11, 17, 7, 30, false, false, TestName = "ProcessTestRunAsync_CET_08_30_ShouldAwardNeither")]
    public async Task ProcessTestRunAsync_UtcTestRunAtLocalBoundary_ShouldEvaluateTimeBadgesInLocalTime(
        int utcYear,
        int utcMonth,
        int utcDay,
        int utcHour,
        int utcMinute,
        bool expectNightOwl,
        bool expectEarlyBird)
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 5;

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = new DateTime(utcYear, utcMonth, utcDay, utcHour, utcMinute, 0, DateTimeKind.Utc),
            TestResults = (List<TestResult>)[new() { TestId = 101, Passed = true }]
        };

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = 7,
            Topic = chapter,
            Tests = (List<Test>)[new() { Id = 101 }, new() { Id = 102 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsBadgesEnabled = true,
                IsWeeklyStreakEnabled = true
            });

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);

        await _service.ProcessTestRunAsync(testRun);

        Assert.That(profile.Badges.Any(b => b.Badge == Badge.NightOwl), Is.EqualTo(expectNightOwl));
        Assert.That(profile.Badges.Any(b => b.Badge == Badge.EarlyBird), Is.EqualTo(expectEarlyBird));
    }

    [Test]
    public async Task ProcessTestRunAsync_ComponentAllTestsGreenAndAllTeamMembersContributed_ShouldAwardTeamSynergyBonusToAllMembers()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int projectId = 20;
        const int componentId = 50;
        const int user1Id = 10;
        const int user2Id = 20;
        var now = DateTime.UtcNow;

        var project = new Project(projectId) { CourseId = courseId, PeriodId = periodId };
        var component = new Assignment
        {
            Id = componentId,
            TopicId = projectId,
            Topic = project,
            Tests = (List<Test>)[new() { Id = 1 }, new() { Id = 2 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(componentId)).ReturnsAsync(component);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsTeamSynergyEnabled = true,
                IsBadgesEnabled = true
            });

        var teamMock = new Mock<IProjectTeam>();
        teamMock.SetupGet(t => t.ProjectId).Returns(projectId);
        teamMock.SetupGet(t => t.TeamUsers).Returns((List<IProjectTeamUser>)
        [
            new ProjectTeamUser { UserId = user1Id },
            new ProjectTeamUser { UserId = user2Id }
        ]);
        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(user1Id))
            .ReturnsAsync((List<IProjectTeam>)[teamMock.Object]);

        // User 2 already passed test 1 earlier
        var profile2 = new StudentCourseProfile(user2Id, courseId, periodId);
        profile2.AwardPassedTestXp(1, now.AddHours(-1));

        // User 1 profile (already passed test 1 earlier, now submitting test run that passes test 2 to make all tests green)
        var profile1 = new StudentCourseProfile(user1Id, courseId, periodId);
        profile1.AwardPassedTestXp(1, now.AddHours(-1));

        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(projectId))
            .ReturnsAsync((List<Assignment>)[component]);
        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(componentId, courseId, periodId))
            .ReturnsAsync(0);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user1Id, courseId, periodId)).ReturnsAsync(profile1);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user2Id, courseId, periodId)).ReturnsAsync(profile2);

        var testRun = new TestRun
        {
            AssignmentId = componentId,
            UserId = user1Id,
            CreateDateTime = now,
            TestResults = (List<TestResult>)[new() { TestId = 2, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        // Both members should have received TeamSynergy bonus (+30 XP) and TeamPowerhouse badge
        Assert.That(profile1.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy && e.TargetId == componentId), Is.True);
        Assert.That(profile1.Badges.Any(b => b.Badge == Badge.TeamPowerhouse), Is.True);

        Assert.That(profile2.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy && e.TargetId == componentId), Is.True);
        Assert.That(profile2.Badges.Any(b => b.Badge == Badge.TeamPowerhouse), Is.True);

        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile2), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile1), Times.Once);
    }

    [Test]
    public async Task ProcessTestRunAsync_ComponentAllTestsGreen_ButOneMemberHasZeroTests_ShouldNotAwardTeamSynergyBonus()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int projectId = 20;
        const int componentId = 50;
        const int user1Id = 10;
        const int user2Id = 20;
        var now = DateTime.UtcNow;

        var project = new Project(projectId) { CourseId = courseId, PeriodId = periodId };
        var component = new Assignment
        {
            Id = componentId,
            TopicId = projectId,
            Topic = project,
            Tests = (List<Test>)[new() { Id = 1 }, new() { Id = 2 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(componentId)).ReturnsAsync(component);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsTeamSynergyEnabled = true,
                IsBadgesEnabled = true
            });

        var teamMock = new Mock<IProjectTeam>();
        teamMock.SetupGet(t => t.ProjectId).Returns(projectId);
        teamMock.SetupGet(t => t.TeamUsers).Returns((List<IProjectTeamUser>)
        [
            new ProjectTeamUser { UserId = user1Id },
            new ProjectTeamUser { UserId = user2Id }
        ]);
        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(user1Id))
            .ReturnsAsync((List<IProjectTeam>)[teamMock.Object]);

        // User 2 has NO tests passed for this component
        var profile2 = new StudentCourseProfile(user2Id, courseId, periodId);

        // User 1 passes BOTH tests 1 and 2 alone
        var profile1 = new StudentCourseProfile(user1Id, courseId, periodId);
        profile1.AwardPassedTestXp(1, now.AddHours(-1));

        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(projectId))
            .ReturnsAsync((List<Assignment>)[component]);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user1Id, courseId, periodId)).ReturnsAsync(profile1);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user2Id, courseId, periodId)).ReturnsAsync(profile2);

        var testRun = new TestRun
        {
            AssignmentId = componentId,
            UserId = user1Id,
            CreateDateTime = now,
            TestResults = (List<TestResult>)[new() { TestId = 2, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        // Team Synergy MUST NOT be awarded because user 2 has made 0 tests green!
        Assert.That(profile1.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        Assert.That(profile2.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile2), Times.Never);
    }

    [Test]
    public async Task ProcessTestRunAsync_NotAllComponentTestsGreen_ShouldNotAwardTeamSynergyBonus()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int projectId = 20;
        const int componentId = 50;
        const int user1Id = 10;
        const int user2Id = 20;
        var now = DateTime.UtcNow;

        var project = new Project(projectId) { CourseId = courseId, PeriodId = periodId };
        // Component has 3 tests, but only tests 1 and 2 are passed
        var component = new Assignment
        {
            Id = componentId,
            TopicId = projectId,
            Topic = project,
            Tests = (List<Test>)[new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(componentId)).ReturnsAsync(component);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsTeamSynergyEnabled = true,
                IsBadgesEnabled = true
            });

        var teamMock = new Mock<IProjectTeam>();
        teamMock.SetupGet(t => t.ProjectId).Returns(projectId);
        teamMock.SetupGet(t => t.TeamUsers).Returns((List<IProjectTeamUser>)
        [
            new ProjectTeamUser { UserId = user1Id },
            new ProjectTeamUser { UserId = user2Id }
        ]);
        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(user1Id))
            .ReturnsAsync((List<IProjectTeam>)[teamMock.Object]);

        var profile2 = new StudentCourseProfile(user2Id, courseId, periodId);
        profile2.AwardPassedTestXp(1, now.AddHours(-1));

        var profile1 = new StudentCourseProfile(user1Id, courseId, periodId);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user1Id, courseId, periodId)).ReturnsAsync(profile1);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user2Id, courseId, periodId)).ReturnsAsync(profile2);

        var testRun = new TestRun
        {
            AssignmentId = componentId,
            UserId = user1Id,
            CreateDateTime = now,
            TestResults = (List<TestResult>)[new() { TestId = 2, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        // Test 3 is not green -> no team synergy bonus!
        Assert.That(profile1.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        Assert.That(profile2.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
    }

    [Test]
    public async Task ProcessTestRunAsync_TeamSynergyDisabled_ShouldNotAwardTeamSynergyBonus()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int projectId = 20;
        const int componentId = 50;
        const int user1Id = 10;
        const int user2Id = 20;
        var now = DateTime.UtcNow;

        var project = new Project(projectId) { CourseId = courseId, PeriodId = periodId };
        var component = new Assignment
        {
            Id = componentId,
            TopicId = projectId,
            Topic = project,
            Tests = (List<Test>)[new() { Id = 1 }, new() { Id = 2 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(componentId)).ReturnsAsync(component);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsTeamSynergyEnabled = false,
                IsBadgesEnabled = true
            });

        var profile2 = new StudentCourseProfile(user2Id, courseId, periodId);
        profile2.AwardPassedTestXp(1, now.AddHours(-1));
        var profile1 = new StudentCourseProfile(user1Id, courseId, periodId);
        profile1.AwardPassedTestXp(1, now.AddHours(-1));

        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(projectId))
            .ReturnsAsync((List<Assignment>)[component]);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user1Id, courseId, periodId)).ReturnsAsync(profile1);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user2Id, courseId, periodId)).ReturnsAsync(profile2);

        var testRun = new TestRun
        {
            AssignmentId = componentId,
            UserId = user1Id,
            CreateDateTime = now,
            TestResults = (List<TestResult>)[new() { TestId = 2, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        _projectTeamRepositoryMock.Verify(r => r.GetByUserAsync(It.IsAny<int>()), Times.Never);
        Assert.That(profile1.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        Assert.That(profile2.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
    }

    [Test]
    public async Task ProcessTestRunAsync_AssignmentTopicIsNull_ShouldSkipProcessing()
    {
        const int assignmentId = 42;
        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = 5,
            CreateDateTime = DateTime.UtcNow,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };

        var assignment = new Assignment
        {
            Id = assignmentId,
            Topic = null
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);

        await _service.ProcessTestRunAsync(testRun);

        _courseGamificationConfigRepositoryMock.Verify(r => r.GetByCourseIdAsync(It.IsAny<int>()), Times.Never);
        _studentCourseProfileRepositoryMock.Verify(r => r.GetByUserCourseAndPeriodAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenUserHasNoTeamForTopic_ShouldNotAwardTeamSynergyBonus()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int chapterId = 20;
        const int assignmentId = 50;
        const int user1Id = 10;
        const int user2Id = 20;
        var now = DateTime.UtcNow;

        var chapter = new Chapter { Id = chapterId, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = chapterId,
            Topic = chapter,
            Tests = (List<Test>)[new() { Id = 1 }, new() { Id = 2 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(chapterId)).ReturnsAsync((List<Assignment>)
            [assignment]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsTeamSynergyEnabled = true,
                IsBadgesEnabled = true
            });

        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(user1Id))
            .ReturnsAsync((List<IProjectTeam>)[]);

        var profile2 = new StudentCourseProfile(user2Id, courseId, periodId);
        profile2.AwardPassedTestXp(1, now.AddHours(-1));
        var profile1 = new StudentCourseProfile(user1Id, courseId, periodId);
        profile1.AwardPassedTestXp(1, now.AddHours(-1));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user1Id, courseId, periodId)).ReturnsAsync(profile1);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(user2Id, courseId, periodId)).ReturnsAsync(profile2);

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = user1Id,
            CreateDateTime = now,
            TestResults = (List<TestResult>)[new() { TestId = 2, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        _projectTeamRepositoryMock.Verify(r => r.GetByUserAsync(user1Id), Times.Once);
        Assert.That(profile1.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        Assert.That(profile2.Events.Any(e => e.EventType == GamificationEventType.TeamSynergy), Is.False);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile2), Times.Never);
    }

    [Test]
    public async Task EnrollStudentAsync_ValidDto_ShouldEnrollAndReturnProfileDto()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId)).ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>())).ReturnsAsync((StudentCourseProfile p) => p);
        var classGroup = new CourseClassGroup("1TIN-C", courseId, periodId) { Id = 3 };
        _courseClassGroupRepositoryMock.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(classGroup);

        var enrollDto = new EnrollStudentDto
        {
            ShowInLeaderBoard = true,
            UsePseudonym = true,
            Pseudonym = "ApexDev",
            Avatar = "SyntaxFox",
            ClassGroupId = 3
        };

        var result = await _service.EnrollStudentAsync(userId, courseId, enrollDto, periodId);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.ShowInLeaderBoard, Is.True);
        Assert.That(result.Pseudonym, Is.EqualTo("ApexDev"));
        Assert.That(result.Avatar, Is.EqualTo("SyntaxFox"));
        Assert.That(result.ClassGroupId, Is.EqualTo(3));
        Assert.That(result.ClassGroupName, Is.EqualTo("1TIN-C"));
        Assert.That(result.FirstName, Is.EqualTo("Bob"));
        Assert.That(result.LastName, Is.EqualTo("Builder"));
    }

    [Test]
    public async Task GetClassGroupLeaderboardAsync_ShouldCalculateSteppedClassScoreAndIncludeOptedOutStudents()
    {
        const int courseId = 10;
        const int periodId = 1;

        var groupA = new CourseClassGroup("1TIN-A", courseId, periodId) { Id = 1 };
        var groupB = new CourseClassGroup("1TIN-B", courseId, periodId) { Id = 2 };

        _courseClassGroupRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<CourseClassGroup>)[groupA, groupB]);

        var now = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        var student1 = new StudentCourseProfile(101, courseId, periodId) { Id = 1 };
        student1.Enroll(true, "Student1", "CodeCat", 1, true);
        student1.AwardAssignmentBonus(1, now); // +50 XP + 20 FirstVictory = 70 XP -> rank 2 in groupA (100% weight) -> 5 + 70 = 75

        var student2 = new StudentCourseProfile(102, courseId, periodId) { Id = 2 };
        student2.Enroll(false, "Student2", "CodeCat", 1, true); // ShowInLeaderBoard = false still contributes to class!
        student2.AwardChapterBonus(1, now); // +100 XP + 60 CleanSweep = 160 XP -> rank 1 in groupA (100% weight) -> 5 + 160 = 165

        var student3 = new StudentCourseProfile(103, courseId, periodId) { Id = 3 };
        student3.Enroll(true, "Student3", "CodeCat", 2, true);
        student3.AwardPassedTestXp(1, now); // +10 XP + 20 FirstSpark = 30 XP -> rank 1 in groupB (100% weight) -> 5 + 30 = 35

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[student1, student2, student3]);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsClassCompetitionEnabled = true });

        var result = await _service.GetClassGroupLeaderboardAsync(courseId, periodId, currentUserId: 101);

        Assert.That(result.Count, Is.EqualTo(2));
        Assert.That(result[0].ClassGroupName, Is.EqualTo("1TIN-A"));
        Assert.That(result[0].Rank, Is.EqualTo(1));
        Assert.That(result[0].StudentCount, Is.EqualTo(2));
        Assert.That(result[0].TotalXp, Is.EqualTo(230));
        Assert.That(result[0].ClassScore, Is.EqualTo(240));
        Assert.That(result[0].IsCurrentUserClass, Is.True);
        Assert.That(result[0].CurrentUserContribution, Is.EqualTo(75));

        Assert.That(result[1].ClassGroupName, Is.EqualTo("1TIN-B"));
        Assert.That(result[1].Rank, Is.EqualTo(2));
        Assert.That(result[1].ClassScore, Is.EqualTo(35));
        Assert.That(result[1].IsCurrentUserClass, Is.False);
        Assert.That(result[1].CurrentUserContribution, Is.Null);
    }

    [Test]
    public void AddCourseClassGroupAsync_DuplicateName_ShouldThrowContractException()
    {
        const int courseId = 10;
        const int periodId = 1;
        const string className = "1TIN-A";

        _courseClassGroupRepositoryMock.Setup(r => r.GetByNameAsync(courseId, periodId, className))
            .ReturnsAsync(new CourseClassGroup(className, courseId, periodId));

        Assert.ThrowsAsync<ContractException>(async () =>
            await _service.AddCourseClassGroupAsync(courseId, className, periodId));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_ShouldCalculateRecentGainsAndRecordVisit()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var previousVisit = DateTime.UtcNow.AddDays(-2);
        profile.RecordLeaderboardVisit(previousVisit);

        profile.AwardPassedTestXp(1, previousVisit.AddDays(-1));
        profile.AwardAssignmentBonus(10, previousVisit.AddDays(1));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.RecentGains, Is.Not.Null);
        Assert.That(result.RecentGains.PreviousVisitDate, Is.EqualTo(previousVisit));
        Assert.That(result.RecentGains.TotalXpGained, Is.EqualTo(70)); // 50 (AssignmentCompleted) + 20 (FirstVictory)
        Assert.That(result.RecentGains.Events.Count, Is.EqualTo(2));
        Assert.That(result.RecentGains.Events.Any(e => e.Description == "Authentic completion bonus" && e.XpEarned == 50), Is.True);
        Assert.That(result.RecentGains.Events.Any(e => e.Description == "Earned badge: First Victory" && e.XpEarned == 20), Is.True);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.Is<StudentCourseProfile>(p => p.LastLeaderboardVisitDate.HasValue && p.LastLeaderboardVisitDate.Value > previousVisit)), Times.Once);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenLastVisitWithin10Minutes_ShouldNotUpdateLeaderboardVisitDate()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var previousVisit = DateTime.UtcNow.AddMinutes(-5);
        profile.RecordLeaderboardVisit(previousVisit);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.LastLeaderboardVisitDate, Is.EqualTo(previousVisit));
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenGamificationDisabled_ShouldSkipProcessing()
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = 5,
            CreateDateTime = DateTime.UtcNow,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };

        var chapter = new Chapter { CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment { Id = assignmentId, Topic = chapter };
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = false });

        await _service.ProcessTestRunAsync(testRun);

        _studentCourseProfileRepositoryMock.Verify(r => r.GetByUserCourseAndPeriodAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task GetWeeklySprintLeaderboardAsync_WhenDisabled_ShouldReturnEmptyList()
    {
        const int courseId = 10;
        const int periodId = 1;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsWeeklyStreakEnabled = false });

        var result = await _service.GetWeeklySprintLeaderboardAsync(courseId, periodId);

        Assert.That(result, Is.Empty);
        _studentCourseProfileRepositoryMock.Verify(r => r.GetForWeeklySprintLeaderboardAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_WhenDisabled_ShouldReturnEmptyList()
    {
        const int courseId = 10;
        const int periodId = 1;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = false });

        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, periodId);

        Assert.That(result.Entries, Is.Empty);
        _studentCourseProfileRepositoryMock.Verify(r => r.GetForLeaderboardByCourseAndPeriodAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task GetClassGroupLeaderboardAsync_WhenDisabled_ShouldReturnEmptyList()
    {
        const int courseId = 10;
        const int periodId = 1;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsClassCompetitionEnabled = false });

        var result = await _service.GetClassGroupLeaderboardAsync(courseId, periodId);

        Assert.That(result, Is.Empty);
        _courseClassGroupRepositoryMock.Verify(r => r.GetByCourseAndPeriodAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_ShouldAwardSprintGoldAndRankBadges_OnlyIfXpGreaterThanZero()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var eventTime = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);
        var weekendEventTime = new DateTime(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        var s1 = new StudentCourseProfile(1, courseId, periodId);
        s1.AwardPassedTestXp(101, eventTime);
        s1.AwardAssignmentBonus(201, eventTime);

        var s2 = new StudentCourseProfile(2, courseId, periodId);
        s2.AwardAssignmentBonus(202, eventTime);

        var s3 = new StudentCourseProfile(3, courseId, periodId);
        s3.AwardPassedTestXp(103, eventTime);
        s3.AwardPassedTestXp(104, eventTime);
        s3.AwardPassedTestXp(105, eventTime);
        s3.AwardPassedTestXp(106, eventTime);

        var s4 = new StudentCourseProfile(4, courseId, periodId);
        s4.AwardPassedTestXp(107, eventTime);
        s4.AwardPassedTestXp(108, eventTime);
        s4.AwardPassedTestXp(109, eventTime);

        var s5 = new StudentCourseProfile(5, courseId, periodId);
        s5.AwardPassedTestXp(110, eventTime);

        var s6ZeroXp = new StudentCourseProfile(6, courseId, periodId);

        var s7WeekendXp = new StudentCourseProfile(7, courseId, periodId);
        s7WeekendXp.AwardAssignmentBonus(207, weekendEventTime);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[s1, s2, s3, s4, s5, s6ZeroXp, s7WeekendXp]);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        Assert.That(s1.Badges.Any(b => b.Badge == Badge.SprintGold), Is.True);
        Assert.That(s1.Badges.Any(b => b.Badge == Badge.SprintSilver), Is.True);
        Assert.That(s1.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.True);
        Assert.That(s1.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.True);
        Assert.That(s1.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.True);
        Assert.That(s1.Badges.First(b => b.Badge == Badge.SprintGold).EarnedAt,
            Is.EqualTo(new DateTime(2026, 10, 23, 23, 59, 59, DateTimeKind.Utc)));

        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintGold), Is.False);
        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintSilver), Is.True);
        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.True);
        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.True);
        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.True);

        Assert.That(s3.Badges.Any(b => b.Badge == Badge.SprintGold), Is.False);
        Assert.That(s3.Badges.Any(b => b.Badge == Badge.SprintSilver), Is.False);
        Assert.That(s3.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.True);
        Assert.That(s3.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.True);
        Assert.That(s3.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.True);

        Assert.That(s4.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.False);
        Assert.That(s4.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.True);
        Assert.That(s4.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.True);

        Assert.That(s5.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.False);
        Assert.That(s5.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.True);

        Assert.That(s6ZeroXp.Badges.Any(b => b.Badge == Badge.SprintGold), Is.False);
        Assert.That(s6ZeroXp.Badges.Any(b => b.Badge == Badge.SprintSilver), Is.False);
        Assert.That(s6ZeroXp.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.False);
        Assert.That(s6ZeroXp.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.False);
        Assert.That(s6ZeroXp.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.False);

        Assert.That(s7WeekendXp.Badges.Any(b => b.Badge == Badge.SprintGold), Is.False);
        Assert.That(s7WeekendXp.Badges.Any(b => b.Badge == Badge.SprintSilver), Is.False);
        Assert.That(s7WeekendXp.Badges.Any(b => b.Badge == Badge.SprintBronze), Is.False);
        Assert.That(s7WeekendXp.Badges.Any(b => b.Badge == Badge.SprintTop4), Is.False);
        Assert.That(s7WeekendXp.Badges.Any(b => b.Badge == Badge.SprintTop5), Is.False);

        _studentCourseProfileRepositoryMock.Verify(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()), Times.Once);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenGamificationDisabled_ShouldNotAwardBadges()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = false,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        _studentCourseProfileRepositoryMock.Verify(r => r.GetForWeeklySprintLeaderboardAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenCourseConfigIsNull_ShouldNotAwardBadgesAndNotQueryProfiles()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync((CourseGamificationConfig)null);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        _studentCourseProfileRepositoryMock.Verify(r => r.GetForWeeklySprintLeaderboardAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenLoadedProfilesHaveEmptyEvents_ReproducingProductionZeroBadgesAwarded()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        // Profiles with TotalXp in DB but NO Events loaded (exactly what GetForLeaderboardByCourseAndPeriodAsync returned in production)
        var s1WithoutEvents = new StudentCourseProfile(1, courseId, periodId);
        s1WithoutEvents.Enroll(true, "Hero", "Wizard", null, false);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[s1WithoutEvents]);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        // No badges awarded because weekly XP was evaluated to 0 due to missing Events navigation property
        Assert.That(s1WithoutEvents.Badges.Count, Is.Zero);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("0 weekly sprint badges awarded")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()),
            Times.AtLeastOnce);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenGamificationEnabled_ShouldLogBadgeCountPerCourse()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var eventTime = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        var s1 = new StudentCourseProfile(1, courseId, periodId);
        s1.AwardPassedTestXp(101, eventTime);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[s1]);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("weekly sprint badges awarded")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()),
            Times.AtLeastOnce);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenRunTwice_ShouldBeIdempotentAndNotAwardDuplicateBadges()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var eventTime = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        var s1 = new StudentCourseProfile(1, courseId, periodId);
        s1.AwardPassedTestXp(101, eventTime);
        int initialBadges = s1.Badges.Count;

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[s1]);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        // First run: awards 5 badges to s1
        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);
        int badgeCountAfterFirstRun = s1.Badges.Count;
        Assert.That(badgeCountAfterFirstRun - initialBadges, Is.EqualTo(5));

        _studentCourseProfileRepositoryMock.Invocations.Clear();

        // Second run: idempotent, no duplicate badges awarded, no unnecessary DB update
        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);
        Assert.That(s1.Badges.Count, Is.EqualTo(badgeCountAfterFirstRun));
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public void GetBadgeMetadata_ShouldReturnAll22BadgeMetadataEntries()
    {
        var badges = _service.GetBadgeMetadata();

        Assert.That(badges, Is.Not.Null);
        Assert.That(badges.Count, Is.EqualTo(22));
        Assert.That(badges.Any(b => b == Badge.FirstSpark && b.Icon == "🌱"), Is.True);
        Assert.That(badges.Any(b => b == Badge.QuarterCentury && b.Name == "Quarter Century" && b.Icon == "🎯"), Is.True);
        Assert.That(badges.Any(b => b == Badge.HalfCentury && b.Name == "Half Century" && b.Icon == "🏅"), Is.True);
        Assert.That(badges.Any(b => b == Badge.FirstVictory && b.Name == "First Victory" && b.Icon == "🏁"), Is.True);
        Assert.That(badges.Any(b => b == Badge.HighFive && b.Name == "High Five" && b.Icon == "🖐️"), Is.True);
        Assert.That(badges.Any(b => b == Badge.WarmingUp && b.Name == "Warming Up" && b.Icon == "🕯️"), Is.True);
        Assert.That(badges.Any(b => b == Badge.Unstoppable && b.Name == "Unstoppable" && b.Icon == "☄️"), Is.True);
        Assert.That(badges.Any(b => b == Badge.SprintGold && b.Icon == "🥇"), Is.True);
        Assert.That(badges.Any(b => b == Badge.SprintSilver && b.Icon == "🥈"), Is.True);
        Assert.That(badges.Any(b => b == Badge.SprintBronze && b.Icon == "🥉"), Is.True);
        Assert.That(badges.Any(b => b == Badge.SprintTop4 && b.Icon == "🎖️"), Is.True);
        Assert.That(badges.Any(b => b == Badge.SprintTop5 && b.Icon == "⭐"), Is.True);
        Assert.That(badges.Any(b => b == Badge.TeamPowerhouse && b.Icon == "🤝"), Is.True);
        Assert.That(badges.Any(b => b == Badge.RankDefender && b.Name == "Rank Defender" && b.Icon == "🏰"), Is.True);
        Assert.That(badges.All(b => b.Value > 0), Is.True);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenProfileDoesNotExist_ShouldCreateAndReturnDto()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;
        var periodMock = new Mock<IPeriod>();
        periodMock.SetupGet(p => p.Id).Returns(periodId);
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(null)).ReturnsAsync(periodMock.Object);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync((StudentCourseProfile)null);

        var createdProfile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Alice", LastName = "Wonder" }
        };
        createdProfile.AwardPassedTestXp(101, DateTime.UtcNow.AddMinutes(-5));
        createdProfile.AwardAssignmentBonus(201, DateTime.UtcNow.AddMinutes(-4));
        createdProfile.AwardChapterBonus(301, DateTime.UtcNow.AddMinutes(-3));
        createdProfile.AwardTeamSynergyBonus(401, DateTime.UtcNow.AddMinutes(-2));

        _studentCourseProfileFactoryMock.Setup(f => f.CreateNew(userId, courseId, periodId))
            .Returns(createdProfile);
        _studentCourseProfileRepositoryMock.Setup(r => r.AddAsync(createdProfile))
            .ReturnsAsync(createdProfile);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, null);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.UserId, Is.EqualTo(userId));
        Assert.That(result.RecentGains, Is.Not.Null);
        Assert.That(result.RecentGains.Events.Count, Is.GreaterThanOrEqualTo(4));
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_WhenEnabled_ShouldReturnOrderedLeaderboard()
    {
        const int courseId = 10;
        const int periodId = 1;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = true });

        var periodMock = new Mock<IPeriod>();
        periodMock.SetupGet(p => p.Id).Returns(periodId);
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(periodId)).ReturnsAsync(periodMock.Object);

        var now = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);
        var p1 = new StudentCourseProfile(1, courseId, periodId)
        {
            User = new User { FirstName = "Alice", LastName = "One" }
        };
        p1.AwardPassedTestXp(1, now);
        p1.AwardPassedTestXp(2, now); // 20 + 20 (FirstSpark) = 40 XP

        var p2 = new StudentCourseProfile(2, courseId, periodId);
        p2.Enroll(true, "BobGhost", "Ninja", null, true); // UsePseudonym = true
        p2.AwardPassedTestXp(3, now); // 10 + 20 (FirstSpark) = 30 XP

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[p2, p1]);

        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, 1, periodId);

        Assert.That(result.Entries.Count, Is.EqualTo(2));
        Assert.That(result.Entries[0].UserId, Is.EqualTo(1));
        Assert.That(result.Entries[0].Score, Is.EqualTo(40));
        Assert.That(result.Entries[0].Rank, Is.EqualTo(1));
        Assert.That(result.Entries[0].IsCurrentUser, Is.True);

        Assert.That(result.Entries[1].UserId, Is.EqualTo(2));
        Assert.That(result.Entries[1].DisplayName, Is.EqualTo("BobGhost"));
        Assert.That(result.Entries[1].Score, Is.EqualTo(30));
    }

    [Test]
    public async Task GetCourseConfigAsync_WhenConfigExists_ShouldReturnDto()
    {
        const int courseId = 10;
        var config = new CourseGamificationConfig(courseId)
        {
            IsGamificationEnabled = true,
            IsWeeklyStreakEnabled = true,
            IsLeaderboardEnabled = true,
            IsClassCompetitionEnabled = true,
            IsTeamSynergyEnabled = true,
            IsBadgesEnabled = true
        };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync(config);

        var dto = await _service.GetCourseConfigAsync(courseId);

        Assert.That(dto, Is.Not.Null);
        Assert.That(dto.CourseId, Is.EqualTo(courseId));
        Assert.That(dto.IsGamificationEnabled, Is.True);
    }

    [Test]
    public async Task GetCourseConfigAsync_WhenConfigDoesNotExist_ShouldCreateDefaultAndReturnDto()
    {
        const int courseId = 10;
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync((CourseGamificationConfig)null);
        _courseGamificationConfigRepositoryMock.Setup(r => r.AddAsync(It.IsAny<CourseGamificationConfig>()))
            .ReturnsAsync((CourseGamificationConfig c) => c);

        var dto = await _service.GetCourseConfigAsync(courseId);

        Assert.That(dto, Is.Not.Null);
        Assert.That(dto.CourseId, Is.EqualTo(courseId));
        _courseGamificationConfigRepositoryMock.Verify(r => r.AddAsync(It.IsAny<CourseGamificationConfig>()), Times.Once);
    }

    [Test]
    public async Task UpdateCourseConfigAsync_WhenConfigExists_ShouldUpdateAndReturnDto()
    {
        const int courseId = 10;
        var existing = new CourseGamificationConfig(courseId) { IsGamificationEnabled = true };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync(existing);
        _courseGamificationConfigRepositoryMock.Setup(r => r.UpdateAsync(existing)).ReturnsAsync(existing);

        var updateDto = new CourseGamificationConfigDto
        {
            CourseId = courseId,
            IsGamificationEnabled = false,
            IsWeeklyStreakEnabled = false,
            IsLeaderboardEnabled = false,
            IsClassCompetitionEnabled = false,
            IsTeamSynergyEnabled = false,
            IsBadgesEnabled = false
        };

        var result = await _service.UpdateCourseConfigAsync(courseId, updateDto);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.IsGamificationEnabled, Is.False);
        _courseGamificationConfigRepositoryMock.Verify(r => r.UpdateAsync(existing), Times.Once);
    }

    [Test]
    public async Task ClassGroupCrud_ShouldOperateCorrectly()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int classGroupId = 50;

        var periodMock = new Mock<IPeriod>();
        periodMock.SetupGet(p => p.Id).Returns(periodId);
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(periodId)).ReturnsAsync(periodMock.Object);

        var group = new CourseClassGroup("1TIN-A", courseId, periodId) { Id = classGroupId };
        _courseClassGroupRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<CourseClassGroup>)[group]);

        var groups = await _service.GetCourseClassGroupsAsync(courseId, periodId);
        Assert.That(groups.Count, Is.EqualTo(1));
        Assert.That(groups[0].Name, Is.EqualTo("1TIN-A"));

        _courseClassGroupFactoryMock.Setup(f => f.CreateNew("1TIN-B", courseId, periodId))
            .Returns(new CourseClassGroup("1TIN-B", courseId, periodId) { Id = 51 });
        _courseClassGroupRepositoryMock.Setup(r => r.AddAsync(It.IsAny<CourseClassGroup>()))
            .ReturnsAsync((CourseClassGroup g) => g);

        var created = await _service.AddCourseClassGroupAsync(courseId, "1TIN-B", periodId);
        Assert.That(created.Name, Is.EqualTo("1TIN-B"));

        _courseClassGroupRepositoryMock.Setup(r => r.GetByIdAsync(classGroupId)).ReturnsAsync(group);
        await _service.DeleteCourseClassGroupAsync(courseId, classGroupId);
        _courseClassGroupRepositoryMock.Verify(r => r.DeleteAsync(group), Times.Once);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenExceptionThrown_ShouldLogAndSwallowException()
    {
        var testRun = new TestRun
        {
            Id = 99,
            AssignmentId = 42,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(42))
            .ThrowsAsync(new InvalidOperationException("DB error"));

        await _service.ProcessTestRunAsync(testRun);

        Assert.Pass();
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenProfileDoesNotExist_ShouldCreateAndAddProfile()
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 5;

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc),
            TestResults = (List<TestResult>)[new() { TestId = 101, Passed = true }]
        };

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = 7,
            Topic = chapter,
            Tests = (List<Test>)[new() { Id = 101 }, new() { Id = 102 }]
        };

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true });

        var newProfile = new StudentCourseProfile(userId, courseId, periodId);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync((StudentCourseProfile)null);
        _studentCourseProfileFactoryMock.Setup(f => f.CreateNew(userId, courseId, periodId)).Returns(newProfile);
        _studentCourseProfileRepositoryMock.Setup(r => r.AddAsync(newProfile)).ReturnsAsync(newProfile);

        await _service.ProcessTestRunAsync(testRun);

        _studentCourseProfileFactoryMock.Verify(f => f.CreateNew(userId, courseId, periodId), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(r => r.AddAsync(newProfile), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(newProfile), Times.Once);
    }

    [Test]
    public async Task EnrollStudentAsync_WhenProfileDoesNotExistAndNoClassGroup_ShouldCreateProfile()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var createdProfile = new StudentCourseProfile(userId, courseId, periodId);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync((StudentCourseProfile)null);
        _studentCourseProfileFactoryMock.Setup(f => f.CreateNew(userId, courseId, periodId)).Returns(createdProfile);
        _studentCourseProfileRepositoryMock.Setup(r => r.AddAsync(createdProfile)).ReturnsAsync(createdProfile);

        var enrollDto = new EnrollStudentDto
        {
            ShowInLeaderBoard = true,
            UsePseudonym = false,
            Pseudonym = "NewCoder",
            Avatar = "CodeCat",
            ClassGroupId = null
        };

        var result = await _service.EnrollStudentAsync(userId, courseId, enrollDto, periodId);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.ClassGroupId, Is.Null);
        _studentCourseProfileRepositoryMock.Verify(r => r.AddAsync(createdProfile), Times.Once);
    }

    [Test]
    public async Task GetWeeklySprintLeaderboardAsync_WhenEnabled_ShouldReturnLeaderboard()
    {
        const int courseId = 10;
        const int periodId = 1;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true
            });

        var p1 = new StudentCourseProfile(1, courseId, periodId);
        p1.Enroll(true, "FallbackPseudo", "Rocket", null, false);
        p1.AwardPassedTestXp(1, DateTime.Now.AddMinutes(-5));

        var p2ZeroWeeklyXp = new StudentCourseProfile(2, courseId, periodId);
        p2ZeroWeeklyXp.Enroll(true, "InactiveThisWeek", "CodeCat", null, true);
        p2ZeroWeeklyXp.AwardPassedTestXp(1, DateTime.Now.AddDays(-14));

        var p3NoXpEver = new StudentCourseProfile(3, courseId, periodId);
        p3NoXpEver.Enroll(true, "ZeroXpStudent", "Wizard", null, true);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[p1, p2ZeroWeeklyXp, p3NoXpEver]);

        var result = await _service.GetWeeklySprintLeaderboardAsync(courseId, 1, periodId);

        Assert.That(result.Count, Is.EqualTo(1));
        Assert.That(result[0].UserId, Is.EqualTo(1));
        Assert.That(result[0].DisplayName, Is.EqualTo("FallbackPseudo"));
    }

    [Test]
    public async Task UpdateCourseConfigAsync_WhenConfigDoesNotExist_ShouldAddAndReturnDto()
    {
        const int courseId = 10;
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync((CourseGamificationConfig)null);
        _courseGamificationConfigRepositoryMock.Setup(r => r.AddAsync(It.IsAny<CourseGamificationConfig>()))
            .ReturnsAsync((CourseGamificationConfig c) => c);

        var updateDto = new CourseGamificationConfigDto
        {
            CourseId = courseId,
            IsGamificationEnabled = true,
            IsWeeklyStreakEnabled = true,
            IsLeaderboardEnabled = true,
            IsClassCompetitionEnabled = true,
            IsTeamSynergyEnabled = true,
            IsBadgesEnabled = true
        };

        var result = await _service.UpdateCourseConfigAsync(courseId, updateDto);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.IsGamificationEnabled, Is.True);
        _courseGamificationConfigRepositoryMock.Verify(r => r.AddAsync(It.IsAny<CourseGamificationConfig>()), Times.Once);
    }

    [Test]
    public void DeleteCourseClassGroupAsync_WhenCourseIdMismatch_ShouldThrowDataNotFoundException()
    {
        var group = new CourseClassGroup("1TIN-A", 99, 1) { Id = 50 };
        _courseClassGroupRepositoryMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(group);

        Assert.ThrowsAsync<DataNotFoundException>(async () =>
            await _service.DeleteCourseClassGroupAsync(10, 50));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WithMultiplePassedTests_ShouldSummarizePassedTestsIntoSingleEvent()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var previousVisit = DateTime.UtcNow.AddDays(-2);
        profile.RecordLeaderboardVisit(previousVisit);

        profile.AwardPassedTestXp(999, previousVisit.AddHours(-1), isBadgesEnabled: false);

        DateTime latestTestTime = previousVisit.AddHours(1);
        for (int i = 1; i <= 10; i++)
        {
            latestTestTime = previousVisit.AddHours(i);
            profile.AwardPassedTestXp(i, latestTestTime, isBadgesEnabled: false);
        }

        DateTime assignmentBonusTime = latestTestTime.AddMinutes(5);
        profile.AwardAssignmentBonus(10, assignmentBonusTime, isBadgesEnabled: false);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.RecentGains, Is.Not.Null);
        Assert.That(result.RecentGains.TotalXpGained, Is.EqualTo(150));
        Assert.That(result.RecentGains.Events.Count, Is.EqualTo(2));

        Assert.That(result.RecentGains.Events[0].Description, Is.EqualTo("Authentic completion bonus"));
        Assert.That(result.RecentGains.Events[0].XpEarned, Is.EqualTo(50));
        Assert.That(result.RecentGains.Events[0].CreatedAt, Is.EqualTo(assignmentBonusTime));

        Assert.That(result.RecentGains.Events[1].Description, Is.EqualTo("Made 10 tests green"));
        Assert.That(result.RecentGains.Events[1].XpEarned, Is.EqualTo(100));
        Assert.That(result.RecentGains.Events[1].CreatedAt, Is.EqualTo(latestTestTime));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WithSinglePassedTest_ShouldUseSingularDescription()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var testTime = DateTime.UtcNow.AddMinutes(-15);
        profile.AwardPassedTestXp(42, testTime, isBadgesEnabled: false);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.RecentGains, Is.Not.Null);
        Assert.That(result.RecentGains.TotalXpGained, Is.EqualTo(10));
        Assert.That(result.RecentGains.Events.Count, Is.EqualTo(1));
        Assert.That(result.RecentGains.Events[0].Description, Is.EqualTo("Made 1 test green"));
        Assert.That(result.RecentGains.Events[0].XpEarned, Is.EqualTo(10));
        Assert.That(result.RecentGains.Events[0].CreatedAt, Is.EqualTo(testTime));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenStreakDoesNotNeedEvaluation_ShouldNotQueryCourseTestIds()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        profile.AwardPassedTestXp(101, DateTime.UtcNow.AddDays(-2));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.CurrentWeeklyStreak, Is.EqualTo(1));
        _assignmentRepositoryMock.Verify(r => r.GetCourseTestIdsAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenMissedLastWeekAndNotAllTestsPassed_ShouldResetCurrentStreakToZeroAndPersist()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var threeWeeksAgo = DateTime.UtcNow.AddDays(-21);
        var twoWeeksAgo = DateTime.UtcNow.AddDays(-14);
        profile.AwardPassedTestXp(101, threeWeeksAgo);
        profile.AwardPassedTestXp(102, twoWeeksAgo);
        profile.RecordLeaderboardVisit(DateTime.UtcNow.AddMinutes(-2));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _assignmentRepositoryMock.Setup(r => r.GetCourseTestIdsAsync(courseId, periodId))
            .ReturnsAsync((List<int>)[101, 102, 103]);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.CurrentWeeklyStreak, Is.Zero);
        Assert.That(result.BestWeeklyStreak, Is.EqualTo(2));
        _assignmentRepositoryMock.Verify(r => r.GetCourseTestIdsAsync(courseId, periodId), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile), Times.Once);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenMissedLastWeekButAllAvailableCourseTestsPassed_ShouldKeepStreakAndPersist()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        var threeWeeksAgo = DateTime.UtcNow.AddDays(-21);
        var twoWeeksAgo = DateTime.UtcNow.AddDays(-14);
        profile.AwardPassedTestXp(101, threeWeeksAgo);
        profile.AwardPassedTestXp(102, twoWeeksAgo);
        profile.RecordLeaderboardVisit(DateTime.UtcNow.AddMinutes(-2));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _assignmentRepositoryMock.Setup(r => r.GetCourseTestIdsAsync(courseId, periodId))
            .ReturnsAsync((List<int>)[101, 102]);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.CurrentWeeklyStreak, Is.EqualTo(2));
        Assert.That(result.BestWeeklyStreak, Is.EqualTo(2));
        _assignmentRepositoryMock.Verify(r => r.GetCourseTestIdsAsync(courseId, periodId), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile), Times.Once);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_ShouldEvaluateWeeklyStreaksAndBatchSaveModifiedProfiles()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var week41 = new DateTime(2026, 10, 5, 10, 0, 0, DateTimeKind.Utc);
        var week42 = new DateTime(2026, 10, 12, 10, 0, 0, DateTimeKind.Utc);
        var week43 = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        var s1Expired = new StudentCourseProfile(1, courseId, periodId);
        s1Expired.AwardPassedTestXp(101, week41);
        s1Expired.AwardPassedTestXp(102, week42);

        var s2Protected = new StudentCourseProfile(2, courseId, periodId);
        s2Protected.AwardPassedTestXp(101, week41);
        s2Protected.AwardPassedTestXp(102, week42);
        s2Protected.AwardPassedTestXp(103, week42.AddHours(1));

        var s3Active = new StudentCourseProfile(3, courseId, periodId);
        s3Active.AwardPassedTestXp(101, week43);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[s1Expired, s2Protected, s3Active]);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[s1Expired, s2Protected, s3Active]);
        _assignmentRepositoryMock.Setup(r => r.GetCourseTestIdsAsync(courseId, periodId))
            .ReturnsAsync((List<int>)[101, 102, 103]);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        Assert.That(s1Expired.WeeklyStreak.CurrentStreak, Is.Zero);
        Assert.That(s1Expired.WeeklyStreak.BestStreak, Is.EqualTo(2));

        Assert.That(s2Protected.WeeklyStreak.CurrentStreak, Is.EqualTo(2));
        Assert.That(s2Protected.WeeklyStreak.BestStreak, Is.EqualTo(2));
        Assert.That(s2Protected.WeeklyStreak.LastActiveWeek, Is.EqualTo(weekNumber));

        Assert.That(s3Active.WeeklyStreak.CurrentStreak, Is.EqualTo(1));

        _assignmentRepositoryMock.Verify(r => r.GetCourseTestIdsAsync(courseId, periodId), Times.Once);
        _studentCourseProfileRepositoryMock.Verify(
            r => r.UpdateRangeAsync(It.Is<IEnumerable<StudentCourseProfile>>(list =>
                list.Contains(s1Expired) && list.Contains(s2Protected) && !list.Contains(s3Active))),
            Times.Once);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenUserIsLector_ShouldSkipGamificationProcessing()
    {
        const int lectorUserId = 99;
        var testRun = new TestRun
        {
            AssignmentId = 42,
            UserId = lectorUserId,
            CreateDateTime = DateTime.UtcNow,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };

        _studentCourseProfileRepositoryMock.Setup(r => r.IsUserLectorAsync(lectorUserId)).ReturnsAsync(true);

        await _service.ProcessTestRunAsync(testRun);

        _assignmentRepositoryMock.Verify(r => r.GetSingleWithTestsAndCourseAsync(It.IsAny<int>()), Times.Never);
        _studentCourseProfileRepositoryMock.Verify(r => r.GetByUserCourseAndPeriodAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenStudentOvertakesAndRisesTier_ShouldAwardOvertakeAndTierUpBonusXp()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int assignmentId = 42;
        const int currentStudentId = 16;
        var baseTime = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);
        var testRunTime = baseTime.AddHours(2);

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = 7,
            Topic = chapter
        };
        assignment.LoadTests((List<Test>)
        [
            new() { Id = 1, TestName = "Test1" }, new() { Id = 2, TestName = "Test2" },
            new() { Id = 3, TestName = "Test3" }
        ]);

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true,
                IsWeeklyStreakEnabled = true
            });

        // Create 15 students ahead with 20 XP each (Ranks 1..15 in Obsidian)
        var profiles = new List<StudentCourseProfile>();
        for (int u = 1; u <= 15; u++)
        {
            var competitor = new StudentCourseProfile(u, courseId, periodId);
            competitor.AwardPassedTestXp(1, baseTime.AddMinutes(u));
            competitor.AwardPassedTestXp(2, baseTime.AddMinutes(u)); // 20 XP
            profiles.Add(competitor);
        }

        // Current student starts at Rank 16 (Diamond) with 10 XP
        var currentStudent = new StudentCourseProfile(currentStudentId, courseId, periodId);
        currentStudent.AwardPassedTestXp(1, baseTime.AddMinutes(30)); // 10 XP
        profiles.Add(currentStudent);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(currentStudentId, courseId, periodId))
            .ReturnsAsync(currentStudent);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);

        // Current student passes Test 2 and Test 3 -> +20 XP -> reaches 30 XP -> jumps from Rank 16 (Diamond) to Rank 1 (Obsidian)!
        // Surpasses 15 students (15 * 4 = 60 XP) and rises 1 tier (Diamond -> Obsidian = 5 XP)
        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = currentStudentId,
            CreateDateTime = testRunTime,
            TestResults = (List<TestResult>)
            [
                new() { TestId = 2, Passed = true },
                new() { TestId = 3, Passed = true }
            ]
        };

        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(assignmentId, courseId, periodId))
            .ReturnsAsync(15); // No quick bonus

        var otherAssignment = new Assignment { Id = 99 };
        otherAssignment.LoadTests((List<Test>)[new() { Id = 999, TestName = "OtherTest" }]);

        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(7))
            .ReturnsAsync((List<Assignment>)[assignment, otherAssignment]);

        await _service.ProcessTestRunAsync(testRun);

        // 10 initial + 20 FirstSpark + 20 passed tests + 50 assignment bonus + 20 FirstVictory + 6 overtake (daily cap for 15 ranks) + 5 tier-up (Obsidian) = 131 XP
        Assert.That(currentStudent.TotalXp, Is.EqualTo(131));
        Assert.That(currentStudent.BestHallOfFameRank, Is.EqualTo(1));
        Assert.That(currentStudent.BestHallOfFameTier, Is.EqualTo(HallOfFameTier.Obsidian));
        Assert.That(currentStudent.Events.Count(e => e.EventType == GamificationEventType.HallOfFameOvertake), Is.EqualTo(15));
        Assert.That(currentStudent.Events.Where(e => e.EventType == GamificationEventType.HallOfFameOvertake).Sum(e => e.XpEarned), Is.EqualTo(6));
        Assert.That(currentStudent.Events.Count(e => e.EventType == GamificationEventType.HallOfFameTierUp), Is.EqualTo(1));
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_WithEqualTotalXp_ShouldRankStudentWhoReachedXpFirstHigher()
    {
        const int courseId = 10;
        const int periodId = 1;
        var earlierTime = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);
        var laterTime = new DateTime(2026, 10, 20, 11, 0, 0, DateTimeKind.Utc);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = true });

        // Student 20 reached 20 XP at 11:00
        var studentLater = new StudentCourseProfile(20, courseId, periodId)
        {
            User = new User { FirstName = "Later", LastName = "Student" }
        };
        studentLater.AwardPassedTestXp(1, earlierTime);
        studentLater.AwardPassedTestXp(2, laterTime);

        // Student 30 reached 20 XP at 09:30 (earlier!)
        var studentEarlier = new StudentCourseProfile(30, courseId, periodId)
        {
            User = new User { FirstName = "Earlier", LastName = "Student" }
        };
        studentEarlier.AwardPassedTestXp(1, earlierTime);
        studentEarlier.AwardPassedTestXp(2, earlierTime.AddMinutes(30));

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[studentLater, studentEarlier]);

        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, 20, periodId);

        Assert.That(result.Entries.Count, Is.EqualTo(2));
        Assert.That(result.Entries[0].UserId, Is.EqualTo(30));
        Assert.That(result.Entries[0].Rank, Is.EqualTo(1));
        Assert.That(result.Entries[1].UserId, Is.EqualTo(20));
        Assert.That(result.Entries[1].Rank, Is.EqualTo(2));
        Assert.That(result.NextTargetStudent, Is.Not.Null);
        Assert.That(result.NextTargetStudent.UserId, Is.EqualTo(30));
        Assert.That(result.NextTargetStudent.XpNeededToOvertake, Is.EqualTo(1));
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_ForStudent_ShouldReturnOnlyCurrentTierEntriesVisibleTiersAndNextTarget()
    {
        const int courseId = 10;
        const int periodId = 1;
        var baseTime = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = true });

        // Create 20 students: Ranks 1..15 are Obsidian, Ranks 16..20 are Diamond
        var profiles = new List<StudentCourseProfile>();
        for (int rank = 1; rank <= 20; rank++)
        {
            var p = new StudentCourseProfile(rank, courseId, periodId)
            {
                User = new User { FirstName = $"Student{rank}", LastName = "Test" }
            };
            int testsToPass = 25 - rank;
            for (int t = 1; t <= testsToPass; t++)
            {
                p.AwardPassedTestXp(t, baseTime.AddMinutes(rank));
            }
            profiles.Add(p);
        }

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);

        // Request Hall of Fame for Student #16 (top of Diamond tier, directly behind Student #15 in Obsidian)
        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, 16, periodId);

        Assert.That(result.CurrentTier.Tier, Is.EqualTo(HallOfFameTier.Diamond));
        Assert.That(result.CurrentUserRank, Is.EqualTo(1));
        // Student 16 only sees the 5 students in Diamond (tier ranks 1..5)
        Assert.That(result.Entries.Count, Is.EqualTo(5));
        Assert.That(result.Entries.All(e => e.Tier == HallOfFameTier.Diamond), Is.True);
        Assert.That(result.Entries.Select(e => e.Rank), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        // Visible tiers only includes tiers with actual students: Diamond (current) and Obsidian (next tier to reach)
        Assert.That(result.VisibleTiers.Select(t => t.Tier), Is.EqualTo(new[]
        {
            HallOfFameTier.Diamond,
            HallOfFameTier.Obsidian
        }));
        Assert.That(result.VisibleTiers.All(t => t.StudentCount > 0), Is.True);
        Assert.That(result.VisibleTiers.Single(t => t.IsCurrentTier).Tier, Is.EqualTo(HallOfFameTier.Diamond));
        // Next target student is Rank #15 in Obsidian
        Assert.That(result.NextTargetStudent, Is.Not.Null);
        Assert.That(result.NextTargetStudent.Rank, Is.EqualTo(15));
        Assert.That(result.NextTargetStudent.UserId, Is.EqualTo(15));
        Assert.That(result.NextTargetStudent.XpNeededToOvertake, Is.EqualTo(11)); // 10 XP difference + 1
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_ForStudentInGoldTier_ShouldShowOnlyNextTierToReachAndNonEmptyPreviousTiers()
    {
        const int courseId = 10;
        const int periodId = 1;
        var baseTime = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = true });

        // Create 80 students spanning Obsidian (1..15), Diamond (16..35), Gold (36..55), Silver (56..75), Bronze (76..80)
        var profiles = new List<StudentCourseProfile>();
        for (int rank = 1; rank <= 80; rank++)
        {
            var p = new StudentCourseProfile(rank, courseId, periodId)
            {
                User = new User { FirstName = $"Student{rank}", LastName = "Test" }
            };
            p.AwardPassedTestXp(1, baseTime.AddMinutes(rank));
            profiles.Add(p);
        }

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);

        // Student #40 is in Gold tier: visible tiers should be Bronze, Silver, Gold (current), and Diamond (next tier to reach, NOT Obsidian)
        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, 40, periodId);

        Assert.That(result.CurrentTier.Tier, Is.EqualTo(HallOfFameTier.Gold));
        Assert.That(result.VisibleTiers.Select(t => t.Tier), Is.EqualTo(new[]
        {
            HallOfFameTier.Bronze,
            HallOfFameTier.Silver,
            HallOfFameTier.Gold,
            HallOfFameTier.Diamond
        }));
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_ForLector_ShouldReturnAllLevelsOrSelectedStudentPerspective()
    {
        const int courseId = 10;
        const int periodId = 1;
        var baseTime = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId) { IsGamificationEnabled = true, IsLeaderboardEnabled = true });

        var profiles = new List<StudentCourseProfile>();
        for (int rank = 1; rank <= 20; rank++)
        {
            var p = new StudentCourseProfile(rank, courseId, periodId)
            {
                User = new User { FirstName = $"Student{rank}", LastName = "Test" }
            };
            for (int t = 1; t <= (25 - rank); t++)
            {
                p.AwardPassedTestXp(t, baseTime.AddMinutes(rank));
            }
            profiles.Add(p);
        }

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);

        // 1. Lector Overview (all levels)
        var lectorOverview = await _service.GetHallOfFameLeaderboardAsync(courseId, 999, periodId, isLector: true);
        Assert.That(lectorOverview.Entries.Count, Is.EqualTo(20));
        Assert.That(lectorOverview.AllTiers.Count, Is.EqualTo(8));
        Assert.That(lectorOverview.StudentOptions.Count, Is.EqualTo(20));
        // Student options should have tier-relative rank
        Assert.That(lectorOverview.StudentOptions[0].Rank, Is.EqualTo(1)); // #1 in Obsidian
        Assert.That(lectorOverview.StudentOptions[14].Rank, Is.EqualTo(15)); // #15 in Obsidian
        Assert.That(lectorOverview.StudentOptions[15].Rank, Is.EqualTo(1)); // #1 in Diamond

        // 2. Lector filtered by Diamond tier
        var lectorDiamond = await _service.GetHallOfFameLeaderboardAsync(
            courseId, 999, periodId, isLector: true, selectedTier: HallOfFameTier.Diamond);
        Assert.That(lectorDiamond.Entries.Count, Is.EqualTo(5));
        Assert.That(lectorDiamond.CurrentTier.Tier, Is.EqualTo(HallOfFameTier.Diamond));
        Assert.That(lectorDiamond.Entries.Select(e => e.Rank), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));

        // 3. Lector viewing from Student #17's perspective
        var lectorStudentPerspective = await _service.GetHallOfFameLeaderboardAsync(
            courseId, 999, periodId, isLector: true, perspectiveUserId: 17);
        Assert.That(lectorStudentPerspective.CurrentUserRank, Is.EqualTo(2));
        Assert.That(lectorStudentPerspective.CurrentTier.Tier, Is.EqualTo(HallOfFameTier.Diamond));
        Assert.That(lectorStudentPerspective.Entries.Single(e => e.IsCurrentUser).UserId, Is.EqualTo(17));
        Assert.That(lectorStudentPerspective.NextTargetStudent.UserId, Is.EqualTo(16));
        Assert.That(lectorStudentPerspective.NextTargetStudent.Rank, Is.EqualTo(1));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WithOvertakeTierUpAndRankDefenseEvents_ShouldIncludeInRecentGains()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;
        var now = DateTime.UtcNow.AddMinutes(-5);
        int isoYear = System.Globalization.ISOWeek.GetYear(now);
        int isoWeek = System.Globalization.ISOWeek.GetWeekOfYear(now);

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        profile.AwardPassedTestXp(101, now.AddMinutes(-1), isBadgesEnabled: false);
        profile.EvaluateHallOfFameProgression(17, 15, now); // Surpasses 2 students (+6 XP daily cap) and enters Obsidian (+5 XP)
        profile.EvaluateWeeklyRankDefense(isoYear, isoWeek, 15, 20, new[] { 101 }, isBadgesEnabled: false); // +5 XP

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.RecentGains.TotalXpGained, Is.EqualTo(26));
        Assert.That(result.RecentGains.Events.Any(e =>
            e.Description == "Overtake bonus (surpassed 2 students in Hall of Fame)" && e.XpEarned == 6), Is.True);
        Assert.That(result.RecentGains.Events.Any(e =>
            e.Description == "Hall of Fame level up bonus (Obsidian)" && e.XpEarned == 5), Is.True);
        Assert.That(result.RecentGains.Events.Any(e =>
            e.Description == "Hall of Fame rank defense bonus" && e.XpEarned == 5), Is.True);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_ShouldEvaluateWeeklyRankDefenseAndAward5XpToEligibleStudents()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var eventTime = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        // Student 1: Rank 1, BestHallOfFameRank = 1, active in week -> earns +5 XP Rank Defense
        var s1 = new StudentCourseProfile(1, courseId, periodId);
        s1.AwardPassedTestXp(101, eventTime);
        s1.AwardPassedTestXp(102, eventTime);
        s1.EvaluateHallOfFameProgression(2, 1, eventTime);

        // Student 2: Rank 2 (last place out of 2), BestHallOfFameRank = 2 -> does NOT earn Rank Defense (no student behind them)
        var s2 = new StudentCourseProfile(2, courseId, periodId);
        s2.AwardPassedTestXp(101, eventTime);
        s2.EvaluateHallOfFameProgression(2, 2, eventTime);

        List<StudentCourseProfile> profiles = [s1, s2];

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);
        _assignmentRepositoryMock.Setup(r => r.GetCourseTestIdsAsync(courseId, periodId))
            .ReturnsAsync((List<int>)[101, 102]);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        Assert.That(s1.Events.Any(e => e.EventType == GamificationEventType.HallOfFameRankDefended && e.XpEarned == 5), Is.True);
        Assert.That(s2.Events.Any(e => e.EventType == GamificationEventType.HallOfFameRankDefended), Is.False);
        _studentCourseProfileRepositoryMock.Verify(
            r => r.UpdateRangeAsync(It.Is<IReadOnlyCollection<StudentCourseProfile>>(list => list.Contains(s1) && !list.Contains(s2))),
            Times.Once);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenUserIsLectorWithPerspectiveUserId_ShouldReturnTargetStudentProfileWithoutUpdatingLastVisitDate()
    {
        const int lectorUserId = 999;
        const int targetStudentUserId = 42;
        const int courseId = 10;
        const int periodId = 1;
        var originalVisit = DateTime.UtcNow.AddHours(-5);

        var targetProfile = new StudentCourseProfile(targetStudentUserId, courseId, periodId)
        {
            User = new User { FirstName = "Student", LastName = "Target" }
        };
        targetProfile.RecordLeaderboardVisit(originalVisit);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(targetStudentUserId, courseId, periodId))
            .ReturnsAsync(targetProfile);

        var result = await _service.GetStudentCourseProfileAsync(
            lectorUserId,
            courseId,
            periodId,
            isLector: true,
            perspectiveUserId: targetStudentUserId);

        Assert.That(result.UserId, Is.EqualTo(targetStudentUserId));
        Assert.That(targetProfile.LastLeaderboardVisitDate, Is.EqualTo(originalVisit));
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenImpersonating_ShouldNotUpdateLastVisitDate()
    {
        const int studentUserId = 42;
        const int courseId = 10;
        const int periodId = 1;
        var originalVisit = DateTime.UtcNow.AddHours(-5);

        var profile = new StudentCourseProfile(studentUserId, courseId, periodId)
        {
            User = new User { FirstName = "Student", LastName = "Target" }
        };
        profile.RecordLeaderboardVisit(originalVisit);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(studentUserId, courseId, periodId))
            .ReturnsAsync(profile);

        var result = await _service.GetStudentCourseProfileAsync(
            studentUserId,
            courseId,
            periodId,
            isLector: false,
            perspectiveUserId: null,
            isImpersonating: true);

        Assert.That(result.UserId, Is.EqualTo(studentUserId));
        Assert.That(result.LastLeaderboardVisitDate, Is.EqualTo(originalVisit));
        Assert.That(profile.LastLeaderboardVisitDate, Is.EqualTo(originalVisit));
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenUserIsStudentWithPerspectiveUserId_ShouldIgnorePerspectiveUserIdAndReturnOwnProfile()
    {
        const int studentUserId = 10;
        const int attemptedPerspectiveUserId = 42;
        const int courseId = 10;
        const int periodId = 1;

        var ownProfile = new StudentCourseProfile(studentUserId, courseId, periodId)
        {
            User = new User { FirstName = "Own", LastName = "Student" }
        };

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(studentUserId, courseId, periodId))
            .ReturnsAsync(ownProfile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(
            studentUserId,
            courseId,
            periodId,
            isLector: false,
            perspectiveUserId: attemptedPerspectiveUserId);

        Assert.That(result.UserId, Is.EqualTo(studentUserId));
        _studentCourseProfileRepositoryMock.Verify(r => r.GetByUserCourseAndPeriodAsync(attemptedPerspectiveUserId, It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task BuildRecentEventDtos_WithSpecialEventTypesAndMultipleOvertakes_ShouldFormatCorrectly()
    {
        int studentUserId = 42;
        int courseId = 10;
        int periodId = 1;

        var profile = new StudentCourseProfile(studentUserId, courseId, periodId);
        profile.AwardPassedTestXp(1001, DateTime.UtcNow.AddMinutes(-10));
        // Add AssignmentCompletedQuickly
        profile.AddEvent(new GamificationEvent(profile.Id, GamificationEventType.AssignmentCompletedQuickly, 200, 15, DateTime.UtcNow.AddMinutes(-5)));
        // Add other event type (e.g. unknown/unmapped)
        profile.AddEvent(new GamificationEvent(profile.Id, (GamificationEventType)99, 1, 25, DateTime.UtcNow.AddMinutes(-4)));
        // Add 2 overtake events
        profile.AddEvent(new GamificationEvent(profile.Id, GamificationEventType.HallOfFameOvertake, 1, 5, DateTime.UtcNow.AddMinutes(-3)));
        profile.AddEvent(new GamificationEvent(profile.Id, GamificationEventType.HallOfFameOvertake, 2, 5, DateTime.UtcNow.AddMinutes(-2)));

        profile.User = new User { FirstName = "Alice", LastName = "Smith" };

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(studentUserId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync(profile);

        var result = await _service.GetStudentCourseProfileAsync(studentUserId, courseId, periodId);

        Assert.That(result.RecentGains.Events.Any(e => e.Description.Contains("Quick assignment completion bonus (Top 10)")), Is.True);
        Assert.That(result.RecentGains.Events.Any(e => e.Description.Contains("Gamification bonus")), Is.True);
        Assert.That(result.RecentGains.Events.Any(e => e.Description.Contains("surpassed 2 students in Hall of Fame")), Is.True);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenRequiredSubFeaturesDisabled_ShouldLogAndReturnZero()
    {
        var course = new Course { Id = 10, Code = "OOP", Name = "Object-Oriented Programming" };
        var period = Mock.Of<IPeriod>(p => p.Id == 1);
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(null)).ReturnsAsync(period);
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);

        // Gamification enabled, but WeeklyStreak disabled
        var config1 = new CourseGamificationConfig(10)
        {
            IsGamificationEnabled = true,
            IsWeeklyStreakEnabled = false,
            IsLeaderboardEnabled = true,
            IsBadgesEnabled = true
        };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(10)).ReturnsAsync(config1);

        await _service.AwardWeeklySprintBadgesAsync(2026, 44);

        // Gamification enabled, but Leaderboard disabled
        config1.IsWeeklyStreakEnabled = true;
        config1.IsLeaderboardEnabled = false;
        await _service.AwardWeeklySprintBadgesAsync(2026, 44);

        // Gamification enabled, but Badges disabled
        config1.IsLeaderboardEnabled = true;
        config1.IsBadgesEnabled = false;
        await _service.AwardWeeklySprintBadgesAsync(2026, 44);

        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task EvaluateHallOfFameRankingAfterTestRunAsync_WhenSingleOptedInProfile_ShouldRankFirst()
    {
        int userId = 42;
        int courseId = 10;
        int periodId = 1;

        var profile = new StudentCourseProfile(userId, courseId, periodId);
        profile.Enroll(true, null, "CodeCat", null, false);

        var assignment = new Assignment
        {
            Id = 5,
            TopicId = 2,
            Topic = new Chapter { Id = 2, CourseId = courseId, PeriodId = periodId }
        };
        assignment.LoadTests((List<Test>)[new() { Id = 1001, TestName = "Test1001" }]);
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(5)).ReturnsAsync(assignment);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(2)).ReturnsAsync((List<Assignment>)[assignment]);

        var config = new CourseGamificationConfig(courseId)
        {
            IsGamificationEnabled = true,
            IsLeaderboardEnabled = true
        };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync(config);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[profile]); // only this student opted in (competitors.Count == 0)

        var testRun = new TestRun
        {
            UserId = userId,
            AssignmentId = 5,
            CreateDateTime = DateTime.UtcNow,
            TestResults = (List<TestResult>)[new() { TestId = 1001, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(profile), Times.Once);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenNoCandidatesNeedStreakEvaluation_ShouldEarlyReturnFromStreaks()
    {
        int courseId = 10;
        int periodId = 1;

        var course = new Course { Id = courseId, Code = "OOP", Name = "Object-Oriented Programming" };
        var period = Mock.Of<IPeriod>(p => p.Id == periodId);
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(null)).ReturnsAsync(period);
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);

        var config = new CourseGamificationConfig(courseId)
        {
            IsGamificationEnabled = true,
            IsWeeklyStreakEnabled = true,
            IsLeaderboardEnabled = true,
            IsBadgesEnabled = true
        };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId)).ReturnsAsync(config);

        var profile = new StudentCourseProfile(42, courseId, periodId); // CurrentStreak = 0 => NeedsEvaluation returns false

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync((List<StudentCourseProfile>)[]);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[profile]);

        await _service.AwardWeeklySprintBadgesAsync(2026, 44);

        _assignmentRepositoryMock.Verify(r => r.GetCourseTestIdsAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WhenProfileUserIsNull_ShouldReloadFromRepository()
    {
        int userId = 42;
        int courseId = 10;
        int periodId = 1;

        var profileNoUser = new StudentCourseProfile(userId, courseId, periodId);
        var profileWithUser = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Reloaded", LastName = "User" }
        };

        int callCount = 0;
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(() =>
            {
                callCount++;
                return callCount == 1 ? profileNoUser : profileWithUser;
            });
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.FirstName, Is.EqualTo("Reloaded"));
        Assert.That(result.LastName, Is.EqualTo("User"));
        Assert.That(callCount, Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public async Task ProcessTestRunAsync_EarlyReturnScenarios_ShouldNotThrowOrProcess()
    {
        // 1. null testRun
        await _service.ProcessTestRunAsync(null);

        // 2. testRun with null results
        await _service.ProcessTestRunAsync(new TestRun { TestResults = null });

        // 3. testRun with no passed tests
        await _service.ProcessTestRunAsync(new TestRun
        {
            TestResults = (List<TestResult>)[new() { Passed = false }]
        });

        // 4. assignment null
        var testRun = new TestRun
        {
            UserId = 42,
            AssignmentId = 999,
            TestResults = (List<TestResult>)[new() { Passed = true }]
        };
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(999)).ReturnsAsync((Assignment)null);
        await _service.ProcessTestRunAsync(testRun);

        // 5. assignment.Topic null
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(999))
            .ReturnsAsync(new Assignment { Id = 999, Topic = null });
        await _service.ProcessTestRunAsync(testRun);

        // 6. config null
        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(999))
            .ReturnsAsync(new Assignment { Id = 999, Topic = new Chapter { CourseId = 10, PeriodId = 1 } });
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(10)).ReturnsAsync((CourseGamificationConfig)null);
        await _service.ProcessTestRunAsync(testRun);

        // 7. gamification disabled
        var disabledConfig = new CourseGamificationConfig(10) { IsGamificationEnabled = false };
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(10)).ReturnsAsync(disabledConfig);
        await _service.ProcessTestRunAsync(testRun);

        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()), Times.Never);
    }

    [Test]
    public async Task GetHallOfFameLeaderboardAsync_WhenCurrentUserNotInLeaderboard_ShouldDefaultToPaperTier()
    {
        int courseId = 10;
        int periodId = 1;
        int nonEnrolledUserId = 999;

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync((List<StudentCourseProfile>)[]);

        var result = await _service.GetHallOfFameLeaderboardAsync(courseId, nonEnrolledUserId, periodId);

        Assert.That(result.CurrentUserRank, Is.Null);
        Assert.That(result.CurrentTier.Tier, Is.EqualTo(HallOfFameTier.Paper));
    }

    [Test]
    public async Task GetStudentCourseProfileAsync_WithBadgesEarned_ShouldMapXpRewardAndIncludeInRecentGains()
    {
        const int userId = 5;
        const int courseId = 10;
        const int periodId = 1;
        var earnedTime = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        var profile = new StudentCourseProfile(userId, courseId, periodId)
        {
            User = new User { FirstName = "Bob", LastName = "Builder" }
        };
        profile.AwardBadge(Badge.CleanSweep, earnedTime);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);

        var result = await _service.GetStudentCourseProfileAsync(userId, courseId, periodId);

        Assert.That(result.TotalXp, Is.EqualTo(60));
        Assert.That(result.EarnedBadges, Has.Count.EqualTo(1));
        Assert.That(result.EarnedBadges[0].Name, Is.EqualTo("Clean Sweep"));
        Assert.That(result.EarnedBadges[0].XpReward, Is.EqualTo(60));

        Assert.That(result.RecentGains, Is.Not.Null);
        Assert.That(result.RecentGains.TotalXpGained, Is.EqualTo(60));
        Assert.That(result.RecentGains.Events, Has.Count.EqualTo(1));
        Assert.That(result.RecentGains.Events[0].Description, Is.EqualTo("Earned badge: Clean Sweep"));
        Assert.That(result.RecentGains.Events[0].XpEarned, Is.EqualTo(60));
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_ShouldEvaluateRankDefenseBeforeAwardingSprintBadges()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int year = 2026;
        const int weekNumber = 43;
        var priorWeekTime = new DateTime(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc);
        var sprintWeekTime = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);

        var course = new Course { Id = courseId, Code = "CSharp" };
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync((List<Course>)[course]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true
            });

        // Student 1 has 110 XP total (mostly from prior week), Rank 1, BestHallOfFameRank = 1, active in week 43 (+10 XP)
        var s1 = new StudentCourseProfile(1, courseId, periodId);
        s1.AwardChapterBonus(1, priorWeekTime, isBadgesEnabled: false); // 100 XP
        s1.AwardPassedTestXp(101, sprintWeekTime, isBadgesEnabled: false); // +10 XP -> 110 XP
        s1.EvaluateHallOfFameProgression(2, 1, priorWeekTime);

        // Student 2 has 90 XP total, all in week 43 (so #1 on Weekly Sprint -> will receive 320 XP of Sprint badges!)
        // Without evaluating rank defense BEFORE sprint badges, s2 would jump to 410 XP and break s1's Rank 1 defense!
        var s2 = new StudentCourseProfile(2, courseId, periodId);
        s2.AwardAssignmentBonus(1, sprintWeekTime, isBadgesEnabled: false); // 50 XP
        s2.AwardPassedTestXp(101, sprintWeekTime, isBadgesEnabled: false); // +10 XP
        s2.AwardPassedTestXp(102, sprintWeekTime, isBadgesEnabled: false); // +10 XP
        s2.AwardPassedTestXp(103, sprintWeekTime, isBadgesEnabled: false); // +10 XP
        s2.AwardPassedTestXp(104, sprintWeekTime, isBadgesEnabled: false); // +10 XP -> 90 XP total in week 43
        s2.EvaluateHallOfFameProgression(2, 2, sprintWeekTime);

        List<StudentCourseProfile> profiles = [s1, s2];

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync(profiles);
        _studentCourseProfileRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<StudentCourseProfile>()))
            .ReturnsAsync((StudentCourseProfile p) => p);
        _assignmentRepositoryMock.Setup(r => r.GetCourseTestIdsAsync(courseId, periodId))
            .ReturnsAsync((List<int>)[101, 102, 103, 104]);

        await _service.AwardWeeklySprintBadgesAsync(year, weekNumber, periodId);

        // s1 defended Rank 1 before s2 received sprint badge XP
        Assert.That(s1.Events.Any(e => e.EventType == GamificationEventType.HallOfFameRankDefended && e.XpEarned == 5), Is.True);
        // s2 earned SprintGold..SprintTop5 (+320 XP)
        Assert.That(s2.Badges.Any(b => b.Badge == Badge.SprintGold), Is.True);
        Assert.That(s2.TotalXp, Is.EqualTo(90 + 320));
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenBadgeXpCausesHallOfFameOvertake_ShouldIncludeBadgeXpInProgression()
    {
        const int courseId = 10;
        const int periodId = 1;
        const int assignmentId = 42;
        const int currentStudentId = 2;
        var baseTime = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment
        {
            Id = assignmentId,
            TopicId = 7,
            Topic = chapter
        };
        assignment.LoadTests((List<Test>)
        [
            new() { Id = 1, TestName = "Test1" },
            new() { Id = 2, TestName = "Test2" }
        ]);

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsLeaderboardEnabled = true,
                IsBadgesEnabled = true,
                IsWeeklyStreakEnabled = true
            });

        // Competitor is ahead at 25 XP (from 2 tests without badges -> 20 XP? Use 20 XP + 5 defense = 25 XP)
        var competitor = new StudentCourseProfile(1, courseId, periodId);
        competitor.AwardPassedTestXp(1, baseTime.AddMinutes(-10), isBadgesEnabled: false);
        competitor.AwardPassedTestXp(2, baseTime.AddMinutes(-10), isBadgesEnabled: false); // 20 XP

        var currentStudent = new StudentCourseProfile(currentStudentId, courseId, periodId);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(currentStudentId, courseId, periodId))
            .ReturnsAsync(currentStudent);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync([competitor, currentStudent]);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(7))
            .ReturnsAsync((List<Assignment>)[assignment]);

        // Current student passes 1 test: +10 XP + 20 XP (FirstSpark) = 30 XP -> surpasses competitor at 20 XP and earns +4 XP overtake bonus!
        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = currentStudentId,
            CreateDateTime = baseTime,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        Assert.That(currentStudent.TotalXp, Is.EqualTo(34)); // 10 + 20 (FirstSpark) + 4 (Overtake)
        Assert.That(currentStudent.BestHallOfFameRank, Is.EqualTo(1));
        Assert.That(currentStudent.Events.Any(e => e.EventType == GamificationEventType.HallOfFameOvertake && e.XpEarned == 4), Is.True);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenNonAuthenticCompletionAndRequired_WithholdsAssignmentQuickAndChapterBonuses()
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 5;
        var weekday = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment { Id = assignmentId, TopicId = 7, Topic = chapter };
        assignment.LoadTests((List<Test>)[new() { Id = 1, TestName = "Test1" }]);
        chapter.Assignments = (List<Assignment>)[assignment];

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(7)).ReturnsAsync((List<Assignment>)[assignment]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsBadgesEnabled = true,
                RequireAuthenticCompletion = true
            });

        var profile = new StudentCourseProfile(userId, courseId, periodId);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(assignmentId, courseId, periodId))
            .ReturnsAsync(0);

        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(assignment, userId, It.IsAny<IReadOnlySet<int>>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, false, 1, 1, TimeSpan.FromMinutes(1), weekday.AddMinutes(-1), weekday, false));

        var testRun = new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = weekday,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }]
        };

        await _service.ProcessTestRunAsync(testRun);

        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(1));
        Assert.That(profile.HasCompletedAssignment(assignmentId), Is.True);
        Assert.That(profile.HasCompletedAssignmentAuthentically(assignmentId), Is.False);
        Assert.That(profile.HasCompletedChapter(7), Is.True);
        Assert.That(profile.TotalXp, Is.EqualTo(10 + Badge.FirstSpark.XpReward + Badge.FirstVictory.XpReward + Badge.SpeedDemon.XpReward + Badge.CleanSweep.XpReward));
    }

    [Test]
    public async Task GetHallOfFameAndWeeklySprint_NonAuthenticCompletionsCount_ExposedOnlyForLector()
    {
        const int courseId = 10;
        const int periodId = 1;
        var eventTime = DateTime.UtcNow;

        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsLeaderboardEnabled = true,
                IsWeeklyStreakEnabled = true
            });

        var p1 = new StudentCourseProfile(1, courseId, periodId) { User = new User { FirstName = "A", LastName = "One" } };
        p1.AwardPassedTestXp(1, eventTime, isBadgesEnabled: false);
        p1.AwardAssignmentBonus(101, eventTime, isBadgesEnabled: false, isAuthentic: false);

        _studentCourseProfileRepositoryMock.Setup(r => r.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync([p1]);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetForWeeklySprintLeaderboardAsync(courseId, periodId, It.IsAny<DateTime>()))
            .ReturnsAsync([p1]);

        var hofStudent = await _service.GetHallOfFameLeaderboardAsync(courseId, 1, periodId, isLector: false);
        var hofLector = await _service.GetHallOfFameLeaderboardAsync(courseId, 999, periodId, isLector: true);
        var sprintStudent = await _service.GetWeeklySprintLeaderboardAsync(courseId, 1, periodId, isLector: false);
        var sprintLector = await _service.GetWeeklySprintLeaderboardAsync(courseId, 999, periodId, isLector: true);

        Assert.That(hofStudent.Entries[0].NonAuthenticCompletionsCount, Is.Null);
        Assert.That(hofLector.Entries[0].NonAuthenticCompletionsCount, Is.EqualTo(1));
        Assert.That(sprintStudent[0].NonAuthenticCompletionsCount, Is.Null);
        Assert.That(sprintLector[0].NonAuthenticCompletionsCount, Is.EqualTo(1));
    }

    [Test]
    public async Task RetroactiveAuthenticityReclaim_PreviewDoesNotMutateAndApplyUpdatesProfileWithPendingNotice()
    {
        const int courseId = 10;
        const int periodId = 1;
        var t1 = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment { Id = 42, TopicId = 7, Topic = chapter };
        assignment.LoadTests((List<Test>)[new() { Id = 1, TestName = "T1" }]);
        chapter.Assignments = (List<Assignment>)[assignment];

        var studentProfile = new StudentCourseProfile(5, courseId, periodId)
        {
            User = new User { FirstName = "Alice", LastName = "Dev" }
        };
        studentProfile.AwardPassedTestXp(1, t1, isBadgesEnabled: false); // +10
        studentProfile.AwardAssignmentBonus(42, t1, previousCompletionsCount: 0, isBadgesEnabled: true, isAuthentic: true); // +50 + 50 + badges
        studentProfile.AwardChapterBonus(7, t1, isBadgesEnabled: false, isAuthentic: true); // +100

        _authenticityServiceMock.Setup(s => s.GetCourseTopicsWithAssignmentsAndTestsAsync(courseId, periodId))
            .ReturnsAsync([chapter]);
        _authenticityServiceMock
            .Setup(s => s.EvaluateForUserAsync(42, 5, It.IsAny<IReadOnlySet<int>>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, false, 1, 1, TimeSpan.FromMinutes(1), t1, t1, false));
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync([studentProfile]);

        int xpBefore = studentProfile.TotalXp;
        var preview = await _service.PreviewRetroactiveAuthenticityReclaimAsync(courseId, periodId);

        Assert.That(preview.AffectedStudentsCount, Is.EqualTo(1));
        Assert.That(preview.TotalXpToReclaim, Is.EqualTo(200));
        Assert.That(preview.StudentImpacts[0].DisplayName, Is.EqualTo("Alice Dev"));
        Assert.That(preview.Applied, Is.False);
        Assert.That(studentProfile.TotalXp, Is.EqualTo(xpBefore));
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateRangeAsync(It.IsAny<IEnumerable<StudentCourseProfile>>()), Times.Never);

        var applied = await _service.ApplyRetroactiveAuthenticityReclaimAsync(courseId, periodId);

        Assert.That(applied.TotalXpToReclaim, Is.EqualTo(200));
        Assert.That(studentProfile.TotalXp, Is.EqualTo(xpBefore - 200));
        Assert.That(studentProfile.HasPendingRetroactiveXpAdjustment(), Is.True);
        _studentCourseProfileRepositoryMock.Verify(r => r.UpdateRangeAsync(It.IsAny<IEnumerable<StudentCourseProfile>>()), Times.Once);
    }

    [Test]
    public async Task AwardWeeklySprintBadgesAsync_WhenNoActivePeriodFound_ShouldReturnEarlyWithoutLoadingCourses()
    {
        _periodRepositoryMock.Setup(r => r.GetPeriodAsync(null)).ReturnsAsync((IPeriod)null);

        await _service.AwardWeeklySprintBadgesAsync(2026, 42);

        _courseRepositoryMock.Verify(r => r.GetAllAsync(), Times.Never);
    }

    [Test]
    public async Task PreviewRetroactiveAuthenticityReclaimAsync_ForProjectAssignment_UsesTeamAuthenticityEvaluationAndCache()
    {
        const int courseId = 10;
        const int periodId = 1;
        var t1 = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);

        var project = new Project(courseId) { Id = 8, PeriodId = periodId };
        var assignment = new Assignment { Id = 43, TopicId = 8, Topic = project };
        assignment.LoadTests((List<Test>)[new() { Id = 1, TestName = "T1" }]);
        project.Assignments = (List<Assignment>)[assignment];

        var p1 = new StudentCourseProfile(5, courseId, periodId) { User = new User { FirstName = "Alice", LastName = "Dev" } };
        p1.AwardAssignmentBonus(43, t1, previousCompletionsCount: 0, isBadgesEnabled: false, isAuthentic: true);

        var p2 = new StudentCourseProfile(6, courseId, periodId) { User = new User { FirstName = "Bob", LastName = "Dev" } };
        p2.AwardAssignmentBonus(43, t1, previousCompletionsCount: 1, isBadgesEnabled: false, isAuthentic: true);

        _authenticityServiceMock.Setup(s => s.GetCourseTopicsWithAssignmentsAndTestsAsync(courseId, periodId))
            .ReturnsAsync([project]);
        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(5)).ReturnsAsync([new ProjectTeam { Id = 99, ProjectId = 8 }]);
        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(6)).ReturnsAsync([new ProjectTeam { Id = 99, ProjectId = 8 }]);
        _authenticityServiceMock
            .Setup(s => s.EvaluateForTeamAsync(43, 99, It.IsAny<IReadOnlySet<int>>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, false, 1, 1, TimeSpan.FromMinutes(1), t1, t1, false));
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByCourseAndPeriodAsync(courseId, periodId))
            .ReturnsAsync([p1, p2]);

        var preview = await _service.PreviewRetroactiveAuthenticityReclaimAsync(courseId, periodId);

        Assert.That(preview.AffectedStudentsCount, Is.EqualTo(2));
        _authenticityServiceMock.Verify(
            s => s.EvaluateForTeamAsync(43, 99, It.IsAny<IReadOnlySet<int>>(), It.IsAny<DateTime?>()),
            Times.Once);
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenNonAuthenticAssignmentIsLaterRedoneAuthentically_ShouldUpgradeAssignmentSpeedAndChapterBonuses()
    {
        const int assignmentId = 42;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 5;
        var initialCompletionTime = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);
        var authenticRedoTime = initialCompletionTime.AddDays(7);

        var chapter = new Chapter { Id = 7, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment { Id = assignmentId, TopicId = 7, Topic = chapter };
        assignment.LoadTests((List<Test>)[new() { Id = 1, TestName = "Test1" }, new() { Id = 2, TestName = "Test2" }]);
        chapter.Assignments = (List<Assignment>)[assignment];

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(7)).ReturnsAsync((List<Assignment>)[assignment]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = true,
                IsBadgesEnabled = true,
                RequireAuthenticCompletion = true
            });

        var profile = new StudentCourseProfile(userId, courseId, periodId);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(assignmentId, courseId, periodId))
            .ReturnsAsync(0);

        // First completion is non-authentic
        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(assignment, userId, It.IsAny<IReadOnlySet<int>>(), initialCompletionTime))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, false, 0, 0, TimeSpan.Zero, initialCompletionTime, initialCompletionTime, true));

        await _service.ProcessTestRunAsync(new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = initialCompletionTime,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }, new() { TestId = 2, Passed = true }]
        });

        int xpAfterNonAuthentic = profile.TotalXp;
        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(1));
        Assert.That(profile.HasCompletedAssignmentAuthentically(assignmentId), Is.False);
        Assert.That(profile.WeeklyStreak.CurrentStreak, Is.EqualTo(1));

        // Redo completion next week is evaluated as authentic
        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(assignment, userId, It.IsAny<IReadOnlySet<int>>(), authenticRedoTime))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, true, 2, 2, TimeSpan.FromMinutes(10), authenticRedoTime.AddMinutes(-10), authenticRedoTime, false));

        await _service.ProcessTestRunAsync(new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = authenticRedoTime,
            TestResults = (List<TestResult>)[new() { TestId = 1, Passed = true }, new() { TestId = 2, Passed = true }]
        });

        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(0));
        Assert.That(profile.HasCompletedAssignmentAuthentically(assignmentId), Is.True);
        Assert.That(profile.WeeklyStreak.CurrentStreak, Is.EqualTo(2));
        Assert.That(profile.Events.Count(e => e.EventType == GamificationEventType.PassedTest), Is.EqualTo(2));
        Assert.That(profile.Events.Single(e => e.EventType == GamificationEventType.AssignmentCompleted && e.TargetId == assignmentId).XpEarned, Is.EqualTo(50));
        Assert.That(profile.Events.Single(e => e.EventType == GamificationEventType.AssignmentCompletedQuickly && e.TargetId == assignmentId).XpEarned, Is.EqualTo(50));
        Assert.That(profile.Events.Single(e => e.EventType == GamificationEventType.ChapterCompleted && e.TargetId == 7).XpEarned, Is.EqualTo(100));
        Assert.That(profile.TotalXp, Is.EqualTo(xpAfterNonAuthentic + 50 + 50 + 100 + Badge.WarmingUp.XpReward));
    }

    [Test]
    public async Task ProcessTestRunAsync_WhenBulkJumpCompletionViolatesPacing_WithholdsAssignmentCompletionXpUntilAuthenticRedo()
    {
        const int assignmentId = 43;
        const int courseId = 10;
        const int periodId = 1;
        const int userId = 6;
        var initialCompletionTime = new DateTime(2026, 10, 20, 12, 12, 0, DateTimeKind.Utc);
        var authenticRedoTime = initialCompletionTime.AddHours(1);

        var chapter = new Chapter { Id = 8, CourseId = courseId, PeriodId = periodId };
        var assignment = new Assignment { Id = assignmentId, TopicId = 8, Topic = chapter };
        List<Test> tenTests = Enumerable.Range(1, 10).Select(i => new Test { Id = i, TestName = $"Test{i}" }).ToList();
        assignment.LoadTests(tenTests);
        chapter.Assignments = (List<Assignment>)[assignment];

        _assignmentRepositoryMock.Setup(r => r.GetSingleWithTestsAndCourseAsync(assignmentId)).ReturnsAsync(assignment);
        _assignmentRepositoryMock.Setup(r => r.GetByTopicWithTests(8)).ReturnsAsync((List<Assignment>)[assignment]);
        _courseGamificationConfigRepositoryMock.Setup(r => r.GetByCourseIdAsync(courseId))
            .ReturnsAsync(new CourseGamificationConfig(courseId)
            {
                IsGamificationEnabled = true,
                IsWeeklyStreakEnabled = false,
                IsBadgesEnabled = false,
                RequireAuthenticCompletion = true
            });

        var profile = new StudentCourseProfile(userId, courseId, periodId);
        _studentCourseProfileRepositoryMock.Setup(r => r.GetByUserCourseAndPeriodAsync(userId, courseId, periodId))
            .ReturnsAsync(profile);
        _studentCourseProfileRepositoryMock.Setup(r => r.CountAssignmentCompletionsAsync(assignmentId, courseId, periodId))
            .ReturnsAsync(0);

        // Completion rejected due to bulk progress pacing violation (e.g. 0/10 -> 9/10 in 1m -> 10/10 at 12m)
        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(assignment, userId, It.IsAny<IReadOnlySet<int>>(), initialCompletionTime))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(
                IsCompleted: true,
                IsAuthentic: false,
                CodeChangeRunsCount: 2,
                ProgressRunsCount: 2,
                ElapsedTime: TimeSpan.FromMinutes(12),
                FirstActivityUtc: initialCompletionTime.AddMinutes(-12),
                FirstCompletionUtc: initialCompletionTime,
                UsedFallbackProgressCount: false,
                RequiredProgressRuns: 2,
                RequiredElapsedTime: TimeSpan.FromMinutes(10),
                SolutionFileLocDelta: 48,
                HasSolutionFiles: true,
                HasHighBaselinePassRate: false,
                HasBulkProgressPacingViolation: true));

        List<TestResult> allPassedResults = Enumerable.Range(1, 10).Select(id => new TestResult { TestId = id, Passed = true }).ToList();

        await _service.ProcessTestRunAsync(new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = initialCompletionTime,
            TestResults = allPassedResults
        });

        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(1));
        Assert.That(profile.HasCompletedAssignmentAuthentically(assignmentId), Is.False);
        Assert.That(
            profile.Events.Single(e => e.EventType == GamificationEventType.AssignmentCompleted && e.TargetId == assignmentId).XpEarned,
            Is.EqualTo(0));

        // After reset and genuine paced completion
        _authenticityServiceMock
            .Setup(s => s.EvaluateForAssignmentCompletionAsync(assignment, userId, It.IsAny<IReadOnlySet<int>>(), authenticRedoTime))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(
                IsCompleted: true,
                IsAuthentic: true,
                CodeChangeRunsCount: 3,
                ProgressRunsCount: 3,
                ElapsedTime: TimeSpan.FromMinutes(12),
                FirstActivityUtc: authenticRedoTime.AddMinutes(-12),
                FirstCompletionUtc: authenticRedoTime,
                UsedFallbackProgressCount: false,
                RequiredProgressRuns: 2,
                RequiredElapsedTime: TimeSpan.FromMinutes(10),
                SolutionFileLocDelta: 48,
                HasSolutionFiles: true,
                HasHighBaselinePassRate: false,
                HasBulkProgressPacingViolation: false));

        await _service.ProcessTestRunAsync(new TestRun
        {
            AssignmentId = assignmentId,
            UserId = userId,
            CreateDateTime = authenticRedoTime,
            TestResults = allPassedResults
        });

        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(0));
        Assert.That(profile.HasCompletedAssignmentAuthentically(assignmentId), Is.True);
        Assert.That(
            profile.Events.Single(e => e.EventType == GamificationEventType.AssignmentCompleted && e.TargetId == assignmentId).XpEarned,
            Is.EqualTo(50));
    }
}

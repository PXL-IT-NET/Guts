using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.ProjectTeamAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate;
using Guts.Domain.TopicAggregate.ChapterAggregate;
using Guts.Domain.TopicAggregate.ProjectAggregate;
using Guts.Domain.ValueObjects;
using Moq;
using NUnit.Framework;

namespace Guts.Application.Tests.Services;

[TestFixture]
public class AssignmentAuthenticityServiceTests
{
    private AssignmentAuthenticityService _service;
    private Mock<ITestRunRepository> _testRunRepositoryMock;
    private Mock<ISolutionFileRepository> _solutionFileRepositoryMock;
    private Mock<IProjectTeamRepository> _projectTeamRepositoryMock;
    private Mock<ITopicRepository> _topicRepositoryMock;

    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly HashSet<int> TwoTests = [1, 2];

    [SetUp]
    public void Setup()
    {
        _testRunRepositoryMock = new Mock<ITestRunRepository>();
        _solutionFileRepositoryMock = new Mock<ISolutionFileRepository>();
        _projectTeamRepositoryMock = new Mock<IProjectTeamRepository>();
        _topicRepositoryMock = new Mock<ITopicRepository>();

        _service = new AssignmentAuthenticityService(
            _testRunRepositoryMock.Object,
            _solutionFileRepositoryMock.Object,
            _projectTeamRepositoryMock.Object,
            _topicRepositoryMock.Object);
    }

    [Test]
    public async Task EvaluateForAssignmentCompletionAsync_ChapterAssignment_EvaluatesPerUserRepositoriesWithLocDelta()
    {
        var assignment = new Assignment { Id = 10, TopicId = 5, Topic = new Chapter { Id = 5 } };
        DateTime completionTime = T0.AddMinutes(13);

        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 42, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(9), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(4, 42, completionTime, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, null, default))
            .ReturnsAsync([T0, T0.AddMinutes(5), T0.AddMinutes(9), completionTime]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, T0.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", "// starter")]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, completionTime.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", BuildLines(60))]);

        var result = await _service.EvaluateForAssignmentCompletionAsync(assignment, 42, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(3));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(3));
        Assert.That(result.SolutionFileLocDelta, Is.EqualTo(60));
        Assert.That(result.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(12)));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(2));
        Assert.That(result.HasSolutionFiles, Is.True);
        _testRunRepositoryMock.Verify(r => r.GetTeamTestRunSnapshotsForAssignmentAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>(), default), Times.Never);
    }

    [Test]
    public async Task EvaluateForAssignmentCompletionAsync_ProjectComponent_EvaluatesCombinedTeamRepositories()
    {
        var assignment = new Assignment { Id = 20, TopicId = 8, Topic = new Project { Id = 8 } };
        var team = new ProjectTeam { Id = 99, ProjectId = 8 };
        DateTime completionTime = T0.AddMinutes(11);

        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(42)).ReturnsAsync([team]);
        _testRunRepositoryMock
            .Setup(r => r.GetTeamTestRunSnapshotsForAssignmentAsync(20, 99, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 43, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, completionTime, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForTeamAsync(20, 99, null, default))
            .ReturnsAsync([T0, T0.AddMinutes(5), completionTime]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForTeamAsync(20, 99, T0.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(20, 42, "Service.cs", "// starter")]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForTeamAsync(20, 99, completionTime.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(20, 42, "Service.cs", BuildLines(18))]);

        var result = await _service.EvaluateForAssignmentCompletionAsync(assignment, 42, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(2));
        Assert.That(result.SolutionFileLocDelta, Is.EqualTo(18));
        Assert.That(result.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(1));
        _testRunRepositoryMock.Verify(r => r.GetUserTestRunSnapshotsForAssignmentAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>(), default), Times.Never);
    }

    [Test]
    public async Task EvaluateForUserAsync_SkipsFileContentQueries_WhenNoFileTimesOrSingleRunOrNotCompleted()
    {
        // Case 1: no file modify times
        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 42, T0.AddMinutes(3), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(6), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, null, default))
            .ReturnsAsync([]);

        AssignmentAuthenticityAssessment noFilesResult = await _service.EvaluateForUserAsync(10, 42, TwoTests);
        Assert.That(noFilesResult.IsAuthentic, Is.True);
        Assert.That(noFilesResult.HasSolutionFiles, Is.False);

        // Case 2: single-run completion
        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(11, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(11, 42, null, default))
            .ReturnsAsync([T0]);

        AssignmentAuthenticityAssessment singleRunResult = await _service.EvaluateForUserAsync(11, 42, TwoTests);
        Assert.That(singleRunResult.IsAuthentic, Is.False);

        // Case 3: not completed
        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(12, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(12, 42, null, default))
            .ReturnsAsync([T0]);

        AssignmentAuthenticityAssessment notCompletedResult = await _service.EvaluateForUserAsync(12, 42, TwoTests);
        Assert.That(notCompletedResult.IsCompleted, Is.False);

        _solutionFileRepositoryMock.Verify(
            r => r.GetAllLatestOfAssignmentForUserAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>()),
            Times.Never);
    }

    [Test]
    public async Task EvaluateForUserAsync_WithUpToDateUtc_CapsCompletionCutoff()
    {
        DateTime upToDate = T0.AddMinutes(12);
        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, upToDate, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 42, T0.AddMinutes(6), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, upToDate, default))
            .ReturnsAsync([T0, T0.AddMinutes(6), T0.AddMinutes(12)]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, It.IsAny<DateTime?>()))
            .ReturnsAsync([]);

        await _service.EvaluateForUserAsync(10, 42, TwoTests, upToDate);

        _solutionFileRepositoryMock.Verify(
            r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, T0.AddSeconds(2)),
            Times.Once);
        _solutionFileRepositoryMock.Verify(
            r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, upToDate.Add(AssignmentAuthenticityPolicy.SolutionFileCorrelationTolerance)),
            Times.Once);
    }

    [Test]
    public async Task GetCourseTopicsWithAssignmentsAndTestsAsync_DelegatesToTopicRepository()
    {
        IReadOnlyList<ITopic> topics = [new Chapter { Id = 1 }];
        _topicRepositoryMock.Setup(r => r.GetByCourseWithAssignmentsAndTestsAsync(10, 1)).ReturnsAsync(topics);

        var result = await _service.GetCourseTopicsWithAssignmentsAndTestsAsync(10, 1);

        Assert.That(result, Is.SameAs(topics));
    }

    [Test]
    public async Task EvaluateForUserAsync_NonAuthenticThenResetAndAuthenticRedo_LoadsSolutionFilesForResetWindowAndReturnsAuthentic()
    {
        DateTime resetTime = T0.AddMinutes(5);
        DateTime completionTime = T0.AddMinutes(18);

        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
                new TestRunSnapshot(2, 42, resetTime, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(11), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(4, 42, completionTime, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, null, default))
            .ReturnsAsync([T0, resetTime, T0.AddMinutes(11), completionTime]);

        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, resetTime.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", "// starter")]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, completionTime.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", BuildLines(60))]);

        var result = await _service.EvaluateForUserAsync(10, 42, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.SolutionFileLocDelta, Is.EqualTo(60));
        Assert.That(result.FirstActivityUtc, Is.EqualTo(resetTime));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(completionTime));
    }

    [Test]
    public async Task EvaluateForUserAsync_RapidBulkJumpThenWait_ReturnsNonAuthenticWithBulkViolation()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        DateTime bulkJumpTime = T0.AddMinutes(1);
        DateTime completionTime = T0.AddMinutes(12);

        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, null, default))
            .ReturnsAsync([
                BuildRun(1, 42, T0, tenTests, 0),
                BuildRun(2, 42, bulkJumpTime, tenTests, 9),
                BuildRun(3, 42, completionTime, tenTests, 10)
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, null, default))
            .ReturnsAsync([T0, bulkJumpTime, completionTime]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, T0.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", "// starter")]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetAllLatestOfAssignmentForUserAsync(10, 42, completionTime.AddSeconds(2)))
            .ReturnsAsync([SolutionFile.CreateNew(10, 42, "Calc.cs", BuildLines(48))]);

        var result = await _service.EvaluateForUserAsync(10, 42, tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.HasBulkProgressPacingViolation, Is.True);
        Assert.That(result.HasHighBaselinePassRate, Is.False);
    }

    private static TestRunSnapshot BuildRun(int runId, int userId, DateTime timestampUtc, IReadOnlySet<int> testIds, int passedCount)
    {
        return new TestRunSnapshot(
            runId,
            userId,
            timestampUtc,
            testIds.Select(id => new TestResultSnapshot(id, id <= passedCount)).ToList());
    }

    private static string BuildLines(int count)
    {
        return string.Join(Environment.NewLine, Enumerable.Range(1, count).Select(i => $"int x{i} = {i};"));
    }
}

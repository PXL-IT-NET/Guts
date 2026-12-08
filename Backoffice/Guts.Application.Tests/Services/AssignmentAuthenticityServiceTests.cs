using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.ProjectTeamAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate;
using Guts.Domain.TopicAggregate.ChapterAggregate;
using Guts.Domain.TopicAggregate.ProjectAggregate;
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
    public async Task EvaluateForAssignmentCompletionAsync_ChapterAssignment_EvaluatesPerUserRepositories()
    {
        var assignment = new Assignment { Id = 10, TopicId = 5, Topic = new Chapter { Id = 5 } };

        _testRunRepositoryMock
            .Setup(r => r.GetUserTestRunSnapshotsForAssignmentAsync(10, 42, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 42, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(11), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForUserAsync(10, 42, null, default))
            .ReturnsAsync([T0, T0.AddMinutes(5), T0.AddMinutes(11)]);

        var result = await _service.EvaluateForAssignmentCompletionAsync(assignment, 42, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(2));
        _testRunRepositoryMock.Verify(r => r.GetTeamTestRunSnapshotsForAssignmentAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>(), default), Times.Never);
    }

    [Test]
    public async Task EvaluateForAssignmentCompletionAsync_ProjectComponent_EvaluatesCombinedTeamRepositories()
    {
        var assignment = new Assignment { Id = 20, TopicId = 8, Topic = new Project { Id = 8 } };
        var team = new ProjectTeam { Id = 99, ProjectId = 8 };

        _projectTeamRepositoryMock.Setup(r => r.GetByUserAsync(42)).ReturnsAsync([team]);
        _testRunRepositoryMock
            .Setup(r => r.GetTeamTestRunSnapshotsForAssignmentAsync(20, 99, null, default))
            .ReturnsAsync([
                new TestRunSnapshot(1, 42, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 43, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 42, T0.AddMinutes(11), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ]);
        _solutionFileRepositoryMock
            .Setup(r => r.GetModifyDateTimesForTeamAsync(20, 99, null, default))
            .ReturnsAsync([T0, T0.AddMinutes(5), T0.AddMinutes(11)]);

        var result = await _service.EvaluateForAssignmentCompletionAsync(assignment, 42, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(2));
        _testRunRepositoryMock.Verify(r => r.GetUserTestRunSnapshotsForAssignmentAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>(), default), Times.Never);
    }

    [Test]
    public async Task GetCourseTopicsWithAssignmentsAndTestsAsync_DelegatesToTopicRepository()
    {
        IReadOnlyList<ITopic> topics = [new Chapter { Id = 1 }];
        _topicRepositoryMock.Setup(r => r.GetByCourseWithAssignmentsAndTestsAsync(10, 1)).ReturnsAsync(topics);

        var result = await _service.GetCourseTopicsWithAssignmentsAndTestsAsync(10, 1);

        Assert.That(result, Is.SameAs(topics));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Dtos;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Application.Tests.Builders;
using Guts.Common.Extensions;
using Guts.Domain.CourseAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.PeriodAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.Tests.Builders;
using Guts.Domain.TopicAggregate.ChapterAggregate;
using Moq;
using NUnit.Framework;

namespace Guts.Application.Tests.Services;

[TestFixture]
public class ChapterServiceTests
{
    private ChapterService _service;

    private Mock<IChapterRepository> _chapterRepositoryMock;
    private Mock<ITopicRepository> _topicRepositoryMock;
    private Mock<IPeriodRepository> _periodRepositoryMock;
    private Mock<ICourseRepository> _courseRepositoryMock;
    private Mock<IAssignmentService> _assignmentServiceMock;

    [SetUp]
    public void Setup()
    {
        _chapterRepositoryMock = new Mock<IChapterRepository>();
        _topicRepositoryMock = new Mock<ITopicRepository>();
        _periodRepositoryMock = new Mock<IPeriodRepository>();
        _courseRepositoryMock = new Mock<ICourseRepository>();
        _assignmentServiceMock = new Mock<IAssignmentService>();

        _service = new ChapterService(_chapterRepositoryMock.Object,
            _topicRepositoryMock.Object,
            _courseRepositoryMock.Object, 
            _periodRepositoryMock.Object,
            _assignmentServiceMock.Object);
    }

    [Test]
    public void GetChaptersOfCourseAsyncShouldReturnEmptyListWhenNotCurrentPeriodIsFound()
    {
        //Arrange
        int courseId = Random.Shared.NextPositive();
        int? periodId = Random.Shared.NextPositive();
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(It.IsAny<int?>())).Throws<DataNotFoundException>();

        //Act
        var result = _service.GetChaptersOfCourseAsync(courseId, periodId).Result;

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(periodId), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.GetByCourseIdAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void GetChaptersOfCourseAsyncShouldRetrieveChaptersFromRepository()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();
        int courseId = Random.Shared.NextPositive();
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(existingPeriod.Id)).ReturnsAsync(existingPeriod);

        var chaptersOfCourse = new List<Chapter>();
        _chapterRepositoryMock.Setup(repo => repo.GetByCourseIdAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(chaptersOfCourse);

        //Act
        var result = _service.GetChaptersOfCourseAsync(courseId, existingPeriod.Id).Result;

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(existingPeriod.Id), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.GetByCourseIdAsync(courseId, existingPeriod.Id), Times.Once);
        Assert.That(result, Is.Not.Null);
    }

    [Test]
    public void GetOrCreateChapterAsyncShouldReturnChapterIfItExistsForTheCurrentPeriod()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();
        string courseCode = Guid.NewGuid().ToString();
        Chapter existingChapter = new ChapterBuilder().WithId()
            .WithCourse(courseCode)
            .WithPeriod(existingPeriod).Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(existingPeriod.Id)).ReturnsAsync(existingPeriod);

        _chapterRepositoryMock.Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(existingChapter);

        //Act
        Chapter result = _service.GetOrCreateChapterAsync(courseCode, existingChapter.Code, existingPeriod.Id).Result;

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(existingPeriod.Id), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.GetSingleAsync(courseCode, existingChapter.Code, existingPeriod.Id), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.AddAsync(It.IsAny<Chapter>()), Times.Never);
        Assert.That(result, Is.EqualTo(existingChapter));
    }

    [Test]
    public void GetOrCreateChapterAsync_ShouldThrowDataNotFoundExceptionWhenNoCurrentPeriodIsFound()
    {
        //Arrange
        string courseCode = Guid.NewGuid().ToString();
        Chapter existingChapter = new ChapterBuilder().WithId().Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(It.IsAny<int?>())).Throws<DataNotFoundException>();

        //Act + Assert
        Assert.That(() => _service.GetOrCreateChapterAsync(courseCode, existingChapter.Code, null).Result,
            Throws.InstanceOf<AggregateException>().With.Matches((AggregateException ex) =>
                ex.InnerExceptions.OfType<DataNotFoundException>().Any()));
    }

    [Test]
    public void GetOrCreateChapterAsyncShouldCreateChapterIfItDoesNotExist()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(existingPeriod.Id)).ReturnsAsync(existingPeriod);

        Course existingCourse = new CourseBuilder().WithId().Build();

        _courseRepositoryMock.Setup(repo => repo.GetSingleAsync(It.IsAny<string>())).ReturnsAsync(existingCourse);

        _chapterRepositoryMock.Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
            .Throws<DataNotFoundException>();

        Chapter addedChapter = new ChapterBuilder().WithId().Build();

        _chapterRepositoryMock.Setup(repo => repo.AddAsync(It.IsAny<Chapter>())).ReturnsAsync(addedChapter);


        //Act
        Chapter result = _service.GetOrCreateChapterAsync(existingCourse.Code, addedChapter.Code, existingPeriod.Id).Result;

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(existingPeriod.Id), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.GetSingleAsync(existingCourse.Code, addedChapter.Code, existingPeriod.Id), Times.Once);
        _chapterRepositoryMock.Verify(
            repo => repo.AddAsync(It.Is<Chapter>(ch =>
                ch.PeriodId == existingPeriod.Id && ch.CourseId == existingCourse.Id &&
                ch.Code == addedChapter.Code)), Times.Once);

        _courseRepositoryMock.Verify(repo => repo.GetSingleAsync(existingCourse.Code), Times.Once);

        Assert.That(result, Is.EqualTo(addedChapter));
    }

    [Test]
    public void LoadChapterAsync_ShouldLoadTheChapterWithItsAssignments()
    {
        //Arrange
        var existingPeriod = new PeriodBuilder().WithId().Build();
        Chapter existingChapter = new ChapterBuilder().WithId()
            .WithPeriod(existingPeriod).Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ReturnsAsync(existingPeriod);

        _chapterRepositoryMock.Setup(repo => repo.LoadWithAssignmentsAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(existingChapter);

        //Act
        Chapter chapter = _service.LoadChapterAsync(existingChapter.CourseId, existingChapter.Code, null).Result;

        //Assert
        Assert.That(chapter, Is.EqualTo(existingChapter));
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(null), Times.Once);
        _chapterRepositoryMock.Verify(repo => repo.LoadWithAssignmentsAsync(existingChapter.CourseId, existingChapter.Code, existingPeriod.Id), Times.Once);
    }

    [Test]
    public void LoadChapterWithTestsAsync_ShouldLoadTheChapterItsAssignmentsAndItsTests()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();
        var courseCode = Guid.NewGuid().ToString();
        var existingChapter = new ChapterBuilder().WithId()
            .WithCourse(courseCode)
            .WithPeriod(existingPeriod).Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ReturnsAsync(existingPeriod);

        _chapterRepositoryMock.Setup(repo => repo.LoadWithAssignmentsAndTestsAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(existingChapter);

        //Act
        var result = _service.LoadChapterWithTestsAsync(existingChapter.CourseId, existingChapter.Code).Result;

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(null), Times.Once);

        _chapterRepositoryMock.Verify();

        _chapterRepositoryMock.Verify(repo => repo.LoadWithAssignmentsAndTestsAsync(existingChapter.CourseId, existingChapter.Code, existingPeriod.Id), Times.Once);

        Assert.That(result, Is.EqualTo(existingChapter));
    }

    [Test]
    public void LoadChapterWithTestsAsync_ShouldThrowDataNotFoundExceptionWhenChapterDoesNotExists()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ReturnsAsync(existingPeriod);
        _chapterRepositoryMock.Setup(repo => repo.LoadWithAssignmentsAndTestsAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>()))
            .Throws<DataNotFoundException>();

        var courseId = Random.Shared.NextPositive();
        var chapterCode = Guid.NewGuid().ToString();

        //Act
        Assert.That(() => _service.LoadChapterWithTestsAsync(courseId, chapterCode),
            Throws.InstanceOf<DataNotFoundException>());
    }

    [Test]
    public void GetResultsForUserAsync_ShouldRetrieveLastTestsResultsOfUserForEachAssignment()
    {
        //Arrange
        int userId = Random.Shared.NextPositive();
        int numberOfAssignments = Random.Shared.Next(3, 10);
        Chapter chapter = new ChapterBuilder().WithId().WithAssignments(numberOfAssignments, 1).Build();

        AssignmentResultDto assignmentResultDto = new AssignmentResultDto();
        _assignmentServiceMock
            .Setup(service => service.GetResultsForUserAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(assignmentResultDto);

        //Act
        IReadOnlyList<AssignmentResultDto> results = _service.GetResultsForUserAsync(chapter, userId, null).Result;

        //Assert
        Assert.That(results, Has.Count.EqualTo(numberOfAssignments));
        _assignmentServiceMock.Verify(
            service => service.GetResultsForUserAsync(
                It.Is<int>(assignmentId => chapter.Assignments.Any(e => e.Id == assignmentId)), userId, null),
            Times.Exactly(numberOfAssignments));
        _assignmentServiceMock.Verify(
            service => service.EvaluateAuthenticityForUserAsync(
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IReadOnlySet<int>>(), It.IsAny<DateTime?>()),
            Times.Never);
    }

    [Test]
    public async Task GetResultsForUserAsync_ShouldPopulateIsAuthenticOnlyForCompletedAssignments()
    {
        int userId = Random.Shared.NextPositive();
        Chapter chapter = new ChapterBuilder().WithId().WithAssignments(3, 1).Build();
        var assignments = chapter.Assignments.ToList();
        var authenticAssignment = assignments[0];
        var nonAuthenticAssignment = assignments[1];
        var incompleteAssignment = assignments[2];

        _assignmentServiceMock
            .Setup(s => s.GetResultsForUserAsync(authenticAssignment.Id, userId, null))
            .ReturnsAsync(new AssignmentResultDto
            {
                AssignmentId = authenticAssignment.Id,
                TestResults = [new TestResult { TestId = authenticAssignment.Tests.First().Id, Passed = true }]
            });
        _assignmentServiceMock
            .Setup(s => s.GetResultsForUserAsync(nonAuthenticAssignment.Id, userId, null))
            .ReturnsAsync(new AssignmentResultDto
            {
                AssignmentId = nonAuthenticAssignment.Id,
                TestResults = [new TestResult { TestId = nonAuthenticAssignment.Tests.First().Id, Passed = true }]
            });
        _assignmentServiceMock
            .Setup(s => s.GetResultsForUserAsync(incompleteAssignment.Id, userId, null))
            .ReturnsAsync(new AssignmentResultDto
            {
                AssignmentId = incompleteAssignment.Id,
                TestResults = [new TestResult { TestId = incompleteAssignment.Tests.First().Id, Passed = false }]
            });

        _assignmentServiceMock
            .Setup(s => s.EvaluateAuthenticityForUserAsync(authenticAssignment.Id, userId, It.IsAny<IReadOnlySet<int>>(), null))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, true, 2, 2, TimeSpan.FromMinutes(10), DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow, false));
        _assignmentServiceMock
            .Setup(s => s.EvaluateAuthenticityForUserAsync(nonAuthenticAssignment.Id, userId, It.IsAny<IReadOnlySet<int>>(), null))
            .ReturnsAsync(new AssignmentAuthenticityAssessment(true, false, 0, 0, TimeSpan.Zero, DateTime.UtcNow, DateTime.UtcNow, true));

        IReadOnlyList<AssignmentResultDto> results = await _service.GetResultsForUserAsync(chapter, userId, null);

        Assert.That(results.First(r => r.AssignmentId == authenticAssignment.Id).IsAuthentic, Is.True);
        Assert.That(results.First(r => r.AssignmentId == nonAuthenticAssignment.Id).IsAuthentic, Is.False);
        Assert.That(results.First(r => r.AssignmentId == incompleteAssignment.Id).IsAuthentic, Is.Null);
        _assignmentServiceMock.Verify(
            s => s.EvaluateAuthenticityForUserAsync(incompleteAssignment.Id, userId, It.IsAny<IReadOnlySet<int>>(), null),
            Times.Never);
    }

    [Test]
    public void GetChapterStatisticsAsyncShouldRetrieveTestResultsForEachAssignmentAndConvertThemToStatistics()
    {
        //Arrange
        var numberOfAssignments = Random.Shared.Next(2, 5);
        var chapter = new ChapterBuilder().WithId().WithAssignments(numberOfAssignments, 1).Build();
        var nowUtc = DateTime.UtcNow;

        var assignmentStatisticsDto = new AssignmentStatisticsDto();
        _assignmentServiceMock
            .Setup(service => service.GetAssignmentUserStatisticsAsync(It.IsAny<int>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(assignmentStatisticsDto);

        //Act
        var results = _service.GetChapterStatisticsAsync(chapter, nowUtc).Result;

        //Assert
        Assert.That(results, Has.Count.EqualTo(numberOfAssignments));
        _assignmentServiceMock.Verify(
            service => service.GetAssignmentUserStatisticsAsync(
                It.Is<int>(assignmentId => chapter.Assignments.Any(e => e.Id == assignmentId)), nowUtc),
            Times.Exactly(numberOfAssignments));
    }

    [Test]
    public void UpdateChapterAsync_ShouldUpdateChapterForCurrentPeriod()
    {
        //Arrange
        Period existingPeriod = new PeriodBuilder().WithId().Build();
        int courseId = Random.Shared.NextPositive();
        string chapterCode = Random.Shared.NextString();
        string description = Random.Shared.NextString();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ReturnsAsync(existingPeriod);

        //Act
        _service.UpdateChapterAsync(courseId, chapterCode, description).Wait();

        //Assert
        _periodRepositoryMock.Verify(repo => repo.GetPeriodAsync(null), Times.Once);
        _topicRepositoryMock.Verify(repo => repo.UpdateAsync(courseId, chapterCode, existingPeriod.Id, description), Times.Once);
    }

    [Test]
    public void UpdateChapterAsync_ShouldThrowDataNotFoundExceptionWhenNoCurrentPeriodIsFound()
    {
        //Arrange
        int courseId = Random.Shared.NextPositive();
        string chapterCode = Random.Shared.NextString();
        string description = Random.Shared.NextString();

        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ThrowsAsync(new DataNotFoundException());

        //Act + Assert
        Assert.That(() => _service.UpdateChapterAsync(courseId, chapterCode, description),
            Throws.InstanceOf<DataNotFoundException>());
        _topicRepositoryMock.Verify(repo => repo.UpdateAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }
}
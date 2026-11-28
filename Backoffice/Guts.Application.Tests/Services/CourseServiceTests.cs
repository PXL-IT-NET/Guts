using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Dtos;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Application.Services.Deletion;
using Guts.Application.Tests.Builders;
using Guts.Domain.DeletionJobAggregate;
using Guts.Domain.Tests.Builders;
using Guts.Domain.CourseAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate.ChapterAggregate;
using Guts.Domain.UserAggregate;
using Moq;
using NUnit.Framework;

namespace Guts.Application.Tests.Services;

[TestFixture]
public class CourseServiceTests
{
    private CourseService _service;

    private Mock<ICourseRepository> _courseRepositoryMock;
    private Mock<ICourseFactory> _courseFactoryMock;
    private Mock<IPeriodRepository> _periodRepositoryMock;
    private Mock<IChapterRepository> _chapterRepositoryMock;
    private Mock<ITestResultRepository> _testResultRepositoryMock;
    private Mock<IDeletionJobService> _deletionJobServiceMock;

    [SetUp]
    public void Setup()
    {
        _courseRepositoryMock = new Mock<ICourseRepository>();
        _courseFactoryMock = new Mock<ICourseFactory>();
        _periodRepositoryMock = new Mock<IPeriodRepository>();
        _chapterRepositoryMock = new Mock<IChapterRepository>();
        _testResultRepositoryMock = new Mock<ITestResultRepository>();
        _deletionJobServiceMock = new Mock<IDeletionJobService>();

        _service = new CourseService(
            _courseRepositoryMock.Object,
            _courseFactoryMock.Object,
            _periodRepositoryMock.Object,
            _chapterRepositoryMock.Object,
            _testResultRepositoryMock.Object,
            new CourseProgressCalculator(),
            _deletionJobServiceMock.Object);
    }

    [Test]
    public void GetAllCoursesAsyncShouldReturnAllCoursesFromRepository()
    {
        //Arrange
        var allCourses = new List<Course>();
        _courseRepositoryMock.Setup(repo => repo.GetAllAsync()).ReturnsAsync(allCourses);

        //Act
        var result = _service.GetAllCoursesAsync().Result;

        //Assert
        _courseRepositoryMock.Verify(repo => repo.GetAllAsync(), Times.Once);
        Assert.That(result, Is.EqualTo(allCourses));
    }

    [Test]
    public void GetCourseByIdAsync_ShouldUseRepository()
    {
        //Arrange
        var existingCourse = new CourseBuilder().WithId().Build();

        _courseRepositoryMock.Setup(repo => repo.GetByIdAsync(existingCourse.Id)).ReturnsAsync(existingCourse);

        //Act
        var result = _service.GetCourseByIdAsync(existingCourse.Id).Result;

        //Assert
        _courseRepositoryMock.Verify();
        Assert.That(result, Is.SameAs(existingCourse));
    }

    [Test]
    public async Task GetCourseStatisticsAsync_ShouldReturnEmptyStudents_WhenNoAssignmentsExist()
    {
        // Arrange
        var course = new CourseBuilder().WithId().Build();
        var period = new PeriodBuilder().WithId().Build();

        _courseRepositoryMock.Setup(repo => repo.GetByIdAsync(course.Id)).ReturnsAsync(course);
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(null)).ReturnsAsync(period);
        _chapterRepositoryMock.Setup(repo => repo.GetByCourseIdWithAssignmentsAndTestsAsync(course.Id, period.Id))
            .ReturnsAsync([]);

        // Act
        var result = await _service.GetCourseStatisticsAsync(course.Id);

        // Assert
        Assert.That(result.CourseId, Is.EqualTo(course.Id));
        Assert.That(result.CourseCode, Is.EqualTo(course.Code));
        Assert.That(result.TotalAssignments, Is.EqualTo(0));
        Assert.That(result.TotalTests, Is.EqualTo(0));
        Assert.That(result.Students, Is.Empty);
    }

    [Test]
    public async Task GetCourseStatisticsAsync_ShouldCalculateStatisticsAndSortStudentsByLastNameThenFirstName()
    {
        // Arrange
        var course = new CourseBuilder().WithId().Build();
        var period = new PeriodBuilder().WithId().Build();

        var chapter1 = new ChapterBuilder().WithId().WithCode("ch01").WithAssignments(2, 2).Build();
        var chapter2 = new ChapterBuilder().WithId().WithCode("ch02").WithAssignments(1, 2).Build();
        List<Chapter> chapters = [chapter1, chapter2];

        _courseRepositoryMock.Setup(repo => repo.GetByIdAsync(course.Id)).ReturnsAsync(course);
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(period.Id)).ReturnsAsync(period);
        _chapterRepositoryMock.Setup(repo => repo.GetByCourseIdWithAssignmentsAndTestsAsync(course.Id, period.Id))
            .ReturnsAsync(chapters);

        var studentB = new User { Id = 1, FirstName = "Bob", LastName = "Zeta" };
        var studentA = new User { Id = 2, FirstName = "Alice", LastName = "Alpha" };

        var assignment1 = chapter1.Assignments.ElementAt(0);
        var assignment3 = chapter2.Assignments.ElementAt(0);

        var test1_1 = assignment1.Tests.ElementAt(0);
        var test1_2 = assignment1.Tests.ElementAt(1);
        var test3_1 = assignment3.Tests.ElementAt(0);
        var test3_2 = assignment3.Tests.ElementAt(1);

        List<TestResult> testResults =
[
    // Student A worked on assignment 1 (2 passed) and assignment 3 (1 passed, 1 failed) -> 2 assignments worked on, 3 passed out of 6 total
    new() { UserId = studentA.Id, User = studentA, TestId = test1_1.Id, Test = test1_1, Passed = true },
    new() { UserId = studentA.Id, User = studentA, TestId = test1_2.Id, Test = test1_2, Passed = true },
    new() { UserId = studentA.Id, User = studentA, TestId = test3_1.Id, Test = test3_1, Passed = true },
    new() { UserId = studentA.Id, User = studentA, TestId = test3_2.Id, Test = test3_2, Passed = false },

    // Student B worked on assignment 1 (1 passed) -> 1 assignment worked on, 1 passed out of 6 total
    new() { UserId = studentB.Id, User = studentB, TestId = test1_1.Id, Test = test1_1, Passed = true }
];

        _testResultRepositoryMock.Setup(repo => repo.GetLastTestResultsOfAssignmentsAsync(It.IsAny<int[]>(), null))
            .ReturnsAsync(testResults);

        // Act
        var result = await _service.GetCourseStatisticsAsync(course.Id, period.Id);

        // Assert
        Assert.That(result.CourseId, Is.EqualTo(course.Id));
        Assert.That(result.TotalAssignments, Is.EqualTo(3));
        Assert.That(result.TotalTests, Is.EqualTo(6));
        Assert.That(result.Students, Has.Count.EqualTo(2));

        // Sorted by LastName, FirstName -> Alpha Alice first, then Zeta Bob
        var firstStudent = result.Students[0];
        Assert.That(firstStudent.StudentId, Is.EqualTo(studentA.Id));
        Assert.That(firstStudent.LastName, Is.EqualTo("Alpha"));
        Assert.That(firstStudent.FirstName, Is.EqualTo("Alice"));
        Assert.That(firstStudent.AssignmentsWorkedOn, Is.EqualTo(2));
        Assert.That(firstStudent.TotalPassedTests, Is.EqualTo(3));
        Assert.That(firstStudent.TotalTests, Is.EqualTo(6));
        Assert.That(firstStudent.CompletionPercentage, Is.EqualTo(50.0));
        Assert.That(firstStudent.Chapters, Has.Count.EqualTo(2));

        var secondStudent = result.Students[1];
        Assert.That(secondStudent.StudentId, Is.EqualTo(studentB.Id));
        Assert.That(secondStudent.LastName, Is.EqualTo("Zeta"));
        Assert.That(secondStudent.FirstName, Is.EqualTo("Bob"));
        Assert.That(secondStudent.AssignmentsWorkedOn, Is.EqualTo(1));
        Assert.That(secondStudent.TotalPassedTests, Is.EqualTo(1));
        Assert.That(secondStudent.TotalTests, Is.EqualTo(6));
        Assert.That(secondStudent.CompletionPercentage, Is.EqualTo(16.67));
    }

    [Test]
    public async Task GetCourseStatisticsAsync_WithDateUtc_ShouldForwardDateUtcToTestResultRepository()
    {
        // Arrange
        var course = new CourseBuilder().WithId().Build();
        var period = new PeriodBuilder().WithId().Build();
        var chapter = new ChapterBuilder().WithId().WithCode("ch01").WithAssignments(1, 2).Build();
        var assignment = chapter.Assignments.First();
        var cutoffUtc = new DateTime(2026, 10, 15, 18, 30, 0, DateTimeKind.Utc);

        _courseRepositoryMock.Setup(repo => repo.GetByIdAsync(course.Id)).ReturnsAsync(course);
        _periodRepositoryMock.Setup(repo => repo.GetPeriodAsync(period.Id)).ReturnsAsync(period);
        _chapterRepositoryMock.Setup(repo => repo.GetByCourseIdWithAssignmentsAndTestsAsync(course.Id, period.Id))
            .ReturnsAsync([chapter]);
        _testResultRepositoryMock
            .Setup(repo => repo.GetLastTestResultsOfAssignmentsAsync(
                It.Is<int[]>(ids => ids.SequenceEqual(new[] { assignment.Id })),
                cutoffUtc))
            .ReturnsAsync([]);

        // Act
        var result = await _service.GetCourseStatisticsAsync(course.Id, period.Id, cutoffUtc);

        // Assert
        Assert.That(result.Students, Is.Empty);
        _testResultRepositoryMock.Verify(
            repo => repo.GetLastTestResultsOfAssignmentsAsync(
                It.Is<int[]>(ids => ids.SequenceEqual(new[] { assignment.Id })),
                cutoffUtc),
            Times.Once);
    }

    [Test]
    public async Task CreateCourseAsync_ShouldCreateAndAddCourse()
    {
        IReadOnlyList<Course> existing = [new Course("CS101", "Intro") { Id = 1 }];
        var created = new Course("CS102", "Advanced");
        var added = new Course("CS102", "Advanced") { Id = 2 };

        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(existing);
        _courseFactoryMock.Setup(f => f.CreateNew("CS102", "Advanced", existing)).Returns(created);
        _courseRepositoryMock.Setup(r => r.AddAsync(created)).ReturnsAsync(added);

        var result = await _service.CreateCourseAsync("CS102", "Advanced");

        Assert.That(result, Is.SameAs(added));
        _courseRepositoryMock.Verify(r => r.AddAsync(created), Times.Once);
    }

    [Test]
    public async Task UpdateCourseAsync_ShouldUpdateCourseInRepository()
    {
        var course = new Course("CS101", "Intro") { Id = 1 };
        IReadOnlyList<Course> allCourses = [course];
        _courseRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(allCourses);
        _courseRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(course);

        var result = await _service.UpdateCourseAsync(1, "CS101-B", "Intro Updated");

        Assert.That(result.Code, Is.EqualTo("CS101-B"));
        Assert.That(result.Name, Is.EqualTo("Intro Updated"));
        _courseRepositoryMock.Verify(r => r.UpdateAsync(course), Times.Once);
    }

    [Test]
    public async Task DeleteCourseAsync_ShouldMarkAsDeletingAndQueueDeletionJob()
    {
        var course = new Course("CS101", "Intro") { Id = 1 };
        var job = new DeletionJobBuilder().WithTarget(DeletionTargetType.Course, 1, "CS101 - Intro").Build();
        var expectedDto = new DeletionJobDto { JobId = job.Id, TargetId = 1 };
        _courseRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(course);
        _deletionJobServiceMock
            .Setup(s => s.QueueDeletionJobAsync(
                DeletionTargetType.Course,
                1,
                "CS101 - Intro",
                It.IsAny<System.Func<DeletionJob, Task>>()))
            .Returns<DeletionTargetType, int, string, System.Func<DeletionJob, Task>>(async (_, _, _, persist) =>
            {
                await persist(job);
                return expectedDto;
            });

        var result = await _service.DeleteCourseAsync(1);

        Assert.That(course.IsDeleting, Is.True);
        Assert.That(result, Is.SameAs(expectedDto));
        _courseRepositoryMock.Verify(r => r.QueueDeletionAsync(course, job), Times.Once);
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Converters;
using Guts.Application.Dtos;
using Guts.Application.Repositories;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.TestAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate;

namespace Guts.Application.Services;

internal class AssignmentService(
    IAssignmentRepository assignmentRepository,
    ITopicService topicService,
    ITestRepository testRepository,
    ITestResultRepository testResultRepository,
    ITestRunRepository testRunRepository,
    ISolutionFileRepository solutionFileRepository,
    IAssignmentWithResultsConverter assignmentWithResultsConverter)
    : IAssignmentService
{
    public async Task<Assignment> GetAssignmentOfCurrentPeriodAsync(AssignmentDto assignmentDto)
    {
        ITopic topic = await topicService.GetTopicAsync(assignmentDto.CourseCode, assignmentDto.TopicCode);
        return await assignmentRepository.GetSingleAsync(topic.Id, assignmentDto.AssignmentCode);
    }

    public async Task<Assignment> GetOrCreateAssignmentAsync(int topicId, string assignmentCode)
    {
        Assignment assignment;
        try
        {
            assignment = await assignmentRepository.GetSingleAsync(topicId, assignmentCode);
        }
        catch (DataNotFoundException)
        {
            assignment = new Assignment
            {
                TopicId = topicId,
                Code = assignmentCode
            };
            assignment = await assignmentRepository.AddAsync(assignment);
        }

        return assignment;
    }

    public async Task LoadTestsForAssignmentAsync(Assignment assignment)
    {
        var assignmentTests = await testRepository.FindByAssignmentId(assignment.Id);
        assignment.LoadTests(assignmentTests);
    }

    public async Task LoadOrCreateTestsForAssignmentAsync(Assignment assignment, IReadOnlyList<string> testNames)
    {
        var assignmentTests = await testRepository.FindByAssignmentId(assignment.Id);
        assignment.LoadTests(assignmentTests);

        var missingTests = assignment.AddMissingTests(testNames);
        if (missingTests.Count > 0)
        {
            await testRepository.AddBulkAsync(missingTests);
        }
    }

    public async Task<AssignmentResultDto> GetResultsForUserAsync(int assignmentId, int userId, DateTime? dateUtc)
    {
        return new AssignmentResultDto
        {
            AssignmentId = assignmentId,
            TestResults = await testResultRepository.GetLastTestResultsOfUser(assignmentId, userId, dateUtc)
        };
    }

    public async Task<AssignmentTestRunInfoDto> GetUserTestRunInfoForAssignment(int assignmentId, int userId, DateTime? dateUtc)
    {
        var testRuns = await testRunRepository.GetUserTestRunsForAssignmentAsync(assignmentId, userId, dateUtc);
        return ConstructTestRunInfoFromTestRuns(testRuns);
    }

    public async Task<AssignmentResultDto> GetResultsForTeamAsync(int projectId, int assignmentId, int teamId, DateTime? dateUtc)
    {
        return new AssignmentResultDto
        {
            AssignmentId = assignmentId,
            TestResults = await testResultRepository.GetLastTestResultsOfTeam(projectId, assignmentId, teamId, dateUtc)
        };
    }

    public async Task<AssignmentTestRunInfoDto> GetTeamTestRunInfoForAssignment(int assignmentId, int teamId, DateTime? dateUtc)
    {
        var testRuns = await testRunRepository.GetTeamTestRunsForAssignmentAsync(assignmentId, teamId, dateUtc);
        return ConstructTestRunInfoFromTestRuns(testRuns);
    }

    public async Task<IReadOnlyList<SolutionDto>> GetAllSolutions(int assignmentId)
    {
        var assignmentSolutions = new List<SolutionDto>();

        var allSolutionFiles = await solutionFileRepository.GetAllLatestOfAssignmentAsync(assignmentId);

        var userFileGroups = allSolutionFiles.GroupBy(sf => sf.User);
        foreach (var userFileGroup in userFileGroups)
        {
            assignmentSolutions.Add(new SolutionDto
            {
                WriterId = userFileGroup.Key.Id,
                WriterName = userFileGroup.Key.FullName,
                SolutionFiles = userFileGroup
            });
        }

        return assignmentSolutions;
    }

    public async Task<bool> ValidateTestCodeHashAsync(string testCodeHash, Assignment assignment, bool isLector)
    {
        var (isValid, hashWasAdded) = assignment.ValidateOrRegisterTestCodeHash(testCodeHash, isLector);
        if (hashWasAdded)
        {
            await assignmentRepository.UpdateAsync(assignment);
        }
        return isValid;
    }

    public async Task<AssignmentStatisticsDto> GetAssignmentUserStatisticsAsync(int assignmentId, DateTime? dateUtc)
    {
        var testResults = await testResultRepository.GetLastTestResultsOfAllUsers(assignmentId, dateUtc);
        return assignmentWithResultsConverter.ToAssignmentStatisticsDto(assignmentId, testResults);
    }

    public async Task<AssignmentStatisticsDto> GetAssignmentTeamStatisticsAsync(int projectId, int assignmentId, DateTime? dateUtc)
    {
        var testResults = await testResultRepository.GetLastTestResultsOfAllTeams(projectId, assignmentId, dateUtc);
        return assignmentWithResultsConverter.ToAssignmentStatisticsDto(assignmentId, testResults);
    }

    public async Task<AssignmentTimelineDto> GetTimelineForUserAsync(int assignmentId, int userId, int totalTestsCount, DateTime? dateUtc)
    {
        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetUserTestRunSnapshotsForAssignmentAsync(assignmentId, userId, dateUtc);

        if (runs.Count == 0)
        {
            return new AssignmentTimelineDto(assignmentId, totalTestsCount, []);
        }

        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForUserAsync(assignmentId, userId, dateUtc);

        IReadOnlyList<TestRunTimelinePoint> points = TestRunTimelineBuilder.Build(runs, fileModifyTimes, totalTestsCount);
        return new AssignmentTimelineDto(assignmentId, totalTestsCount, points);
    }

    public async Task<AssignmentTimelineDto> GetTimelineForTeamAsync(int assignmentId, int teamId, int totalTestsCount, DateTime? dateUtc)
    {
        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetTeamTestRunSnapshotsForAssignmentAsync(assignmentId, teamId, dateUtc);

        if (runs.Count == 0)
        {
            return new AssignmentTimelineDto(assignmentId, totalTestsCount, []);
        }

        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForTeamAsync(assignmentId, teamId, dateUtc);

        IReadOnlyList<TestRunTimelinePoint> points = TestRunTimelineBuilder.Build(runs, fileModifyTimes, totalTestsCount);
        return new AssignmentTimelineDto(assignmentId, totalTestsCount, points);
    }

    public async Task<AssignmentAuthenticityAssessment> EvaluateAuthenticityForUserAsync(
        int assignmentId,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? dateUtc)
    {
        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetUserTestRunSnapshotsForAssignmentAsync(assignmentId, userId, dateUtc);
        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForUserAsync(assignmentId, userId, dateUtc);

        return AssignmentAuthenticityPolicy.Evaluate(runs, fileModifyTimes, assignmentTestIds);
    }

    public async Task<AssignmentAuthenticityAssessment> EvaluateAuthenticityForTeamAsync(
        int assignmentId,
        int teamId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? dateUtc)
    {
        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetTeamTestRunSnapshotsForAssignmentAsync(assignmentId, teamId, dateUtc);
        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForTeamAsync(assignmentId, teamId, dateUtc);

        return AssignmentAuthenticityPolicy.Evaluate(runs, fileModifyTimes, assignmentTestIds);
    }

    private static AssignmentTestRunInfoDto ConstructTestRunInfoFromTestRuns(IList<TestRun> testRuns)
    {
        var summary = TestRunSummary.FromTestRuns(testRuns as IReadOnlyList<TestRun> ?? testRuns.ToList());
        return new AssignmentTestRunInfoDto
        {
            FirstRunDateTime = summary.FirstRunDateTime,
            LastRunDateTime = summary.LastRunDateTime,
            NumberOfRuns = summary.NumberOfRuns
        };
    }
}
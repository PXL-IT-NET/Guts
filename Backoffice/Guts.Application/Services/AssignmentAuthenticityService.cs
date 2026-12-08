using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Repositories;
using Guts.Common;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.TopicAggregate;
using Guts.Domain.TopicAggregate.ProjectAggregate;

namespace Guts.Application.Services;

internal class AssignmentAuthenticityService(
    ITestRunRepository testRunRepository,
    ISolutionFileRepository solutionFileRepository,
    IProjectTeamRepository projectTeamRepository,
    ITopicRepository topicRepository) : IAssignmentAuthenticityService
{
    public async Task<AssignmentAuthenticityAssessment> EvaluateForUserAsync(
        int assignmentId,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null)
    {
        Contracts.Require(assignmentId > 0, "AssignmentId must be positive.");
        Contracts.Require(userId > 0, "UserId must be positive.");

        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetUserTestRunSnapshotsForAssignmentAsync(assignmentId, userId, upToDateUtc);
        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForUserAsync(assignmentId, userId, upToDateUtc);

        return AssignmentAuthenticityPolicy.Evaluate(runs, fileModifyTimes, assignmentTestIds);
    }

    public async Task<AssignmentAuthenticityAssessment> EvaluateForTeamAsync(
        int assignmentId,
        int teamId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null)
    {
        Contracts.Require(assignmentId > 0, "AssignmentId must be positive.");
        Contracts.Require(teamId > 0, "TeamId must be positive.");

        IReadOnlyList<TestRunSnapshot> runs =
            await testRunRepository.GetTeamTestRunSnapshotsForAssignmentAsync(assignmentId, teamId, upToDateUtc);
        IReadOnlyList<DateTime> fileModifyTimes =
            await solutionFileRepository.GetModifyDateTimesForTeamAsync(assignmentId, teamId, upToDateUtc);

        return AssignmentAuthenticityPolicy.Evaluate(runs, fileModifyTimes, assignmentTestIds);
    }

    public async Task<AssignmentAuthenticityAssessment> EvaluateForAssignmentCompletionAsync(
        Assignment assignment,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null)
    {
        Contracts.Require(assignment != null, "Assignment cannot be null.");

        if (assignment.Topic is Project)
        {
            var userTeams = await projectTeamRepository.GetByUserAsync(userId);
            var team = userTeams?.FirstOrDefault(t => t.ProjectId == assignment.TopicId);
            if (team != null)
            {
                return await EvaluateForTeamAsync(assignment.Id, team.Id, assignmentTestIds, upToDateUtc);
            }
        }

        return await EvaluateForUserAsync(assignment.Id, userId, assignmentTestIds, upToDateUtc);
    }

    public async Task<IReadOnlyList<ITopic>> GetCourseTopicsWithAssignmentsAndTestsAsync(int courseId, int periodId)
    {
        return await topicRepository.GetByCourseWithAssignmentsAndTestsAsync(courseId, periodId);
    }
}

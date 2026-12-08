using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.TopicAggregate;

namespace Guts.Application.Services;

public interface IAssignmentAuthenticityService
{
    Task<AssignmentAuthenticityAssessment> EvaluateForUserAsync(
        int assignmentId,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null);

    Task<AssignmentAuthenticityAssessment> EvaluateForTeamAsync(
        int assignmentId,
        int teamId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null);

    Task<AssignmentAuthenticityAssessment> EvaluateForAssignmentCompletionAsync(
        Assignment assignment,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc = null);

    Task<IReadOnlyList<ITopic>> GetCourseTopicsWithAssignmentsAndTestsAsync(int courseId, int periodId);
}

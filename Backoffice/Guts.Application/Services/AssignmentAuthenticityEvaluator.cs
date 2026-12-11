using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Repositories;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.TestRunAggregate;
using Guts.Domain.ValueObjects;

namespace Guts.Application.Services;

internal static class AssignmentAuthenticityEvaluator
{
    public static Task<AssignmentAuthenticityAssessment> EvaluateForUserAsync(
        ITestRunRepository testRunRepository,
        ISolutionFileRepository solutionFileRepository,
        int assignmentId,
        int userId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc)
    {
        return EvaluateAsync(
            () => testRunRepository.GetUserTestRunSnapshotsForAssignmentAsync(assignmentId, userId, upToDateUtc),
            () => solutionFileRepository.GetModifyDateTimesForUserAsync(assignmentId, userId, upToDateUtc),
            cutoffUtc => solutionFileRepository.GetAllLatestOfAssignmentForUserAsync(assignmentId, userId, cutoffUtc),
            assignmentTestIds,
            upToDateUtc);
    }

    public static Task<AssignmentAuthenticityAssessment> EvaluateForTeamAsync(
        ITestRunRepository testRunRepository,
        ISolutionFileRepository solutionFileRepository,
        int assignmentId,
        int teamId,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc)
    {
        return EvaluateAsync(
            () => testRunRepository.GetTeamTestRunSnapshotsForAssignmentAsync(assignmentId, teamId, upToDateUtc),
            () => solutionFileRepository.GetModifyDateTimesForTeamAsync(assignmentId, teamId, upToDateUtc),
            cutoffUtc => solutionFileRepository.GetAllLatestOfAssignmentForTeamAsync(assignmentId, teamId, cutoffUtc),
            assignmentTestIds,
            upToDateUtc);
    }

    private static async Task<AssignmentAuthenticityAssessment> EvaluateAsync(
        Func<Task<IReadOnlyList<TestRunSnapshot>>> loadRunsAsync,
        Func<Task<IReadOnlyList<DateTime>>> loadFileModifyTimesAsync,
        Func<DateTime, Task<IList<SolutionFile>>> loadFilesAtDateAsync,
        IReadOnlySet<int> assignmentTestIds,
        DateTime? upToDateUtc)
    {
        IReadOnlyList<TestRunSnapshot> runs = await loadRunsAsync();
        IReadOnlyList<DateTime> fileModifyTimes = await loadFileModifyTimesAsync();

        AssignmentCompletionWindow window = AssignmentAuthenticityPolicy.FindCompletionWindow(runs, assignmentTestIds);
        IReadOnlyList<SolutionFileContent> baselineContents = null;
        IReadOnlyList<SolutionFileContent> completionContents = null;

        if (window != null &&
            window.FirstCompletionTimeUtc > window.FirstRunTimeUtc &&
            fileModifyTimes is { Count: > 0 })
        {
            DateTime baselineCutoff = CapCutoff(window.BaselineCutoffUtc, upToDateUtc);
            DateTime completionCutoff = CapCutoff(window.CompletionCutoffUtc, upToDateUtc);

            IList<SolutionFile> baselineFiles = await loadFilesAtDateAsync(baselineCutoff);
            IList<SolutionFile> completionFiles = await loadFilesAtDateAsync(completionCutoff);

            baselineContents = MapSolutionFileContents(baselineFiles);
            completionContents = MapSolutionFileContents(completionFiles);
        }

        return AssignmentAuthenticityPolicy.Evaluate(
            runs,
            fileModifyTimes,
            assignmentTestIds,
            baselineContents,
            completionContents);
    }

    private static DateTime CapCutoff(DateTime cutoffUtc, DateTime? upToDateUtc)
    {
        if (!upToDateUtc.HasValue)
        {
            return cutoffUtc;
        }

        DateTime maxAllowed = upToDateUtc.Value.Add(AssignmentAuthenticityPolicy.SolutionFileCorrelationTolerance);
        return cutoffUtc <= maxAllowed ? cutoffUtc : maxAllowed;
    }

    private static List<SolutionFileContent> MapSolutionFileContents(IList<SolutionFile> files)
    {
        if (files == null || files.Count == 0)
        {
            return [];
        }

        return files
            .Where(sf => sf?.FilePath != null)
            .Select(sf => new SolutionFileContent(sf.FilePath.FullPath, sf.Content ?? string.Empty))
            .ToList();
    }
}

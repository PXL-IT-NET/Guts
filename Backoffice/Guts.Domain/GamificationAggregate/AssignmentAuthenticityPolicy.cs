using System;
using System.Collections.Generic;
using System.Linq;
using Guts.Domain.TestRunAggregate;

namespace Guts.Domain.GamificationAggregate;

public sealed record AssignmentAuthenticityAssessment(
    bool IsCompleted,
    bool IsAuthentic,
    int CodeChangeRunsCount,
    int ProgressRunsCount,
    TimeSpan ElapsedTime,
    DateTime? FirstActivityUtc,
    DateTime? FirstCompletionUtc,
    bool UsedFallbackProgressCount);

public static class AssignmentAuthenticityPolicy
{
    public const int MinimumProgressRunsAfterBaseline = 2;
    public static readonly TimeSpan MinimumElapsedTime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SolutionFileCorrelationTolerance = TimeSpan.FromSeconds(2);

    private static readonly AssignmentAuthenticityAssessment NotCompleted = new(
        IsCompleted: false,
        IsAuthentic: false,
        CodeChangeRunsCount: 0,
        ProgressRunsCount: 0,
        ElapsedTime: TimeSpan.Zero,
        FirstActivityUtc: null,
        FirstCompletionUtc: null,
        UsedFallbackProgressCount: false);

    public static AssignmentAuthenticityAssessment Evaluate(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlyCollection<DateTime> solutionFileModifyDateTimesUtc,
        IReadOnlySet<int> assignmentTestIds)
    {
        if (runs == null || runs.Count == 0 || assignmentTestIds == null || assignmentTestIds.Count == 0)
        {
            return NotCompleted;
        }

        List<TestRunSnapshot> orderedRuns = runs
            .OrderBy(r => NormalizeUtc(r.CreateDateTime))
            .ThenBy(r => r.TestRunId)
            .ToList();

        List<DateTime> orderedFileTimes = (solutionFileModifyDateTimesUtc ?? [])
            .Select(NormalizeUtc)
            .OrderBy(dt => dt)
            .ToList();

        var cumulativeState = new Dictionary<int, bool>();
        int fileIndex = 0;

        // First test run serves as baseline; files associated with it do not count as post-baseline progress.
        DateTime firstRunTimeUtc = NormalizeUtc(orderedRuns[0].CreateDateTime);
        ConsumeCorrelatedFiles(orderedFileTimes, ref fileIndex, firstRunTimeUtc.Add(SolutionFileCorrelationTolerance));
        ApplyRunResults(orderedRuns[0].Results, cumulativeState, assignmentTestIds);
        int maxPassedSoFar = CountPassedTests(cumulativeState, assignmentTestIds);

        int progressRunsAfterBaseline = 0;
        int codeChangeRunsAfterBaseline = 0;
        DateTime? firstCompletionTimeUtc = maxPassedSoFar == assignmentTestIds.Count ? firstRunTimeUtc : null;

        if (!firstCompletionTimeUtc.HasValue)
        {
            (progressRunsAfterBaseline, codeChangeRunsAfterBaseline, firstCompletionTimeUtc) = EvaluatePostBaselineRuns(
                orderedRuns,
                orderedFileTimes,
                ref fileIndex,
                cumulativeState,
                assignmentTestIds,
                maxPassedSoFar);
        }

        if (!firstCompletionTimeUtc.HasValue)
        {
            return NotCompleted;
        }

        TimeSpan elapsedTime = firstCompletionTimeUtc.Value > firstRunTimeUtc
            ? firstCompletionTimeUtc.Value - firstRunTimeUtc
            : TimeSpan.Zero;

        int requiredProgressRuns = Math.Min(MinimumProgressRunsAfterBaseline, assignmentTestIds.Count);
        bool isAuthentic = progressRunsAfterBaseline >= requiredProgressRuns && elapsedTime >= MinimumElapsedTime;

        return new AssignmentAuthenticityAssessment(
            IsCompleted: true,
            IsAuthentic: isAuthentic,
            CodeChangeRunsCount: codeChangeRunsAfterBaseline,
            ProgressRunsCount: progressRunsAfterBaseline,
            ElapsedTime: elapsedTime,
            FirstActivityUtc: firstRunTimeUtc,
            FirstCompletionUtc: firstCompletionTimeUtc.Value,
            UsedFallbackProgressCount: codeChangeRunsAfterBaseline == 0);
    }

    private static (int ProgressRunsAfterBaseline, int CodeChangeRunsAfterBaseline, DateTime? FirstCompletionTimeUtc)
        EvaluatePostBaselineRuns(
            List<TestRunSnapshot> orderedRuns,
            List<DateTime> orderedFileTimes,
            ref int fileIndex,
            Dictionary<int, bool> cumulativeState,
            IReadOnlySet<int> assignmentTestIds,
            int maxPassedSoFar)
    {
        int progressRunsAfterBaseline = 0;
        int codeChangeRunsAfterBaseline = 0;
        DateTime? firstCompletionTimeUtc = null;

        for (int i = 1; i < orderedRuns.Count && !firstCompletionTimeUtc.HasValue; i++)
        {
            TestRunSnapshot run = orderedRuns[i];
            DateTime runTimeUtc = NormalizeUtc(run.CreateDateTime);
            bool solutionFilesChanged = ConsumeCorrelatedFiles(
                orderedFileTimes,
                ref fileIndex,
                runTimeUtc.Add(SolutionFileCorrelationTolerance));

            ApplyRunResults(run.Results, cumulativeState, assignmentTestIds);
            int passedCount = CountPassedTests(cumulativeState, assignmentTestIds);

            bool testsProgressed = passedCount > maxPassedSoFar;
            if (testsProgressed)
            {
                maxPassedSoFar = passedCount;
            }
            if (solutionFilesChanged)
            {
                codeChangeRunsAfterBaseline++;
            }
            if (testsProgressed || solutionFilesChanged)
            {
                progressRunsAfterBaseline++;
            }
            if (passedCount == assignmentTestIds.Count)
            {
                firstCompletionTimeUtc = runTimeUtc;
            }
        }

        return (progressRunsAfterBaseline, codeChangeRunsAfterBaseline, firstCompletionTimeUtc);
    }

    private static bool ConsumeCorrelatedFiles(
        List<DateTime> orderedFileTimes,
        ref int fileIndex,
        DateTime cutoffUtc)
    {
        bool consumed = false;
        while (fileIndex < orderedFileTimes.Count && orderedFileTimes[fileIndex] <= cutoffUtc)
        {
            consumed = true;
            fileIndex++;
        }

        return consumed;
    }

    private static void ApplyRunResults(
        IReadOnlyList<TestResultSnapshot> results,
        Dictionary<int, bool> cumulativeState,
        IReadOnlySet<int> assignmentTestIds)
    {
        if (results == null || results.Count == 0)
        {
            return;
        }

        foreach (TestResultSnapshot result in results.Where(r => assignmentTestIds.Contains(r.TestId)))
        {
            cumulativeState[result.TestId] = result.Passed;
        }
    }

    private static int CountPassedTests(
        Dictionary<int, bool> cumulativeState,
        IReadOnlySet<int> assignmentTestIds)
    {
        return assignmentTestIds.Count(testId =>
            cumulativeState.TryGetValue(testId, out bool passed) && passed);
    }

    private static DateTime NormalizeUtc(DateTime dt)
    {
        return dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };
    }
}

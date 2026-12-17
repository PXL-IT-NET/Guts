using System;
using System.Collections.Generic;
using System.Linq;
using Guts.Domain.TestRunAggregate;

namespace Guts.Domain.GamificationAggregate;

public sealed record AssignmentCompletionWindow(
    DateTime FirstRunTimeUtc,
    DateTime FirstCompletionTimeUtc,
    DateTime BaselineCutoffUtc,
    DateTime CompletionCutoffUtc);

public sealed record AssignmentAuthenticityAssessment(
    bool IsCompleted,
    bool IsAuthentic,
    int CodeChangeRunsCount,
    int ProgressRunsCount,
    TimeSpan ElapsedTime,
    DateTime? FirstActivityUtc,
    DateTime? FirstCompletionUtc,
    bool UsedFallbackProgressCount,
    int RequiredProgressRuns = 0,
    TimeSpan RequiredElapsedTime = default,
    int SolutionFileLocDelta = 0,
    bool HasSolutionFiles = false,
    bool HasHighBaselinePassRate = false,
    bool HasBulkProgressPacingViolation = false);

public static class AssignmentAuthenticityPolicy
{
    public const int SecondsPerMeaningfulLoc = 10;
    public const int SecondsPerTest = 45;
    public const double ResetPassRateThreshold = 0.20;
    public const double MaxBaselinePassRate = 0.50;
    public const int MinRemainingTestsForBulkProgressCheck = 4;
    public const double BulkProgressThreshold = 0.60;
    public const double BulkProgressPaceFactor = 0.50;
    public static readonly TimeSpan BaseComprehensionOverhead = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan MinimumEstimatedDuration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MaximumEstimatedDuration = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan TwoProgressRunsMinDuration = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SolutionFileCorrelationTolerance = TimeSpan.FromSeconds(2);

    private sealed record IntermediateProgressMilestone(int PassedCount, TimeSpan ElapsedSinceBaseline);

    private sealed record AttemptRunData(
        AssignmentCompletionWindow Window,
        int ProgressRunsAfterBaseline,
        int CodeChangeRunsAfterBaseline,
        bool HasSolutionFiles,
        int BaselinePassedCount,
        IReadOnlyList<IntermediateProgressMilestone> IntermediateMilestones);

    private static readonly AssignmentAuthenticityAssessment NotCompleted = new(
        IsCompleted: false,
        IsAuthentic: false,
        CodeChangeRunsCount: 0,
        ProgressRunsCount: 0,
        ElapsedTime: TimeSpan.Zero,
        FirstActivityUtc: null,
        FirstCompletionUtc: null,
        UsedFallbackProgressCount: false,
        RequiredProgressRuns: 0,
        RequiredElapsedTime: TimeSpan.Zero,
        SolutionFileLocDelta: 0,
        HasSolutionFiles: false,
        HasHighBaselinePassRate: false,
        HasBulkProgressPacingViolation: false);

    public static AssignmentCompletionWindow FindCompletionWindow(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlySet<int> assignmentTestIds)
    {
        IReadOnlyList<AssignmentCompletionWindow> windows = FindCompletionWindows(runs, assignmentTestIds);
        return windows.Count > 0 ? windows[0] : null;
    }

    public static IReadOnlyList<AssignmentCompletionWindow> FindCompletionWindows(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlySet<int> assignmentTestIds)
    {
        if (runs == null || runs.Count == 0 || assignmentTestIds == null || assignmentTestIds.Count == 0)
        {
            return [];
        }

        List<TestRunSnapshot> orderedRuns = OrderRuns(runs);
        List<AttemptRunData> attempts = ExtractCompletedAttempts(orderedRuns, [], assignmentTestIds);
        return attempts.Select(a => a.Window).ToList();
    }

    public static (TimeSpan RequiredElapsedTime, int RequiredProgressRuns) CalculateThresholds(
        int solutionFileLocDelta,
        int assignmentTestCount,
        bool hasSolutionFiles)
    {
        int safeLocDelta = Math.Max(0, solutionFileLocDelta);
        int safeTestCount = Math.Max(0, assignmentTestCount);

        TimeSpan locDuration = BaseComprehensionOverhead + TimeSpan.FromSeconds(safeLocDelta * SecondsPerMeaningfulLoc);
        TimeSpan testDuration = BaseComprehensionOverhead + TimeSpan.FromSeconds(safeTestCount * SecondsPerTest);
        TimeSpan rawDuration = locDuration > testDuration ? locDuration : testDuration;

        TimeSpan requiredElapsedTime = rawDuration;
        if (requiredElapsedTime < MinimumEstimatedDuration)
        {
            requiredElapsedTime = MinimumEstimatedDuration;
        }
        else if (requiredElapsedTime > MaximumEstimatedDuration)
        {
            requiredElapsedTime = MaximumEstimatedDuration;
        }

        int baseRequiredRuns = requiredElapsedTime < TwoProgressRunsMinDuration
            ? 1
            : 2;

        int requiredProgressRuns = hasSolutionFiles
            ? baseRequiredRuns
            : Math.Min(baseRequiredRuns, safeTestCount);

        return (requiredElapsedTime, requiredProgressRuns);
    }

    public static AssignmentAuthenticityAssessment Evaluate(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlyCollection<DateTime> solutionFileModifyDateTimesUtc,
        IReadOnlySet<int> assignmentTestIds,
        IReadOnlyCollection<SolutionFileContent> baselineSolutionFiles = null,
        IReadOnlyCollection<SolutionFileContent> completionSolutionFiles = null)
    {
        return EvaluateInternal(
            runs,
            solutionFileModifyDateTimesUtc,
            assignmentTestIds,
            _ => (baselineSolutionFiles, completionSolutionFiles));
    }

    public static AssignmentAuthenticityAssessment Evaluate(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlyCollection<DateTime> solutionFileModifyDateTimesUtc,
        IReadOnlySet<int> assignmentTestIds,
        IReadOnlyDictionary<AssignmentCompletionWindow, (IReadOnlyCollection<SolutionFileContent> BaselineFiles, IReadOnlyCollection<SolutionFileContent> CompletionFiles)> solutionFilesByWindow)
    {
        return EvaluateInternal(
            runs,
            solutionFileModifyDateTimesUtc,
            assignmentTestIds,
            window => solutionFilesByWindow != null && solutionFilesByWindow.TryGetValue(window, out var pair)
                ? pair
                : (null, null));
    }

    private static AssignmentAuthenticityAssessment EvaluateInternal(
        IReadOnlyCollection<TestRunSnapshot> runs,
        IReadOnlyCollection<DateTime> solutionFileModifyDateTimesUtc,
        IReadOnlySet<int> assignmentTestIds,
        Func<AssignmentCompletionWindow, (IReadOnlyCollection<SolutionFileContent> BaselineFiles, IReadOnlyCollection<SolutionFileContent> CompletionFiles)> resolveSolutionFiles)
    {
        if (runs == null || runs.Count == 0 || assignmentTestIds == null || assignmentTestIds.Count == 0)
        {
            return NotCompleted;
        }

        List<TestRunSnapshot> orderedRuns = OrderRuns(runs);
        List<DateTime> orderedFileTimes = (solutionFileModifyDateTimesUtc ?? [])
            .Select(NormalizeUtc)
            .OrderBy(dt => dt)
            .ToList();

        List<AttemptRunData> attempts = ExtractCompletedAttempts(orderedRuns, orderedFileTimes, assignmentTestIds);
        if (attempts.Count == 0)
        {
            return NotCompleted;
        }

        AssignmentAuthenticityAssessment latestCompleted = null;
        foreach (AttemptRunData attempt in attempts)
        {
            (IReadOnlyCollection<SolutionFileContent> baselineFiles, IReadOnlyCollection<SolutionFileContent> completionFiles) =
                resolveSolutionFiles(attempt.Window);

            bool hasSolutionFiles = attempt.HasSolutionFiles ||
                                    (baselineFiles?.Count ?? 0) > 0 ||
                                    (completionFiles?.Count ?? 0) > 0;

            latestCompleted = EvaluateAttempt(
                attempt,
                baselineFiles,
                completionFiles,
                assignmentTestIds.Count,
                hasSolutionFiles);

            if (latestCompleted.IsAuthentic)
            {
                return latestCompleted;
            }
        }

        return latestCompleted ?? NotCompleted;
    }

    private static AssignmentAuthenticityAssessment EvaluateAttempt(
        AttemptRunData attempt,
        IReadOnlyCollection<SolutionFileContent> baselineSolutionFiles,
        IReadOnlyCollection<SolutionFileContent> completionSolutionFiles,
        int totalAssignmentTests,
        bool hasSolutionFiles)
    {
        DateTime firstRunTimeUtc = attempt.Window.FirstRunTimeUtc;
        DateTime firstCompletionTimeUtc = attempt.Window.FirstCompletionTimeUtc;

        TimeSpan elapsedTime = firstCompletionTimeUtc > firstRunTimeUtc
            ? firstCompletionTimeUtc - firstRunTimeUtc
            : TimeSpan.Zero;

        int locDelta = firstCompletionTimeUtc > firstRunTimeUtc
            ? SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baselineSolutionFiles, completionSolutionFiles)
            : 0;

        (TimeSpan requiredElapsedTime, int requiredProgressRuns) = CalculateThresholds(
            locDelta,
            totalAssignmentTests,
            hasSolutionFiles);

        bool hasHighBaselinePassRate = HasExcessiveBaselinePassRate(attempt.BaselinePassedCount, totalAssignmentTests);
        bool hasBulkProgressPacingViolation = HasBulkProgressViolation(attempt, totalAssignmentTests, requiredElapsedTime);

        bool isAuthentic = attempt.ProgressRunsAfterBaseline >= requiredProgressRuns &&
                           elapsedTime >= requiredElapsedTime &&
                           !hasHighBaselinePassRate &&
                           !hasBulkProgressPacingViolation;

        return new AssignmentAuthenticityAssessment(
            IsCompleted: true,
            IsAuthentic: isAuthentic,
            CodeChangeRunsCount: attempt.CodeChangeRunsAfterBaseline,
            ProgressRunsCount: attempt.ProgressRunsAfterBaseline,
            ElapsedTime: elapsedTime,
            FirstActivityUtc: firstRunTimeUtc,
            FirstCompletionUtc: firstCompletionTimeUtc,
            UsedFallbackProgressCount: attempt.CodeChangeRunsAfterBaseline == 0,
            RequiredProgressRuns: requiredProgressRuns,
            RequiredElapsedTime: requiredElapsedTime,
            SolutionFileLocDelta: locDelta,
            HasSolutionFiles: hasSolutionFiles,
            HasHighBaselinePassRate: hasHighBaselinePassRate,
            HasBulkProgressPacingViolation: hasBulkProgressPacingViolation);
    }

    private static List<TestRunSnapshot> OrderRuns(IReadOnlyCollection<TestRunSnapshot> runs)
    {
        return runs
            .OrderBy(r => NormalizeUtc(r.CreateDateTime))
            .ThenBy(r => r.TestRunId)
            .ToList();
    }

    private static List<AttemptRunData> ExtractCompletedAttempts(
        List<TestRunSnapshot> orderedRuns,
        List<DateTime> orderedFileTimes,
        IReadOnlySet<int> assignmentTestIds)
    {
        var attempts = new List<AttemptRunData>();
        var cumulativeState = new Dictionary<int, bool>();
        int fileIndex = 0;
        bool hasAnySolutionFiles = orderedFileTimes.Count > 0;

        int index = 0;
        while (index < orderedRuns.Count)
        {
            (AttemptRunData completedAttempt, int nextIndex) = ScanSingleAttempt(
                orderedRuns,
                index,
                orderedFileTimes,
                ref fileIndex,
                cumulativeState,
                assignmentTestIds,
                hasAnySolutionFiles);

            if (completedAttempt == null)
            {
                break;
            }

            attempts.Add(completedAttempt);
            index = FindNextResetIndex(orderedRuns, nextIndex, orderedFileTimes, ref fileIndex, cumulativeState, assignmentTestIds);
        }

        return attempts;
    }

    private static (AttemptRunData CompletedAttempt, int NextIndex) ScanSingleAttempt(
        List<TestRunSnapshot> orderedRuns,
        int startIndex,
        List<DateTime> orderedFileTimes,
        ref int fileIndex,
        Dictionary<int, bool> cumulativeState,
        IReadOnlySet<int> assignmentTestIds,
        bool hasAnySolutionFiles)
    {
        DateTime baselineTimeUtc = NormalizeUtc(orderedRuns[startIndex].CreateDateTime);
        ConsumeCorrelatedFiles(orderedFileTimes, ref fileIndex, baselineTimeUtc.Add(SolutionFileCorrelationTolerance));
        ApplyRunResults(orderedRuns[startIndex].Results, cumulativeState, assignmentTestIds);

        int maxPassedSoFar = CountPassedTests(cumulativeState, assignmentTestIds);
        int baselinePassedCount = maxPassedSoFar;
        var intermediateMilestones = new List<IntermediateProgressMilestone>();
        int progressRunsAfterBaseline = 0;
        int codeChangeRunsAfterBaseline = 0;
        bool hasTestsIncreasedInAttempt = false;

        if (maxPassedSoFar == assignmentTestIds.Count)
        {
            return (BuildAttemptData(baselineTimeUtc, baselineTimeUtc, 0, 0, hasAnySolutionFiles, baselinePassedCount, []), startIndex + 1);
        }

        for (int i = startIndex + 1; i < orderedRuns.Count; i++)
        {
            DateTime runTimeUtc = NormalizeUtc(orderedRuns[i].CreateDateTime);
            bool solutionFilesChanged = ConsumeCorrelatedFiles(
                orderedFileTimes,
                ref fileIndex,
                runTimeUtc.Add(SolutionFileCorrelationTolerance));

            ApplyRunResults(orderedRuns[i].Results, cumulativeState, assignmentTestIds);
            int passedCount = CountPassedTests(cumulativeState, assignmentTestIds);

            if (IsPreProgressClearingReset(hasTestsIncreasedInAttempt, passedCount, maxPassedSoFar, assignmentTestIds.Count))
            {
                baselineTimeUtc = runTimeUtc;
                baselinePassedCount = passedCount;
                maxPassedSoFar = passedCount;
                progressRunsAfterBaseline = 0;
                codeChangeRunsAfterBaseline = 0;
                intermediateMilestones.Clear();
                continue;
            }

            bool testsProgressed = passedCount > maxPassedSoFar;
            if (testsProgressed)
            {
                maxPassedSoFar = passedCount;
                hasTestsIncreasedInAttempt = true;
                RecordIntermediateMilestone(
                    intermediateMilestones,
                    passedCount,
                    assignmentTestIds.Count,
                    runTimeUtc - baselineTimeUtc);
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
                return (
                    BuildAttemptData(
                        baselineTimeUtc,
                        runTimeUtc,
                        progressRunsAfterBaseline,
                        codeChangeRunsAfterBaseline,
                        hasAnySolutionFiles,
                        baselinePassedCount,
                        intermediateMilestones),
                    i + 1);
            }
        }

        return (null, orderedRuns.Count);
    }

    private static int FindNextResetIndex(
        List<TestRunSnapshot> orderedRuns,
        int startIndex,
        List<DateTime> orderedFileTimes,
        ref int fileIndex,
        Dictionary<int, bool> cumulativeState,
        IReadOnlySet<int> assignmentTestIds)
    {
        for (int i = startIndex; i < orderedRuns.Count; i++)
        {
            DateTime runTimeUtc = NormalizeUtc(orderedRuns[i].CreateDateTime);
            ApplyRunResults(orderedRuns[i].Results, cumulativeState, assignmentTestIds);
            int passedCount = CountPassedTests(cumulativeState, assignmentTestIds);

            if (IsResetToStarterState(passedCount, assignmentTestIds.Count))
            {
                return i;
            }

            ConsumeCorrelatedFiles(orderedFileTimes, ref fileIndex, runTimeUtc.Add(SolutionFileCorrelationTolerance));
        }

        return orderedRuns.Count;
    }

    private static AttemptRunData BuildAttemptData(
        DateTime baselineTimeUtc,
        DateTime completionTimeUtc,
        int progressRunsAfterBaseline,
        int codeChangeRunsAfterBaseline,
        bool hasAnySolutionFiles,
        int baselinePassedCount,
        IReadOnlyList<IntermediateProgressMilestone> intermediateMilestones)
    {
        var window = new AssignmentCompletionWindow(
            baselineTimeUtc,
            completionTimeUtc,
            baselineTimeUtc.Add(SolutionFileCorrelationTolerance),
            completionTimeUtc.Add(SolutionFileCorrelationTolerance));

        return new AttemptRunData(
            window,
            progressRunsAfterBaseline,
            codeChangeRunsAfterBaseline,
            hasAnySolutionFiles,
            baselinePassedCount,
            intermediateMilestones);
    }

    private static bool IsPreProgressClearingReset(
        bool hasTestsIncreasedInAttempt,
        int passedCount,
        int maxPassedSoFar,
        int totalTestCount)
    {
        return !hasTestsIncreasedInAttempt &&
               passedCount < maxPassedSoFar &&
               IsResetToStarterState(passedCount, totalTestCount);
    }

    private static void RecordIntermediateMilestone(
        List<IntermediateProgressMilestone> intermediateMilestones,
        int passedCount,
        int totalTestCount,
        TimeSpan elapsedSinceBaseline)
    {
        if (passedCount < totalTestCount)
        {
            intermediateMilestones.Add(new IntermediateProgressMilestone(passedCount, elapsedSinceBaseline));
        }
    }

    private static bool HasExcessiveBaselinePassRate(int baselinePassedCount, int totalAssignmentTests)
    {
        return totalAssignmentTests > 0 &&
               (decimal)baselinePassedCount / totalAssignmentTests > (decimal)MaxBaselinePassRate;
    }

    private static bool HasBulkProgressViolation(
        AttemptRunData attempt,
        int totalAssignmentTests,
        TimeSpan requiredElapsedTime)
    {
        int remainingTests = totalAssignmentTests - attempt.BaselinePassedCount;
        if (remainingTests < MinRemainingTestsForBulkProgressCheck || attempt.IntermediateMilestones.Count == 0)
        {
            return false;
        }

        return attempt.IntermediateMilestones.Any(milestone =>
            IsMilestoneTooFast(milestone, attempt.BaselinePassedCount, remainingTests, requiredElapsedTime));
    }

    private static bool IsMilestoneTooFast(
        IntermediateProgressMilestone milestone,
        int baselinePassedCount,
        int remainingTests,
        TimeSpan requiredElapsedTime)
    {
        int newlyPassed = milestone.PassedCount - baselinePassedCount;
        if (newlyPassed <= 0)
        {
            return false;
        }

        decimal progressRatio = (decimal)newlyPassed / remainingTests;
        if (progressRatio < (decimal)BulkProgressThreshold)
        {
            return false;
        }

        long minRequiredTicks = (long)Math.Round(
            requiredElapsedTime.Ticks * progressRatio * (decimal)BulkProgressPaceFactor,
            MidpointRounding.AwayFromZero);

        return milestone.ElapsedSinceBaseline.Ticks < minRequiredTicks;
    }

    private static bool IsResetToStarterState(int passedCount, int totalTestCount)
    {
        return totalTestCount > 0 && passedCount / (double)totalTestCount <= ResetPassRateThreshold;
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

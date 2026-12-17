using System;
using System.Collections.Generic;
using System.Linq;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.TestRunAggregate;
using NUnit.Framework;

namespace Guts.Domain.Tests.GamificationAggregate;

[TestFixture]
public class AssignmentAuthenticityPolicyTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly HashSet<int> TwoTests = [1, 2];
    private static readonly HashSet<int> SingleTest = [1];

    [Test]
    public void Evaluate_NullOrEmptyInputs_ReturnsNotCompleted()
    {
        var run = new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true)]);

        var noRuns = AssignmentAuthenticityPolicy.Evaluate([], [T0], TwoTests);
        var nullRuns = AssignmentAuthenticityPolicy.Evaluate(null!, [T0], TwoTests);
        var noTests = AssignmentAuthenticityPolicy.Evaluate([run], [T0], new HashSet<int>());

        Assert.That(noRuns.IsCompleted, Is.False);
        Assert.That(noRuns.IsAuthentic, Is.False);
        Assert.That(nullRuns.IsCompleted, Is.False);
        Assert.That(noTests.IsCompleted, Is.False);
    }

    [Test]
    public void Evaluate_NeverReachesAllTestsPassing_ReturnsNotCompleted()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [T0, T0.AddMinutes(12)], TwoTests);

        Assert.That(result.IsCompleted, Is.False);
        Assert.That(result.IsAuthentic, Is.False);
    }

    [Test]
    public void Evaluate_SingleRunPassingAllTests_ReturnsNonAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [T0], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(0));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(0));
        Assert.That(result.ElapsedTime, Is.EqualTo(TimeSpan.Zero));
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(1));
        Assert.That(result.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
        Assert.That(result.SolutionFileLocDelta, Is.Zero);
        Assert.That(result.HasSolutionFiles, Is.True);
    }

    [Test]
    public void Evaluate_BaselinePlusTwoGreenTestProgressRunsAndFiveMinutesElapsed_ReturnsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(0));
        Assert.That(result.UsedFallbackProgressCount, Is.True);
        Assert.That(result.HasSolutionFiles, Is.False);
        Assert.That(result.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
        Assert.That(result.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_UnderTenMinutesWithSinglePostBaselineProgressRun_ReturnsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(6), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var baseline = new[] { new SolutionFileContent("App.cs", "class App { }") };
        var completion = new[] { new SolutionFileContent("App.cs", BuildLines(18)) }; // 2m + 180s = 5m (< 10m)

        var result = AssignmentAuthenticityPolicy.Evaluate(
            runs,
            [T0, T0.AddMinutes(6)],
            TwoTests,
            baseline,
            completion);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(1));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
        Assert.That(result.IsAuthentic, Is.True);
    }

    [Test]
    public void Evaluate_HybridProgressWithCodeChangeAndCompletionRun_ReturnsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            // Run 2 stays at 0/2 green, but student modified source files
            new TestRunSnapshot(2, 10, T0.AddMinutes(3), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            // Run 3 reaches 2/2 without another recorded file change -> green test progression still counts as progress run #2
            new TestRunSnapshot(3, 10, T0.AddMinutes(6), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddMinutes(3) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(1));
        Assert.That(result.UsedFallbackProgressCount, Is.False);
        Assert.That(result.HasSolutionFiles, Is.True);
    }

    [Test]
    public void Evaluate_BaselineConsumesCorrelatedFilesWithinTwoSeconds_OnlyCountsPostBaselineProgress()
    {
        // 48 LOC -> 10m required (>= 10m), so 2 post-baseline progress runs are required.
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddSeconds(2), T0.AddMinutes(12) };
        var baseline = new[] { new SolutionFileContent("App.cs", "") };
        var completion = new[] { new SolutionFileContent("App.cs", BuildLines(48)) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests, baseline, completion);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_NoOpRunWithoutCodeChangeOrTestProgress_DoesNotCountTowardProgress()
    {
        // 12 tests without solution files -> 2m + 12 * 45s = 11m (>= 10m), requiring 2 progress runs.
        HashSet<int> twelveTests = Enumerable.Range(1, 12).ToHashSet();
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, twelveTests.Select(id => new TestResultSnapshot(id, false)).ToList()),
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), twelveTests.Select(id => new TestResultSnapshot(id, false)).ToList()),
            new TestRunSnapshot(3, 10, T0.AddMinutes(12), twelveTests.Select(id => new TestResultSnapshot(id, true)).ToList())
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], twelveTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(2));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_ExactElapsedBoundary_RequiresAtLeastRequiredElapsedTime()
    {
        // 30 LOC delta -> 2m + 30 * 10s = 7m, 2 progress runs required
        var baseline = new[] { new SolutionFileContent("App.cs", "class App { }") };
        var completion = new[] { new SolutionFileContent("App.cs", BuildLines(30)) };

        var belowBoundary = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(3), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 10, T0.AddMinutes(6).AddSeconds(59), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ],
            [T0, T0.AddMinutes(3), T0.AddMinutes(6).AddSeconds(59)],
            TwoTests,
            baseline,
            completion);

        var exactBoundary = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(3), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 10, T0.AddMinutes(7), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ],
            [T0, T0.AddMinutes(3), T0.AddMinutes(7)],
            TwoTests,
            baseline,
            completion);

        Assert.That(belowBoundary.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(7)));
        Assert.That(belowBoundary.IsAuthentic, Is.False);
        Assert.That(belowBoundary.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(6).Add(TimeSpan.FromSeconds(59))));
        Assert.That(exactBoundary.IsAuthentic, Is.True);
        Assert.That(exactBoundary.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(7)));
    }

    [Test]
    public void Evaluate_PostCompletionRuns_DoNotExtendElapsedTimeOrProgress()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(4), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Re-running after completion must not turn fast completion authentic
            new TestRunSnapshot(4, 10, T0.AddMinutes(15), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddMinutes(2), T0.AddMinutes(4), T0.AddMinutes(15) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(4)));
        Assert.That(result.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(4)));
    }

    [Test]
    public void Evaluate_SingleTestWithoutSolutionFiles_CapsProgressRunsAtOneAndRequiresFiveMinutes()
    {
        var singleRun = AssignmentAuthenticityPolicy.Evaluate(
            [new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true)])],
            [],
            SingleTest);

        var belowTime = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(4).AddSeconds(59), [new TestResultSnapshot(1, true)])
            ],
            [],
            SingleTest);

        var validSingleTest = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true)])
            ],
            [],
            SingleTest);

        Assert.That(singleRun.IsAuthentic, Is.False);
        Assert.That(belowTime.IsAuthentic, Is.False);
        Assert.That(validSingleTest.IsAuthentic, Is.True);
        Assert.That(validSingleTest.ProgressRunsCount, Is.EqualTo(1));
        Assert.That(validSingleTest.RequiredProgressRuns, Is.EqualTo(1));
        Assert.That(validSingleTest.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(5)));
    }

    [Test]
    public void Evaluate_SingleTestWithSolutionFilesAtTenMinutesOrMore_RequiresTwoProgressRuns()
    {
        // 48 LOC -> 10m required (>= 10m), so even with 1 test, solution file changes allow & require 2 progress runs.
        var onePostBaselineRun = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true)])
            ],
            [T0, T0.AddMinutes(10)],
            SingleTest,
            [new SolutionFileContent("App.cs", "")],
            [new SolutionFileContent("App.cs", BuildLines(48))]);

        var twoPostBaselineRuns = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(3, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true)])
            ],
            [T0, T0.AddMinutes(5), T0.AddMinutes(10)],
            SingleTest,
            [new SolutionFileContent("App.cs", "")],
            [new SolutionFileContent("App.cs", BuildLines(48))]);

        Assert.That(onePostBaselineRun.RequiredProgressRuns, Is.EqualTo(2));
        Assert.That(onePostBaselineRun.IsAuthentic, Is.False);
        Assert.That(twoPostBaselineRuns.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(twoPostBaselineRuns.IsAuthentic, Is.True);
    }

    [Test]
    public void Evaluate_WithoutSolutionFiles_RegressionDoesNotDoubleCountPreviousMax()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(4), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(4, 10, T0.AddMinutes(6), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(5, 10, T0.AddMinutes(8), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
    }

    [Test]
    public void Evaluate_OutOfOrderRunsAndMixedDateTimeKinds_NormalizesAndSortsChronologically()
    {
        var unspecifiedStart = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Unspecified);
        var localMid = unspecifiedStart.AddMinutes(5).ToLocalTime();
        var utcEnd = unspecifiedStart.AddMinutes(11);

        var runs = new[]
        {
            new TestRunSnapshot(3, 10, utcEnd, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            new TestRunSnapshot(1, 10, unspecifiedStart, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, localMid, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(11)));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
    }

    [TestCase(0, 1, false, 5, 0, 1)]
    [TestCase(0, 1, true, 5, 0, 1)]
    [TestCase(0, 4, false, 5, 0, 1)]
    [TestCase(47, 2, true, 9, 50, 1)]
    [TestCase(48, 2, true, 10, 0, 2)]
    [TestCase(60, 2, true, 12, 0, 2)]
    [TestCase(5, 12, true, 11, 0, 2)]
    [TestCase(0, 8, false, 8, 0, 1)]
    [TestCase(120, 2, true, 20, 0, 2)]
    [TestCase(0, 25, false, 20, 0, 2)]
    public void CalculateThresholds_VariousLocAndTestCounts_AppliesFloorCeilingMaxAndTenMinuteRunThreshold(
        int locDelta,
        int testCount,
        bool hasSolutionFiles,
        int expectedMinutes,
        int expectedSeconds,
        int expectedProgressRuns)
    {
        var (requiredElapsedTime, requiredProgressRuns) = AssignmentAuthenticityPolicy.CalculateThresholds(
            locDelta,
            testCount,
            hasSolutionFiles);

        Assert.That(
            requiredElapsedTime,
            Is.EqualTo(TimeSpan.FromMinutes(expectedMinutes).Add(TimeSpan.FromSeconds(expectedSeconds))));
        Assert.That(requiredProgressRuns, Is.EqualTo(expectedProgressRuns));
    }

    [Test]
    public void CalculateThresholds_LongerEstimatedDurations_AlwaysRequireTwoProgressRuns()
    {
        var at12m = AssignmentAuthenticityPolicy.CalculateThresholds(60, 2, true);
        var at15m = AssignmentAuthenticityPolicy.CalculateThresholds(78, 2, true);
        var at20m = AssignmentAuthenticityPolicy.CalculateThresholds(120, 2, true);

        Assert.That(at12m, Is.EqualTo((TimeSpan.FromMinutes(12), 2)));
        Assert.That(at15m, Is.EqualTo((TimeSpan.FromMinutes(15), 2)));
        Assert.That(at20m, Is.EqualTo((TimeSpan.FromMinutes(20), 2)));
    }

    [Test]
    public void FindCompletionWindow_HandlesUncompletedSingleRunAndMultiRunCompletions()
    {
        Assert.That(AssignmentAuthenticityPolicy.FindCompletionWindow([], TwoTests), Is.Null);

        var incompleteRuns = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)])
        };
        Assert.That(AssignmentAuthenticityPolicy.FindCompletionWindow(incompleteRuns, TwoTests), Is.Null);

        var singleRunComplete = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var singleWindow = AssignmentAuthenticityPolicy.FindCompletionWindow(singleRunComplete, TwoTests);
        Assert.That(singleWindow, Is.Not.Null);
        Assert.That(singleWindow.FirstRunTimeUtc, Is.EqualTo(T0));
        Assert.That(singleWindow.FirstCompletionTimeUtc, Is.EqualTo(T0));

        var multiRuns = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(30), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var multiWindow = AssignmentAuthenticityPolicy.FindCompletionWindow(multiRuns, TwoTests);
        Assert.That(multiWindow, Is.Not.Null);
        Assert.That(multiWindow.FirstRunTimeUtc, Is.EqualTo(T0));
        Assert.That(multiWindow.FirstCompletionTimeUtc, Is.EqualTo(T0.AddMinutes(12)));
        Assert.That(multiWindow.BaselineCutoffUtc, Is.EqualTo(T0.AddSeconds(2)));
        Assert.That(multiWindow.CompletionCutoffUtc, Is.EqualTo(T0.AddMinutes(12).AddSeconds(2)));
    }

    [Test]
    public void Evaluate_NonAuthenticOneShotThenResetToZeroAndAuthenticRedo_ReturnsAuthenticWithRedoDiagnostics()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(8), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(4, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddMinutes(5), T0.AddMinutes(8), T0.AddMinutes(12) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(5)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(12)));
        Assert.That(result.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(7)));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
    }

    [Test]
    public void Evaluate_NonAuthenticThenResetToTwentyPercentAndAuthenticRedo_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, tenTests.Select(id => new TestResultSnapshot(id, true)).ToList()),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), tenTests.Select(id => new TestResultSnapshot(id, id <= 2)).ToList()),
            new TestRunSnapshot(3, 10, T0.AddMinutes(7), tenTests.Select(id => new TestResultSnapshot(id, id <= 6)).ToList()),
            new TestRunSnapshot(4, 10, T0.AddMinutes(15), tenTests.Select(id => new TestResultSnapshot(id, true)).ToList())
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(2)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(15)));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
    }

    [Test]
    public void Evaluate_NonAuthenticThenDropAboveTwentyPercent_DoesNotOpenNewAttempt()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, tenTests.Select(id => new TestResultSnapshot(id, true)).ToList()),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), tenTests.Select(id => new TestResultSnapshot(id, id <= 3)).ToList()),
            new TestRunSnapshot(3, 10, T0.AddMinutes(8), tenTests.Select(id => new TestResultSnapshot(id, id <= 7)).ToList()),
            new TestRunSnapshot(4, 10, T0.AddMinutes(16), tenTests.Select(id => new TestResultSnapshot(id, true)).ToList())
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0));
    }

    [Test]
    public void Evaluate_MultiRunClearingFromTwentyPercentToZero_AdvancesBaselineAndDoesNotCountClearingAsProgress()
    {
        HashSet<int> twelveTests = Enumerable.Range(1, 12).ToHashSet();
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, twelveTests.Select(id => new TestResultSnapshot(id, true)).ToList()),
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), twelveTests.Select(id => new TestResultSnapshot(id, id <= 2)).ToList()),
            new TestRunSnapshot(3, 10, T0.AddMinutes(3), twelveTests.Select(id => new TestResultSnapshot(id, false)).ToList()),
            new TestRunSnapshot(4, 10, T0.AddMinutes(15), twelveTests.Select(id => new TestResultSnapshot(id, true)).ToList())
        };
        var fileTimes = new[] { T0, T0.AddMinutes(2), T0.AddMinutes(3), T0.AddMinutes(15) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, twelveTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(3)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(15)));
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
        Assert.That(result.RequiredProgressRuns, Is.EqualTo(2));
    }

    [Test]
    public void Evaluate_MultipleResets_FirstRedoNonAuthenticSecondRedoAuthentic_ReturnsAuthentic()
    {
        var runs = new[]
        {
            // Attempt 1: non-authentic one-shot
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Attempt 2: reset, then completed too fast (1m < 5m) -> non-authentic
            new TestRunSnapshot(2, 10, T0.AddMinutes(2), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(3), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Attempt 3: reset again, then authentic completion (7m >= 5m, 2 progress runs)
            new TestRunSnapshot(4, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(5, 10, T0.AddMinutes(8), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(6, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(5)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(12)));
    }

    [Test]
    public void Evaluate_FailedRedoReturnsLatestCompletedAttemptDiagnostics_AndInProgressRedoPreservesCompletedStatus()
    {
        var runs = new[]
        {
            // Attempt 1: non-authentic one-shot
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Attempt 2: reset, completes too fast (2m < 5m) -> non-authentic
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(7), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Attempt 3: reset started, not completed yet
            new TestRunSnapshot(4, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(5)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(7)));
    }

    [Test]
    public void Evaluate_AlreadyAuthenticCompletionFollowedByResetToZero_RemainsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)]),
            // Later student resets/breaks code -> must NOT downgrade authentic completion
            new TestRunSnapshot(4, 10, T0.AddMinutes(20), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(10)));
    }

    [TestCase(6)]
    [TestCase(8)]
    public void Evaluate_HighBaselinePassRateThenWaitAndFinish_ReturnsNonAuthenticWithHighBaselineFlag(int baselinePassedCount)
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, baselinePassedCount),
            BuildRun(2, T0.AddMinutes(5), tenTests, 9),
            BuildRun(3, T0.AddMinutes(12), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.HasHighBaselinePassRate, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_ExactFiftyPercentBaselineBoundary_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 5),
            BuildRun(2, T0.AddMinutes(5), tenTests, 8),
            BuildRun(3, T0.AddMinutes(12), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.HasHighBaselinePassRate, Is.False);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_HighBaselineRecoveredViaPreProgressClearingAndPostCompletionReset_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();

        // Recovery 1: pre-progress clearing from 8/10 down to 0/10 advances baseline
        var preProgressRecoveryRuns = new[]
        {
            BuildRun(1, T0, tenTests, 8),
            BuildRun(2, T0.AddMinutes(1), tenTests, 0),
            BuildRun(3, T0.AddMinutes(7), tenTests, 5),
            BuildRun(4, T0.AddMinutes(14), tenTests, 10)
        };

        var preProgressResult = AssignmentAuthenticityPolicy.Evaluate(preProgressRecoveryRuns, [], tenTests);

        Assert.That(preProgressResult.IsCompleted, Is.True);
        Assert.That(preProgressResult.IsAuthentic, Is.True);
        Assert.That(preProgressResult.HasHighBaselinePassRate, Is.False);
        Assert.That(preProgressResult.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(1)));

        // Recovery 2: high-baseline completion fails first, then reset to <= 20% and authentic redo succeeds
        var postCompletionRecoveryRuns = new[]
        {
            BuildRun(1, T0, tenTests, 8),
            BuildRun(2, T0.AddMinutes(5), tenTests, 9),
            BuildRun(3, T0.AddMinutes(12), tenTests, 10),
            BuildRun(4, T0.AddMinutes(13), tenTests, 0),
            BuildRun(5, T0.AddMinutes(19), tenTests, 5),
            BuildRun(6, T0.AddMinutes(25), tenTests, 10)
        };

        var postCompletionResult = AssignmentAuthenticityPolicy.Evaluate(postCompletionRecoveryRuns, [], tenTests);

        Assert.That(postCompletionResult.IsCompleted, Is.True);
        Assert.That(postCompletionResult.IsAuthentic, Is.True);
        Assert.That(postCompletionResult.HasHighBaselinePassRate, Is.False);
        Assert.That(postCompletionResult.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(13)));
        Assert.That(postCompletionResult.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(25)));
    }

    [Test]
    public void Evaluate_SingleRapidBulkJumpThenWait_ReturnsNonAuthenticWithBulkProgressViolation()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(1), tenTests, 9),
            BuildRun(3, T0.AddMinutes(12), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.HasBulkProgressPacingViolation, Is.True);
        Assert.That(result.HasHighBaselinePassRate, Is.False);
    }

    [Test]
    public void Evaluate_SplitRapidPastesThenWait_ReturnsNonAuthenticWithBulkProgressViolation()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddSeconds(30), tenTests, 4),
            BuildRun(3, T0.AddMinutes(1), tenTests, 8),
            BuildRun(4, T0.AddMinutes(12), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.HasBulkProgressPacingViolation, Is.True);
        Assert.That(result.HasHighBaselinePassRate, Is.False);
    }

    [Test]
    public void Evaluate_BulkProgressPacingExactSixtyPercentFiftyPercentBoundary_ChecksExactTicks()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var baselineFiles = new[] { new SolutionFileContent("App.cs", "") };
        var completionFiles = new[] { new SolutionFileContent("App.cs", BuildLines(48)) }; // 48 LOC -> 10m required

        // 60% * 50% * 10m = 3m00s required for reaching 6/10
        var tooFastRuns = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(2).AddSeconds(59), tenTests, 6),
            BuildRun(3, T0.AddMinutes(10), tenTests, 10)
        };
        var tooFastResult = AssignmentAuthenticityPolicy.Evaluate(
            tooFastRuns,
            [T0, T0.AddMinutes(2).AddSeconds(59), T0.AddMinutes(10)],
            tenTests,
            baselineFiles,
            completionFiles);

        Assert.That(tooFastResult.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(10)));
        Assert.That(tooFastResult.IsCompleted, Is.True);
        Assert.That(tooFastResult.IsAuthentic, Is.False);
        Assert.That(tooFastResult.HasBulkProgressPacingViolation, Is.True);

        var exactBoundaryRuns = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(3), tenTests, 6),
            BuildRun(3, T0.AddMinutes(10), tenTests, 10)
        };
        var exactBoundaryResult = AssignmentAuthenticityPolicy.Evaluate(
            exactBoundaryRuns,
            [T0, T0.AddMinutes(3), T0.AddMinutes(10)],
            tenTests,
            baselineFiles,
            completionFiles);

        Assert.That(exactBoundaryResult.RequiredElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(10)));
        Assert.That(exactBoundaryResult.IsCompleted, Is.True);
        Assert.That(exactBoundaryResult.IsAuthentic, Is.True);
        Assert.That(exactBoundaryResult.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_LegitimateCascadingTestsAfterRealWork_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(6), tenTests, 9),
            BuildRun(3, T0.AddMinutes(11), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_LegitimateFastStartThenStuckOnFinalTest_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(2), tenTests, 3),
            BuildRun(3, T0.AddMinutes(4), tenTests, 6),
            BuildRun(4, T0.AddMinutes(6), tenTests, 9),
            BuildRun(5, T0.AddMinutes(14), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_SmallAssignmentWithFewerThanFourRemainingTests_SkipsBulkProgressCheck()
    {
        HashSet<int> threeTests = Enumerable.Range(1, 3).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, threeTests, 0),
            BuildRun(2, T0.AddSeconds(30), threeTests, 2),
            BuildRun(3, T0.AddMinutes(6), threeTests, 3)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], threeTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
    }

    [Test]
    public void Evaluate_BulkJumpViolationThenResetToZeroAndAuthenticRedo_ReturnsAuthentic()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 0),
            BuildRun(2, T0.AddMinutes(1), tenTests, 9),
            BuildRun(3, T0.AddMinutes(12), tenTests, 10),
            BuildRun(4, T0.AddMinutes(14), tenTests, 0),
            BuildRun(5, T0.AddMinutes(20), tenTests, 5),
            BuildRun(6, T0.AddMinutes(26), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.False);
        Assert.That(result.HasHighBaselinePassRate, Is.False);
        Assert.That(result.FirstActivityUtc, Is.EqualTo(T0.AddMinutes(14)));
        Assert.That(result.FirstCompletionUtc, Is.EqualTo(T0.AddMinutes(26)));
    }

    [Test]
    public void Evaluate_HighBaselineAndRapidBulkJumpCombined_ReturnsBothViolationFlagsTrue()
    {
        HashSet<int> tenTests = Enumerable.Range(1, 10).ToHashSet();
        var runs = new[]
        {
            BuildRun(1, T0, tenTests, 6),              // 60% baseline (> 50%), remainingTests = 4
            BuildRun(2, T0.AddSeconds(30), tenTests, 9), // +3/4 (75% of remaining) in 30s
            BuildRun(3, T0.AddMinutes(12), tenTests, 10)
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], tenTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.HasHighBaselinePassRate, Is.True);
        Assert.That(result.HasBulkProgressPacingViolation, Is.True);
    }

    private static TestRunSnapshot BuildRun(int testRunId, DateTime timestampUtc, IReadOnlySet<int> testIds, int passedCount)
    {
        return new TestRunSnapshot(
            testRunId,
            10,
            timestampUtc,
            testIds.Select(id => new TestResultSnapshot(id, id <= passedCount)).ToList());
    }

    private static string BuildLines(int count)
    {
        return string.Join(Environment.NewLine, Enumerable.Range(1, count).Select(i => $"int x{i} = {i};"));
    }
}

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

    private static string BuildLines(int count)
    {
        return string.Join(Environment.NewLine, Enumerable.Range(1, count).Select(i => $"int x{i} = {i};"));
    }
}

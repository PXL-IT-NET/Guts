using System;
using System.Collections.Generic;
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
    }

    [Test]
    public void Evaluate_BaselinePlusTwoGreenTestProgressRunsAndTenMinutesElapsed_ReturnsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(0));
        Assert.That(result.UsedFallbackProgressCount, Is.True);
        Assert.That(result.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(10)));
    }

    [Test]
    public void Evaluate_HybridProgressWithCodeChangeAndCompletionRun_ReturnsAuthentic()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            // Run 2 stays at 0/2 green, but student modified source files
            new TestRunSnapshot(2, 10, T0.AddMinutes(4), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            // Run 3 reaches 2/2 without another recorded file change -> green test progression still counts as progress run #2
            new TestRunSnapshot(3, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddMinutes(4) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.True);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(2));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(1));
        Assert.That(result.UsedFallbackProgressCount, Is.False);
    }

    [Test]
    public void Evaluate_BaselineConsumesCorrelatedFilesWithinTwoSeconds_OnlyCountsPostBaselineProgress()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };
        var fileTimes = new[] { T0, T0.AddSeconds(2), T0.AddMinutes(12) };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, fileTimes, TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
        Assert.That(result.CodeChangeRunsCount, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_NoOpRunWithoutCodeChangeOrTestProgress_DoesNotCountTowardProgress()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
        };

        var result = AssignmentAuthenticityPolicy.Evaluate(runs, [], TwoTests);

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(result.IsAuthentic, Is.False);
        Assert.That(result.ProgressRunsCount, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_TenMinuteBoundary_RequiresAtLeastTenMinutes()
    {
        var belowBoundary = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 10, T0.AddMinutes(9).AddSeconds(59), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ],
            [T0, T0.AddMinutes(5), T0.AddMinutes(9).AddSeconds(59)],
            TwoTests);

        var exactBoundary = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(5), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
                new TestRunSnapshot(3, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
            ],
            [T0, T0.AddMinutes(5), T0.AddMinutes(10)],
            TwoTests);

        Assert.That(belowBoundary.IsAuthentic, Is.False);
        Assert.That(belowBoundary.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(9).Add(TimeSpan.FromSeconds(59))));
        Assert.That(exactBoundary.IsAuthentic, Is.True);
        Assert.That(exactBoundary.ElapsedTime, Is.EqualTo(TimeSpan.FromMinutes(10)));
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
    public void Evaluate_SingleTestExerciseCap_RequiresOnePostBaselineProgressRunAndTenMinutes()
    {
        var singleRun = AssignmentAuthenticityPolicy.Evaluate(
            [new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, true)])],
            [T0],
            SingleTest);

        var belowTime = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(9).AddSeconds(59), [new TestResultSnapshot(1, true)])
            ],
            [T0, T0.AddMinutes(9).AddSeconds(59)],
            SingleTest);

        var validSingleTest = AssignmentAuthenticityPolicy.Evaluate(
            [
                new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false)]),
                new TestRunSnapshot(2, 10, T0.AddMinutes(10), [new TestResultSnapshot(1, true)])
            ],
            [T0, T0.AddMinutes(10)],
            SingleTest);

        Assert.That(singleRun.IsAuthentic, Is.False);
        Assert.That(belowTime.IsAuthentic, Is.False);
        Assert.That(validSingleTest.IsAuthentic, Is.True);
        Assert.That(validSingleTest.ProgressRunsCount, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_WithoutSolutionFiles_RegressionDoesNotDoubleCountPreviousMax()
    {
        var runs = new[]
        {
            new TestRunSnapshot(1, 10, T0, [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(2, 10, T0.AddMinutes(3), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(3, 10, T0.AddMinutes(6), [new TestResultSnapshot(1, false), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(4, 10, T0.AddMinutes(9), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, false)]),
            new TestRunSnapshot(5, 10, T0.AddMinutes(12), [new TestResultSnapshot(1, true), new TestResultSnapshot(2, true)])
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
}

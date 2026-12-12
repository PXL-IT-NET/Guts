using System;
using Guts.Domain.TopicAggregate.ProjectAggregate;
using NUnit.Framework;

namespace Guts.Domain.Tests.TopicAggregate.ProjectAggregate;

[TestFixture]
public class ProjectAssessmentDeadlinePolicyTests
{
    [Test]
    public void IsDeadlineExtendedIntoFuture_WhenExtendedAndInFuture_ShouldReturnTrue()
    {
        DateTime now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        DateTime previous = now.AddDays(-2);
        DateTime updated = now.AddDays(3);

        bool result = ProjectAssessmentDeadlinePolicy.IsDeadlineExtendedIntoFuture(previous, updated, now);

        Assert.That(result, Is.True);
    }

    [Test]
    public void IsDeadlineExtendedIntoFuture_WhenUnchanged_ShouldReturnFalse()
    {
        DateTime now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        DateTime deadline = now.AddDays(3);

        bool result = ProjectAssessmentDeadlinePolicy.IsDeadlineExtendedIntoFuture(deadline, deadline, now);

        Assert.That(result, Is.False);
    }

    [Test]
    public void IsDeadlineExtendedIntoFuture_WhenShortened_ShouldReturnFalse()
    {
        DateTime now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        DateTime previous = now.AddDays(5);
        DateTime updated = now.AddDays(2);

        bool result = ProjectAssessmentDeadlinePolicy.IsDeadlineExtendedIntoFuture(previous, updated, now);

        Assert.That(result, Is.False);
    }

    [Test]
    public void IsDeadlineExtendedIntoFuture_WhenExtendedButStillInPast_ShouldReturnFalse()
    {
        DateTime now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        DateTime previous = now.AddDays(-5);
        DateTime updated = now.AddDays(-1);

        bool result = ProjectAssessmentDeadlinePolicy.IsDeadlineExtendedIntoFuture(previous, updated, now);

        Assert.That(result, Is.False);
    }
}

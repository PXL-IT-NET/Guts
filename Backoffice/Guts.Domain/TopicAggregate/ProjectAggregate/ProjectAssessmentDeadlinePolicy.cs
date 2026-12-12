using System;

namespace Guts.Domain.TopicAggregate.ProjectAggregate;

public static class ProjectAssessmentDeadlinePolicy
{
    public static bool IsDeadlineExtendedIntoFuture(DateTime previousDeadlineUtc, DateTime newDeadlineUtc, DateTime nowUtc)
    {
        return newDeadlineUtc > previousDeadlineUtc && newDeadlineUtc > nowUtc;
    }
}

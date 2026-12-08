using System;
using System.Collections.Generic;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.GamificationAggregate.Competitions;
using Guts.Domain.GamificationAggregate.Profiles;

namespace Guts.Application.Dtos.Gamification;

public class StudentBadgeDto
{
    public int Value { get; set; }
    public Badge Badge => Badge.FromValue(Value);
    public string Name { get; set; }
    public string Description { get; set; }
    public string Icon { get; set; }
    public int XpReward { get; set; }
    public DateTime EarnedAt { get; set; }
}

public class RecentXpEventDto
{
    public string Description { get; set; }
    public int XpEarned { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RecentXpGainDto
{
    public int TotalXpGained { get; set; }
    public DateTime? PreviousVisitDate { get; set; }
    public IReadOnlyList<RecentXpEventDto> Events { get; set; } = new List<RecentXpEventDto>();
}

public class StudentGamificationProfileDto
{
    public int UserId { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public int CourseId { get; set; }
    public int PeriodId { get; set; }
    public bool ShowInLeaderBoard { get; set; }
    public bool UsePseudonym { get; set; }
    public string Pseudonym { get; set; }
    public string Avatar { get; set; }
    public int? ClassGroupId { get; set; }
    public string ClassGroupName { get; set; }
    public int TotalXp { get; set; }
    public int Level { get; set; }
    public string LevelTitle { get; set; }
    public int CurrentWeeklyStreak { get; set; }
    public int BestWeeklyStreak { get; set; }
    public bool IsActiveThisWeek { get; set; }
    public int TotalGreenTests { get; set; }
    public DateTime? LastLeaderboardVisitDate { get; set; }
    public RecentXpGainDto RecentGains { get; set; }
    public RetroactiveXpAdjustmentDto RetroactiveXpAdjustment { get; set; }
    public IReadOnlyList<StudentBadgeDto> EarnedBadges { get; set; } = new List<StudentBadgeDto>();
}

public class RetroactiveXpAdjustmentDto
{
    public int XpReclaimed { get; set; }
    public DateTime AdjustedAt { get; set; }
}

public class LeaderboardEntryDto
{
    public int Rank { get; set; }
    public int UserId { get; set; }
    public string DisplayName { get; set; }
    public string Avatar { get; set; }
    public string ClassGroupName { get; set; }
    public int Score { get; set; }
    public int Level { get; set; }
    public int WeeklyStreak { get; set; }
    public int GreenTestsCount { get; set; }
    public bool IsCurrentUser { get; set; }
    public HallOfFameTier Tier { get; set; }
    public string TierName { get; set; }
    public string TierIcon { get; set; }
    public int? NonAuthenticCompletionsCount { get; set; }
}

public class HallOfFameTierDto
{
    public HallOfFameTier Tier { get; set; }
    public int TierId => (int)Tier;
    public string Name { get; set; }
    public string Icon { get; set; }
    public int MinRank { get; set; }
    public int? MaxRank { get; set; }
    public bool IsCurrentTier { get; set; }
    public int StudentCount { get; set; }
}

public class HallOfFameTargetStudentDto
{
    public int UserId { get; set; }
    public string DisplayName { get; set; }
    public string Avatar { get; set; }
    public int Rank { get; set; }
    public int Score { get; set; }
    public int XpNeededToOvertake { get; set; }
    public string TierName { get; set; }
    public string TierIcon { get; set; }
}

public class HallOfFameStudentOptionDto
{
    public int UserId { get; set; }
    public string DisplayName { get; set; }
    public int Rank { get; set; }
    public int Score { get; set; }
    public string TierName { get; set; }
    public string TierIcon { get; set; }
}

public class HallOfFameLeaderboardDto
{
    public HallOfFameTierDto CurrentTier { get; set; }
    public IReadOnlyList<HallOfFameTierDto> VisibleTiers { get; set; } = new List<HallOfFameTierDto>();
    public IReadOnlyList<HallOfFameTierDto> AllTiers { get; set; } = new List<HallOfFameTierDto>();
    public HallOfFameTargetStudentDto NextTargetStudent { get; set; }
    public int? CurrentUserRank { get; set; }
    public IReadOnlyList<LeaderboardEntryDto> Entries { get; set; } = new List<LeaderboardEntryDto>();
    public IReadOnlyList<HallOfFameStudentOptionDto> StudentOptions { get; set; } = new List<HallOfFameStudentOptionDto>();
}

public class ClassGroupLeaderboardEntryDto
{
    public int Rank { get; set; }
    public int ClassGroupId { get; set; }
    public string ClassGroupName { get; set; }
    public int StudentCount { get; set; }
    public int TotalGreenTests { get; set; }
    public int ClassScore { get; set; }
    public int TotalXp { get; set; }
    public bool IsCurrentUserClass { get; set; }
    public int? CurrentUserContribution { get; set; }
}

public class CourseGamificationConfigDto
{
    public int CourseId { get; set; }
    public bool IsGamificationEnabled { get; set; }
    public bool IsWeeklyStreakEnabled { get; set; }
    public bool IsLeaderboardEnabled { get; set; }
    public bool IsClassCompetitionEnabled { get; set; }
    public bool IsTeamSynergyEnabled { get; set; }
    public bool IsBadgesEnabled { get; set; }
    public bool RequireAuthenticCompletion { get; set; } = true;
}

public class CourseClassGroupDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int CourseId { get; set; }
    public int PeriodId { get; set; }
}

public class EnrollStudentDto
{
    public bool ShowInLeaderBoard { get; set; } = true;
    public bool UsePseudonym { get; set; }
    public string Pseudonym { get; set; }
    public string Avatar { get; set; }
    public int? ClassGroupId { get; set; }
}

public class StreakReminderAssignmentDto
{
    public int AssignmentId { get; set; }
    public string AssignmentDescription { get; set; }
    public string TopicDescription { get; set; }
    public string TopicCode { get; set; }
    public int GreenTestsCount { get; set; }
    public int TotalTestsCount { get; set; }
    public string WebUrl { get; set; }
}

public class StreakReminderEmailMessage
{
    public Guts.Domain.UserAggregate.User Recipient { get; set; }
    public string CourseName { get; set; }
    public int CourseId { get; set; }
    public int CurrentStreak { get; set; }
    public string TargetStudentName { get; set; }
    public IReadOnlyList<StreakReminderAssignmentDto> RecommendedAssignments { get; set; } = new List<StreakReminderAssignmentDto>();
}

public class RetroactiveAuthenticityStudentImpactDto
{
    public int UserId { get; set; }
    public string DisplayName { get; set; }
    public int AffectedAssignmentsCount { get; set; }
    public int AffectedChaptersCount { get; set; }
    public int XpToReclaim { get; set; }
}

public class RetroactiveAuthenticityReclaimPreviewDto
{
    public int AffectedStudentsCount { get; set; }
    public int AffectedAssignmentsCount { get; set; }
    public int AffectedChaptersCount { get; set; }
    public int TotalXpToReclaim { get; set; }
    public bool Applied { get; set; }
    public IReadOnlyList<RetroactiveAuthenticityStudentImpactDto> StudentImpacts { get; set; } =
        new List<RetroactiveAuthenticityStudentImpactDto>();
}


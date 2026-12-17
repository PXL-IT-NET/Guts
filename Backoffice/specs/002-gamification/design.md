# Technical Design: Course Gamification

- **Feature ID**: `002-gamification`
- **Specification**: [`spec.md`](./spec.md)
- **Status**: `Implemented`

---

## 1. Architectural Overview

The Course Gamification subsystem hooks into test-run registration (`TestRunService.RegisterRunAsync`), exposes a REST API (`GamificationController`) for the Angular dashboard, and runs recurring Quartz.NET scheduled jobs (`009-scheduled-jobs`): `SprintLeaderboardJob` (to award weekly sprint medals and evaluate weekly streak resets) and `StreakReminderJob` (to dispatch idempotent, throttled Thursday midday streak reminder emails via `IMailSender` and `MessageTracker`).

```mermaid
flowchart TD
    IDE["IDE Test Client"] -->|POST /api/testruns| TRS["TestRunService"]
    TRS -->|ProcessTestRunAsync| GS["GamificationService"]
    SPA["Angular SPA (course-gamification)"] --> GC["GamificationController"]
    GC --> GS
    BG["SprintLeaderboardJob (Quartz.NET)"] -->|AwardWeeklySprintBadgesAsync| GS
    SRBG["StreakReminderJob (Quartz.NET)"] -->|SendStreakRemindersAsync| SRS["StreakReminderService"]
    SRS --> SCPR["IStudentCourseProfileRepository"]
    SRS --> TR["ITopicRepository"]
    SRS --> MS["IMailSender"]
    GS --> SCPR
    GS --> CGCR["ICourseGamificationConfigRepository"]
    GS --> CCGR["ICourseClassGroupRepository"]
    GS --> AR["IAssignmentRepository"]
    SCPR --> SCP["StudentCourseProfile (AggregateRoot)"]
    SCP --> WS["WeeklyStreak (ValueObject)"]
    SCP --> HOFL["HallOfFameLeague / HallOfFameTier"]
    SCP --> SB["StudentBadge (Entity)"]
    SCP --> GE["GamificationEvent (Entity)"]
```

---

## 2. Domain Layer (`Guts.Domain/GamificationAggregate/`)

### Aggregates, Entities, Value Objects & Enums

1. **`HallOfFameTier` (`HallOfFameTier.cs`) & `HallOfFameLeague` (`HallOfFameLeague.cs`)**
   - `HallOfFameTier` enum (ordered from lowest `1` to highest `8` so `newTier > previousTier` indicates promotion):
     - `Paper = 1` (Rank `201+`, Icon `"📜"`)
     - `Wood = 2` (Rank `151–200`, Icon `"🪵"`)
     - `Iron = 3` (Rank `101–150`, Icon `"⚒️"`)
     - `Bronze = 4` (Rank `76–100`, Icon `"🛡️"`)
     - `Silver = 5` (Rank `56–75`, Icon `"⚔️"`)
     - `Gold = 6` (Rank `36–55`, Icon `"👑"`)
     - `Diamond = 7` (Rank `16–35`, Icon `"💎"`)
     - `Obsidian = 8` (Rank `1–15`, Icon `"🌋"`)
   - `HallOfFameLeague` static domain helper encapsulating `[DR-7]`:
     - `HallOfFameTier GetTierForRank(int rank)`:
       - Enforces `Contracts.Require(rank > 0, "Rank must be positive.")`.
       - Maps 1-based rank intervals: `1..15` ➔ `Obsidian`, `16..35` ➔ `Diamond`, `36..55` ➔ `Gold`, `56..75` ➔ `Silver`, `76..100` ➔ `Bronze`, `101..150` ➔ `Iron`, `151..200` ➔ `Wood`, `>= 201` ➔ `Paper`.
     - `(HallOfFameTier Tier, string Name, int MinRank, int? MaxRank, string Icon) GetTierMetadata(HallOfFameTier tier)`: returns display metadata for a tier.
     - `IReadOnlyList<HallOfFameTier> GetAllTiersDescending()`: returns `[Obsidian, Diamond, Gold, Silver, Bronze, Iron, Wood, Paper]`.
     - `IReadOnlyList<HallOfFameTier> GetVisibleTierWindow(HallOfFameTier currentTier)`:
       - Returns the 4-tier progression window `[Previous2, Previous1, Current, Next1]` showing only the next tier to reach (unless in the two lowest levels `Paper` or `Wood`), ordered from lowest to highest tier in the 4-tier slice:
         - When `currentTier <= Iron (3)` (`Paper`, `Wood`, `Iron`): `[Paper, Wood, Iron, Bronze]` (`1, 2, 3, 4`).
         - When `currentTier >= Diamond (7)` (`Diamond`, `Obsidian`): `[Silver, Gold, Diamond, Obsidian]` (`5, 6, 7, 8`).
         - Otherwise (`Bronze` through `Gold`): `[currentTier - 2, currentTier - 1, currentTier, currentTier + 1]`.

2. **`StudentCourseProfile` (`StudentCourseProfile.cs`)**
   - `AggregateRoot` scoped to `(UserId, CourseId, PeriodId)`.
   - Persisted properties:
     - Existing: `ShowInLeaderBoard`, `UsePseudonym`, `Pseudonym`, `Avatar`, `ClassGroupId`, `TotalXp`, `WeeklyStreak`, `LastLeaderboardVisitDate`, `Badges`, `Events`.
     - New (`[DR-8]`):
       - `public int? BestHallOfFameRank { get; private set; }`
       - `public HallOfFameTier? BestHallOfFameTier { get; private set; }`
   - Computed properties:
     - `Level` ($\lfloor\sqrt{\text{TotalXp}/25.0}\rfloor + 1$) and `LevelTitle`.
     - `public DateTime LastXpEarnedAt`: returns the maximum `CreatedAt` timestamp among `Events.Where(e => e.XpEarned > 0)`, or `DateTime.MaxValue` if none exist (`[DR-7]` tie-breaking: the student who reached their `TotalXp` earlier has a smaller `LastXpEarnedAt` and ranks higher).
   - Domain methods:
     - `Enroll`, `HideFromLeaderboard`, `ShowOnLeaderboard`, `RecordLeaderboardVisit`
     - `AwardPassedTestXp`: awards `10 XP` per unique passing test; when `isBadgesEnabled == true`, awards `FirstSpark` ($\ge 1$ passed test), `QuarterCentury` ($\ge 25$ passed tests), `HalfCentury` ($\ge 50$ passed tests), `CenturyClub` ($\ge 100$ passed tests), time-of-day badges (`NightOwl`, `EarlyBird`), and `WeekendWarrior` (evaluating time-of-day and weekend checks in `Europe/Brussels` local time while storing the UTC `timestamp` as `EarnedAt`).
     - `AwardAssignmentBonus`: awards `50 XP` (+ quick completion speed bonus) when `isAuthentic == true`, or records `0 XP` (incrementing `NonAuthenticCompletionsCount` and skipping `AssignmentCompletedQuickly`) when `isAuthentic == false`; when `isBadgesEnabled == true`, awards `FirstVictory`, `HighFive`, and `SpeedDemon` regardless of authenticity.
     - `AwardChapterBonus`: awards `100 XP` when `isAuthentic == true`, or records `0 XP` when `isAuthentic == false`; awards `CleanSweep` when `isBadgesEnabled == true`.
     - `HasCompletedAssignmentAuthentically`, `HasPendingRetroactiveXpAdjustment`, `ReclaimNonAuthenticCompletionXp` (`XpEarned = 0` on non-authentic completion events, recalculates `TotalXp`/`LastXpEarnedAt`/`NonAuthenticCompletionsCount`, records pending student adjustment notice), `UpgradeAssignmentToAuthentic`, and `UpgradeChapterToAuthentic` (upgrades existing `0-XP` completion/quick/chapter events when a non-authentic completion is redone authentically).
     - `RecordWeeklyActivity`: updates `WeeklyStreak`; when `isBadgesEnabled == true`, awards `WarmingUp` (`CurrentStreak >= 2`), `OnFire` (`CurrentStreak >= 4`), `Unstoppable` (`CurrentStreak >= 6`), and `IronWill` (`CurrentStreak >= 8`).
     - `AwardTeamSynergyBonus`, `NeedsWeeklyStreakEvaluation`, `EvaluateWeeklyStreak`
     - `AwardBadge(Badge badge, DateTime timestamp)`: enforces `badge != null`, ensures each badge type is awarded at most once, records `StudentBadge`, and when `badge.XpReward > 0` and no `(BadgeEarned, badge.Value)` event exists yet, adds `badge.XpReward` to `TotalXp`, updates `LastXpEarnedAt` only when `!LastXpEarnedAt.HasValue || timestamp > LastXpEarnedAt.Value`, and adds `GamificationEvent(Id, GamificationEventType.BadgeEarned, badge.Value, badge.XpReward, timestamp)`.
     - **New**: `public bool EvaluateHallOfFameProgression(int previousRank, int newRank, DateTime timestamp)` (`[AC-2]`, `[DR-8]`):
       - Enforces `Contracts.Require(previousRank > 0, "Previous rank must be positive.")` and `Contracts.Require(newRank > 0, "New rank must be positive.")`.
       - Computes effective prior best rank: `int effectiveBestRank = BestHallOfFameRank.HasValue ? Math.Min(BestHallOfFameRank.Value, previousRank) : previousRank;`
       - Computes effective prior best tier:
         ```csharp
         HallOfFameTier previousTier = HallOfFameLeague.GetTierForRank(previousRank);
         HallOfFameTier effectiveBestTier = BestHallOfFameTier.HasValue
             ? (HallOfFameTier)Math.Max((int)BestHallOfFameTier.Value, (int)previousTier)
             : previousTier;
         ```
       - If `newRank < previousRank && newRank < effectiveBestRank`:
         - Counts `int overtakesToday = Events.Count(e => e.EventType == GamificationEventType.HallOfFameOvertake && e.CreatedAt.Date == timestamp.Date);`
         - For each newly surpassed rank `r` from `effectiveBestRank - 1` down to `newRank`:
           - If no `GamificationEvent` with `(HallOfFameOvertake, r)` exists yet:
             - Determines daily-capped XP (`4` when `overtakesToday == 0`, `2` when `overtakesToday == 1` to reach the `6 XP` daily max, `0` when `overtakesToday >= 2`), increments `overtakesToday++`, adds `new GamificationEvent(Id, GamificationEventType.HallOfFameOvertake, r, overtakeXp, timestamp)`, and if `overtakeXp > 0`, increments `TotalXp += overtakeXp` and updates `LastXpEarnedAt = timestamp`.
       - Computes `HallOfFameTier newTier = HallOfFameLeague.GetTierForRank(newRank)`.
       - If `(int)newTier > (int)effectiveBestTier`:
         - For each newly reached tier value `t` from `(int)effectiveBestTier + 1` to `(int)newTier`:
           - If no `GamificationEvent` with `(HallOfFameTierUp, t)` exists yet, adds `new GamificationEvent(Id, GamificationEventType.HallOfFameTierUp, t, 5, timestamp)` and increments `TotalXp += 5`.
       - Updates `BestHallOfFameRank = Math.Min(effectiveBestRank, newRank)` and `BestHallOfFameTier = (HallOfFameTier)Math.Max((int)effectiveBestTier, (int)newTier)`.
       - Returns `true` if `TotalXp` changed.
     - **New**: `public bool EvaluateWeeklyRankDefense(int year, int weekNumber, int currentRank, int totalRankedStudents, IReadOnlyCollection<int> allAvailableCourseTestIds, bool isBadgesEnabled = true)` (`[AC-8]`, `[DR-8]`):
       - Enforces `Contracts.Require(currentRank > 0, "Current rank must be positive.")` and `Contracts.Require(totalRankedStudents >= currentRank, "Total ranked students must be at least currentRank.")`.
       - Requires `ShowInLeaderBoard == true`, `TotalXp > 0`, `BestHallOfFameRank.HasValue && currentRank <= BestHallOfFameRank.Value`, and `(currentRank == 1 || currentRank < totalRankedStudents)`.
       - Checks weekly activity (`Events.Any(e => e.XpEarned > 0 && e.CreatedAt >= startOfWeek && e.CreatedAt <= endOfWeek)`) OR all-tests-passed protection (`allAvailableCourseTestIds is { Count: > 0 } && allAvailableCourseTestIds.All(passedTestIds.Contains)`).
       - Computes `int weekTargetId = year * 100 + weekNumber;`. If `(HallOfFameRankDefended, weekTargetId)` already exists, returns `false`.
       - Awards `+5 XP` (`GamificationEventType.HallOfFameRankDefended`, `TargetId = weekTargetId`, `CreatedAt = endOfWeek`), updates `BestHallOfFameRank = currentRank`, and if `isBadgesEnabled == true` and `Events.Count(e => e.EventType == GamificationEventType.HallOfFameRankDefended) >= 3`, awards `BadgeType.RankDefender` (`earnedAt = endOfWeek`).

3. **`GamificationEvent` (`GamificationEvent.cs`), `GamificationEventType` (`GamificationEventType.cs`) & `Badge` (`Badge.cs`)**
   - `Badge` Value Object values (`1..23`, excluding `3`), each carrying `XpReward` (`20–100 XP`; `0` for unknown fallback via `Badge.FromValue`):
     - `FirstSpark = 1` (`"First Spark"`, `🌱`, `20 XP`)
     - `SpeedDemon = 2` (`"Speed Demon"`, `⚡`, `60 XP`)
     - `CleanSweep = 4` (`"Clean Sweep"`, `🧹`, `60 XP`)
     - `NightOwl = 5` (`"Night Owl"`, `🦉`, `20 XP`)
     - `EarlyBird = 6` (`"Early Bird"`, `🌅`, `20 XP`)
     - `WeekendWarrior = 7` (`"Weekend Warrior"`, `⚔️`, `20 XP`)
     - `CenturyClub = 8` (`"Century Club"`, `💯`, `60 XP`)
     - `OnFire = 9` (`"On Fire"`, `🔥`, `60 XP`)
     - `IronWill = 10` (`"Iron Will"`, `🛡️`, `100 XP`)
     - `SprintGold = 11` (`"Sprint Gold"`, `🥇`, `100 XP`)
     - `TeamPowerhouse = 12` (`"Team Powerhouse"`, `🤝`, `40 XP`)
     - `SprintSilver = 13` (`"Sprint Silver"`, `🥈`, `80 XP`)
     - `SprintBronze = 14` (`"Sprint Bronze"`, `🥉`, `60 XP`)
     - `SprintTop4 = 15` (`"Sprint Top 4"`, `🎖️`, `40 XP`)
     - `SprintTop5 = 16` (`"Sprint Top 5"`, `⭐`, `40 XP`)
     - `WarmingUp = 17` (`"Warming Up"`, `🕯️` — `"Maintained a 2-week coding streak"`, `40 XP`)
     - `Unstoppable = 18` (`"Unstoppable"`, `☄️` — `"Maintained a 6-week coding streak"`, `80 XP`)
     - `QuarterCentury = 19` (`"Quarter Century"`, `🎯` — `"Achieved 25 unique passing tests in the course"`, `40 XP`)
     - `HalfCentury = 20` (`"Half Century"`, `🏅` — `"Achieved 50 unique passing tests in the course"`, `40 XP`)
     - `FirstVictory = 21` (`"First Victory"`, `🏁` — `"Completed all tests of your first assignment"`, `20 XP`)
     - `HighFive = 22` (`"High Five"`, `🖐️` — `"Completed all tests of 5 assignments in the course"`, `60 XP`)
     - `RankDefender = 23` (`"Rank Defender"`, `🏰` — `"Defended your Hall of Fame rank without being overtaken for 3 weeks"`, `80 XP`)
   - `GamificationEventType` enum values:
     - `PassedTest = 1`
     - `AssignmentCompleted = 2`
     - `ChapterCompleted = 3`
     - `TeamSynergy = 4`
     - `AssignmentCompletedQuickly = 5`
     - `HallOfFameOvertake = 6` (`TargetId = surpassedRank`, `XpEarned = 4, 2, or 0` capped at `6 XP/day`)
     - `HallOfFameTierUp = 7` (`TargetId = (int)reachedTier`, `XpEarned = 5`)
     - `HallOfFameRankDefended = 8` (`TargetId = year * 100 + weekNumber`, `XpEarned = 5`)
     - `BadgeEarned = 9` (`TargetId = badge.Value`, `XpEarned = badge.XpReward`)

4. **`CourseClassGroup` (`CourseClassGroup.cs`)** (`[AC-4]`, `[DR-13]`):
   - Encapsulates Class Championship stepped-bracket scoring:
     - `public const int JoinBonusPoints = 5;`
     - `public static double GetContributionWeightForRank(int withinClassRank)`:
       - Enforces `Contracts.Require(withinClassRank > 0, "Within-class rank must be positive.");`
       - Returns `1.00` for ranks `1..5`, `0.60` for ranks `6..10`, `0.30` for ranks `11..15`, and `0.15` for ranks `>= 16`.
     - `public static int CalculateStudentContribution(int totalXp, int withinClassRank)`:
       - Enforces `Contracts.Require(totalXp >= 0, "Total XP cannot be negative.");` and `Contracts.Require(withinClassRank > 0, "Within-class rank must be positive.");`
       - Returns `JoinBonusPoints + (int)Math.Round(totalXp * GetContributionWeightForRank(withinClassRank), MidpointRounding.AwayFromZero);`
     - `public static (int ClassScore, int? CurrentUserContribution) CalculateClassScore(IEnumerable<StudentCourseProfile> classProfiles, int? currentUserId = null)`:
       - Enforces `Contracts.Require(classProfiles != null, "Class profiles cannot be null.");`
       - Orders profiles by `TotalXp` descending, then `LastXpEarnedAt` ascending, then `Id` ascending (`[DR-7]`, `[DR-13]`).
       - Sums `CalculateStudentContribution(profile.TotalXp, rank)` across all ordered profiles (`0` if empty), capturing the contribution for `profile.UserId == currentUserId.Value` when `currentUserId.HasValue`.

5. **`RecentGainsSummary` (`RecentGainsSummary.cs`) & `AggregatedXpGain` (`AggregatedXpGain.cs`)** (`[AC-5]`):
   - Pure domain event aggregator and Value Object encapsulating recent XP gain summarization:
     - Aggregates multiple `PassedTest` events into a single entry: `"Made {count} test(s) green"` with summed XP and latest event timestamp.
     - Aggregates multiple `HallOfFameOvertake` events into a single entry: `"Overtake bonus (surpassed {count} student(s) in Hall of Fame)"` with summed XP.
     - Maps `HallOfFameTierUp`, `HallOfFameRankDefended`, `BadgeEarned` (`"Earned badge: {BadgeName}"`), and other bonus events individually with intention-revealing descriptions.
     - Computes `TotalXpGained` across all aggregated gains.

6. **`WeeklySprintCompetition` (`WeeklySprintCompetition.cs`) & `ClassGroupCompetition` (`ClassGroupCompetition.cs`)**:
   - Pure, stateless domain services in `Guts.Domain.GamificationAggregate.Competitions`:
     - `WeeklySprintCompetition.DetermineStandings(profiles, startOfWeek, endOfWeek)`: calculates student weekly sprint scores, green test counts, and tie-breaking standings (`Score` descending, `GreenTestsCount` descending, `LastXpEarnedAt` ascending).
     - `ClassGroupCompetition.DetermineStandings(classGroups, profiles, currentUserId)`: calculates class group standings using stepped-bracket contribution weighting.

7. **`IsoWeek` (`Guts.Domain.ValueObjects.IsoWeek`) & `StreakAtRiskPolicy` (`Guts.Domain.GamificationAggregate.Profiles.StreakAtRiskPolicy`)**:
   - `IsoWeek` Value Object encapsulating ISO 8601 week calculations, boundaries (`StartOfWeek`, `EndOfWeek`), arithmetic (`AddWeeks`), comparisons, and formatting (`ToString("yyyy-Www")`).
   - `StreakAtRiskPolicy.IsStreakAtRisk`: pure domain specification determining whether a student's active streak is at risk based on ISO week activity and course completion status (`[DR-10]`).

8. **`AssignmentRecommendationPolicy` (`AssignmentRecommendationPolicy.cs`) & `RecommendedAssignment` (`RecommendedAssignment.cs`)** (`[DR-11]`):
   - Pure domain policy in `Guts.Domain.AssignmentAggregate`:
     - Filters out 100% completed assignments.
     - Prioritizes in-progress assignments (passed $\ge 1$ test but $< 100\%$) ordered by completion progress descending.
     - Falls back to earliest unattempted assignments, returning up to `maxRecommendations` (`RecommendedAssignment`).

9. **`TestRun` Domain Metrics (`Guts.Domain.TestRunAggregate.TestRun`)**:
   - Intention-revealing domain properties: `HasPassingTests`, `PassedTestsCount`, `FailedTestsCount`, eliminating procedural LINQ inspection in `GamificationService` and `TestRunController`.

10. **`AssignmentAuthenticityPolicy` (`AssignmentAuthenticityPolicy.cs`) & `SolutionCodeDeltaCalculator` (`SolutionCodeDeltaCalculator.cs`)** (`[AC-2]`, `[AC-9]`, `[DR-14]`):
   - Pure domain policy evaluating `(TestRunSnapshots, SolutionFileModifyDateTimesUtc, AssignmentTestIds, BaselineSolutionFiles, CompletionSolutionFiles)` ordered chronologically up to first 100% completion:
     - First test run serves as the baseline (files saved `<= firstRunTimeUtc + 2s` are consumed with the baseline).
     - `SolutionCodeDeltaCalculator` computes meaningful added/modified LOC between baseline and completion student/team files (ignoring blank/whitespace-only lines, solo `{`/`}` lines, and teacher solution files, without language-specific comment stripping).
     - Computes `RequiredElapsedTime = Clamp(Max(2m + locDelta * 10s, 2m + testCount * 45s), 5m, 20m)` and `RequiredProgressRuns` (`1` when `RequiredElapsedTime < 10m`, else `2`, capped by `testCount` only when no solution files exist).
     - Requires `ElapsedTime >= RequiredElapsedTime` AND `ProgressRunsCount >= RequiredProgressRuns` (post-baseline hybrid progress runs where cumulative passing tests strictly increase OR at least one `SolutionFile` was modified within `+2s` of the run) AND `!HasHighBaselinePassRate` AND `!HasBulkProgressPacingViolation`.
     - **Variant A (`MaxBaselinePassRate = 0.50`)**: Flags `HasHighBaselinePassRate = true` if `(decimal)baselinePassedCount / totalAssignmentTests > 0.50m`.
     - **Variant B (`MinRemainingTestsForBulkProgressCheck = 4`, `BulkProgressThreshold = 0.60`, `BulkProgressPaceFactor = 0.50`)**: Tracks intermediate passing-test milestones `(PassedCount, ElapsedSinceBaseline)` before 100% completion. When `remainingTests = totalAssignmentTests - baselinePassedCount >= 4`, if any milestone reaches `progressRatio = (decimal)(passedCount - baselinePassedCount) / remainingTests >= 0.60m` with `ElapsedSinceBaseline.Ticks < Math.Round(RequiredElapsedTime.Ticks * progressRatio * 0.50m, MidpointRounding.AwayFromZero)`, flags `HasBulkProgressPacingViolation = true`.
     - Supports reset-and-redo mitigation after non-authentic completions (including high-baseline or bulk-jump rejections): a post-completion run where cumulative passing tests drop to `<= 20%` opens a new attempt window (advancing `baselineTimeUtc`/`baselinePassedCount` and clearing intermediate milestones if passing tests drop further before any progress), returning the first authentic completed attempt or the latest completed attempt's diagnostics.

11. **`CourseGamificationConfig` (`CourseGamificationConfig.cs`)**:
   - Adds `RequireAuthenticCompletion` (default `true`).

---

## 3. Business Layer (`Guts.Application`)

### Repository Contracts (`Guts.Application/Repositories/`)
- `IStudentCourseProfileRepository`:
  - Existing methods: `GetByUserCourseAndPeriodAsync`, `GetByCourseAndPeriodAsync`, `GetForLeaderboardByCourseAndPeriodAsync`, `CountAssignmentCompletionsAsync`, `UpdateRangeAsync`.
  - **New method**:
    - `Task<bool> IsUserLectorAsync(int userId);` — Returns `true` if the user has the `Lector` role (`[DR-9]`).

### Application Services (`Guts.Application/Services/` & `Guts.Application/Communication/`)
- **`IMailSender` / `MailSender` (`Guts.Application/Communication/MailSender.cs`)** (`[US-8]`, `[AC-7]`):
  - Adds method:
    ```csharp
    Task SendStreakReminderEmailAsync(
        User user,
        string courseName,
        int currentStreak,
        string? targetStudentName,
        IReadOnlyList<StreakReminderAssignmentDto> recommendedAssignments);
    ```
  - Composes an encouraging HTML email message (`[AC-7]`):
    - **Subject**: `"Keep your momentum going in " + courseName + "!"`
    - **Salutation**: `"Dear " + (string.IsNullOrWhiteSpace(user.FirstName) ? "student" : user.FirstName) + ","`
    - **Streak status**: Highlights that the student is on an active `{currentStreak}`-week streak and reminds them to practice before Sunday 23:59 UTC to keep it alive.
    - **Target to beat**: If `targetStudentName` is provided, includes a motivational callout: `"🎯 Target to beat: You're close to overtaking " + targetStudentName + " in the Hall of Fame!"`
    - **Recommended assignments**: Renders an unordered list of suggested assignments with their topic name, assignment description, green/total test progress, and direct HTML links into the GUTS web app.
    - **Call-to-Action**: Direct button/link to the course gamification dashboard (`"{webAppBaseUrl}/courses/{courseId}/gamification"`).
  - Sends email via `ISmtpClient.SendMailAsync(message)`.

- **`IStreakReminderService` / `StreakReminderService` (`Guts.Application/Services/StreakReminderService.cs`)** (`[US-8]`, `[AC-7]`, `[DR-10]`, `[DR-11]`, `[DR-12]`):
  - Interface:
    ```csharp
    public interface IStreakReminderService
    {
        Task<int> SendStreakRemindersAsync(DateTime executionTime, CancellationToken cancellationToken = default);
    }
    ```
  - Orchestration:
    1. Loads current academic period via `IPeriodRepository.GetPeriodAsync()`.
    2. Loads all courses and their gamification configs via `ICourseRepository` and `ICourseGamificationConfigRepository`. Filters to courses where `IsGamificationEnabled == true` and `IsWeeklyStreakEnabled == true`.
    3. For each active course:
       - Loads all topics with assignments and tests via `ITopicRepository.GetByCourseWithAssignmentsAndTestsAsync(courseId, periodId)`. Collects all course test IDs. If 0 tests exist, skips course.
       - Loads all student profiles via `IStudentCourseProfileRepository.GetByCourseAndPeriodAsync(courseId, periodId)`.
       - Filters eligible students per `[DR-10]`:
         - User is not a lector (`!await studentCourseProfileRepository.IsUserLectorAsync(profile.UserId)`).
         - `profile.WeeklyStreak.CurrentStreak > 0`.
         - Student earned `0 XP` in current ISO week (`profile.Events.Where(e => ISOWeek.GetYear(e.CreatedAt) == year && ISOWeek.GetWeekOfYear(e.CreatedAt) == week).Sum(e => e.XpEarned) == 0`).
         - Passed tests count is strictly less than total course tests count (`!allCourseTestIds.All(passedTestIds.Contains)`).
       - For each eligible student:
         - Resolves recipient `User` via `IUserRepository.GetByIdAsync(profile.UserId)`.
         - Resolves `targetStudentName`: If `profile.ShowInLeaderBoard`, finds the student immediately preceding them in the course Hall of Fame ranking (`[DR-7]`).
         - Resolves up to 2 `recommendedAssignments` per `[DR-11]`:
           - Primary: In-progress assignments where student has passed $\ge 1$ test but $< 100\%$ tests.
           - Secondary: Earliest unattempted assignments (0 tests passed).
         - Enqueues `StreakReminderEmailMessage` into a send queue.
    4. Idempotent & Throttled Queue Processing (`[DR-12]`, `009-scheduled-jobs`):
       - Tracks each recipient per `(course, ISO week)` via `IMessageTrackerRepository` & `IMessageTrackerFactory` (`EntityType = "StreakReminder:{year}-W{weekNumber:D2}"`, `EntityId = course.Id`, `Email = student.Email`), skipping already-succeeded or max-retried entries and marking `Sending` ➔ `Succeeded` / `Failed`.
       - Sequentially dequeues each eligible message and calls `_mailSender.SendStreakReminderEmailAsync(...)`.
       - Enforces an asynchronous throttle delay between consecutive dispatches (`IMailThrottler.ThrottleAsync(cancellationToken)`) to protect SMTP reputation and avoid spam categorization.
       - Wraps each individual send in a `try/catch` block: marks the tracker failed, logs errors with `ILogger<StreakReminderService>`, and continues draining the queue for subsequent students.
       - Returns total count of successfully sent reminder emails.

### Application Services (`Guts.Application/Services/`)
- **`IGamificationService` / `GamificationService`** (`GamificationService.cs`):
  - `GetStudentCourseProfileAsync(int userId, int courseId, int? periodId = null, bool isLector = false, int? perspectiveUserId = null)`:
    - Resolves target user: `int targetUserId = isLector && perspectiveUserId.HasValue ? perspectiveUserId.Value : userId;`
    - Loads or creates the profile for `targetUserId` in `(courseId, period.Id)`.
    - Evaluates weekly streak expiration if needed.
    - If `isLector && perspectiveUserId.HasValue`, does **not** call `profile.RecordLeaderboardVisit()` so teacher inspection does not overwrite `LastLeaderboardVisitDate` or clear the student's recent gains banner.
    - Returns `StudentGamificationProfileDto` including level, streak, XP, and `EarnedBadges`.
  - `ProcessTestRunAsync(TestRun testRun)`:
    1. Short-circuits immediately if `await studentCourseProfileRepository.IsUserLectorAsync(testRun.UserId)` is `true` (`[AC-2]`, `[DR-9]`).
    2. Captures `int xpBefore = profile.TotalXp;` and `DateTime lastXpBefore = profile.LastXpEarnedAt;` prior to awarding test, assignment, chapter, and team synergy XP.
    3. If `config.IsLeaderboardEnabled && profile.ShowInLeaderBoard && profile.TotalXp > xpBefore`:
       - Loads `optedInProfiles = await studentCourseProfileRepository.GetForLeaderboardByCourseAndPeriodAsync(courseId, periodId)`.
       - Computes the student's `previousRank` (ranked using `(xpBefore, lastXpBefore)` against the other opted-in profiles) and `newRank` (ranked using `(profile.TotalXp, profile.LastXpEarnedAt)` against the other opted-in profiles) using the `[DR-7]` ordering (`TotalXp` descending, `LastXpEarnedAt` ascending, `Id` ascending).
       - Invokes `profile.EvaluateHallOfFameProgression(previousRank, newRank, testRun.CreateDateTime)`.
    4. Persists `profile` via `studentCourseProfileRepository.UpdateAsync(profile)`.
  - `GetStudentCourseProfileAsync(...)` (`[AC-5]`):
    - Delegates recent XP event summarization to domain aggregator `RecentGainsSummary`:
      - Aggregates `PassedTest` events into `"Made {count} test(s) green"`.
      - Aggregates `HallOfFameOvertake` events into a single entry with summed XP.
      - Maps `HallOfFameTierUp`, `HallOfFameRankDefended`, `BadgeEarned` (`"Earned badge: {BadgeName}"`), and other bonuses to individual entries.
    - Evaluates weekly streak expiration via `profile.NeedsWeeklyStreakEvaluation` and `profile.EvaluateWeeklyStreak`.
  - `AwardWeeklySprintBadgesAsync(int year, int weekNumber, int? periodId = null)` (`[US-6]`, `[AC-6]`, `[AC-8]`):
    - Evaluates weekly Hall of Fame Rank Defense first for each active course where `IsGamificationEnabled && IsLeaderboardEnabled`:
      - Ranks opted-in students with `TotalXp > 0` by `[DR-7]` ordering (`TotalXp` descending, `LastXpEarnedAt` ascending, `Id` ascending).
      - Invokes `profile.EvaluateWeeklyRankDefense(...)` and persists modified profiles via `UpdateRangeAsync`.
    - Awards weekly sprint badges for the completed ISO week `(year, weekNumber)` (Friday `23:59:59 UTC` cutoff) afterward so Sprint badge XP does not retroactively alter Rank Defense eligibility.
    - Evaluates weekly streak resets for the new Monday (`nextMonday`).
  - `GetWeeklySprintLeaderboardAsync(int courseId, int currentUserId, int? periodId = null)`:
    - Highlights `IsCurrentUser = item.Profile.UserId == currentUserId` (where `currentUserId` is the authenticated student or the Lector's `perspectiveUserId`).
  - `GetHallOfFameLeaderboardAsync(int courseId, int currentUserId, int? periodId = null, bool isLector = false, int? perspectiveUserId = null, HallOfFameTier? selectedTier = null)`:
    - Returns `HallOfFameLeaderboardDto`:
      - Orders opted-in student profiles by `TotalXp` descending, then `LastXpEarnedAt` ascending, then `Id` ascending (`[DR-7]`).
      - Determines global rank and assigns each student to their `HallOfFameTier` (`HallOfFameLeague.GetTierForRank(globalRank)`).
      - Assigns 1-based tier-relative `Rank` (`tierRank` starting at `1` for every tier) to each entry so global rank is never exposed in the UI.
      - **When viewing from a Student's perspective (`!isLector || perspectiveUserId.HasValue`)**:
        - Determines `targetUserId = isLector && perspectiveUserId.HasValue ? perspectiveUserId.Value : currentUserId`.
        - Finds the target student's entry and index in the full ordered list.
        - Determines `activeTier = targetStudentEntry?.Tier ?? HallOfFameTier.Paper`.
        - Sets `CurrentUserRank = targetStudentEntry?.Rank` (tier-relative rank).
        - Filters `Entries` to only those in `activeTier` (starting at rank 1 with 🥇, 🥈, 🥉).
        - Populates `VisibleTiers` using `HallOfFameLeague.GetVisibleTierWindow(activeTier)` filtered to tiers with `StudentCount > 0` (`tierCounts.GetValueOrDefault(t, 0) > 0`), with `IsCurrentTier = (tier == activeTier)`.
        - If `targetIndex > 0`, populates `NextTargetStudent` from the immediately preceding entry in course order (`allEntries[targetIndex - 1]`), carrying their tier-relative `Rank`, `TierName`, and `TierIcon`, with `XpNeededToOvertake = (aboveEntry.Score - targetStudentEntry.Score) + 1`.
      - **When viewing in Teacher All-Levels Mode (`isLector && !perspectiveUserId.HasValue`)**:
        - Populates `AllTiers` with metadata and student counts for all 8 tiers (`Obsidian` down to `Paper`).
        - If `selectedTier.HasValue`, filters `Entries` to `selectedTier.Value` and sets `CurrentTier` and `VisibleTiers` around `selectedTier.Value`; if `selectedTier == null`, returns all ranked entries across all tiers (each with their tier-relative rank starting at 1) and defaults `CurrentTier` to `Obsidian`.
        - Always populates `StudentOptions` (for `isLector == true`) with the list of ranked students displaying their tier-relative rank (`#{{ student.rank }} {{ student.displayName }} ({{ student.tierIcon }} {{ student.tierName }} — {{ student.score }} XP)`), completely avoiding global ranks.
  - `GetClassGroupLeaderboardAsync(int courseId, int? periodId = null, int? currentUserId = null)` (`[AC-4]`, `[DR-13]`):
    - Loads all non-Lector student profiles in the course and period via `studentCourseProfileRepository.GetByCourseAndPeriodAsync(courseId, period.Id)` (so students who opted out of individual leaderboards via `ShowInLeaderBoard == false` still contribute to their class score).
    - For each `CourseClassGroup`, filters profiles with `p.ClassGroupId == group.Id` and invokes `group.CalculateClassScore(groupStudents, currentUserId)`.
    - Populates `ClassGroupLeaderboardEntryDto` with `ClassScore`, `TotalXp`, `TotalGreenTests`, `StudentCount`, `IsCurrentUserClass = currentUserContribution.HasValue`, and `CurrentUserContribution`.
    - Orders class groups by `ClassScore` descending, then `TotalGreenTests` descending, then `TotalXp` descending, and assigns 1-based `Rank`.

### DTOs (`Guts.Application/Dtos/Gamification/GamificationDtos.cs`)
- New Streak Reminder DTOs (`[US-8]`, `[AC-7]`):
  - `StreakReminderAssignmentDto`:
    - `int AssignmentId { get; set; }`
    - `string AssignmentDescription { get; set; }`
    - `string TopicDescription { get; set; }`
    - `string TopicCode { get; set; }`
    - `int GreenTestsCount { get; set; }`
    - `int TotalTestsCount { get; set; }`
    - `string WebUrl { get; set; }`
  - `StreakReminderEmailMessage`:
    - `User Recipient { get; set; }`
    - `string CourseName { get; set; }`
    - `int CourseId { get; set; }`
    - `int CurrentStreak { get; set; }`
    - `string? TargetStudentName { get; set; }`
    - `IReadOnlyList<StreakReminderAssignmentDto> RecommendedAssignments { get; set; }`

### DTOs (`Guts.Application/Dtos/Gamification/GamificationDtos.cs`)
- Updated `StudentBadgeDto`: adds `int XpReward` (and `Badge` metadata endpoint serializes `XpReward`).
- Updated `LeaderboardEntryDto`:
  - Adds `HallOfFameTier Tier { get; set; }`, `string TierName { get; set; }`, and `string TierIcon { get; set; }`.
- New DTOs:
  - `HallOfFameTierDto`: `HallOfFameTier Tier`, `int TierId => (int)Tier`, `string Name`, `string Icon`, `int MinRank`, `int? MaxRank`, `bool IsCurrentTier`, `int StudentCount`.
  - `HallOfFameTargetStudentDto`: `int UserId`, `string DisplayName`, `string Avatar`, `int Rank`, `int Score`, `int XpNeededToOvertake`, `string TierName`, `string TierIcon`.
  - `HallOfFameStudentOptionDto`: `int UserId`, `string DisplayName`, `int Rank`, `int Score`, `string TierName`, `string TierIcon`.
  - `HallOfFameLeaderboardDto`:
    - `HallOfFameTierDto CurrentTier`
    - `IReadOnlyList<HallOfFameTierDto> VisibleTiers`
    - `IReadOnlyList<HallOfFameTierDto> AllTiers`
    - `HallOfFameTargetStudentDto NextTargetStudent`
    - `int? CurrentUserRank`
    - `IReadOnlyList<LeaderboardEntryDto> Entries`
    - `IReadOnlyList<HallOfFameStudentOptionDto> StudentOptions`
- Updated `ClassGroupLeaderboardEntryDto` (`[AC-4]`, `[DR-13]`):
  - `int Rank`
  - `int ClassGroupId`
  - `string ClassGroupName`
  - `int StudentCount`
  - `int TotalGreenTests`
  - `int ClassScore` (replaces `AverageXp`)
  - `int TotalXp`
  - `bool IsCurrentUserClass`
  - `int? CurrentUserContribution`

---

## 4. Infrastructure Layer (`Guts.Infrastructure`)

### EF Core Configuration & Migrations
- **`StudentCourseProfileConfiguration` (`Guts.Infrastructure/EntityConfigurations/StudentCourseProfileConfiguration.cs`)**:
  - Map `BestHallOfFameRank` (`IsRequired(false)`) and `BestHallOfFameTier` (`IsRequired(false)`).
- **Migration Required?**: `Yes`
  - Migration name: `AddHallOfFameTiersAndBestRank` (adds nullable `BestHallOfFameRank` and `BestHallOfFameTier` integer columns to `StudentCourseProfiles`).
  - Migration name: `BackfillBadgeXpRewards` (data migration inserting missing `GamificationEvents` rows with `EventType = 9` / `CreatedAt = StudentBadges.EarnedAt` and updating `StudentCourseProfiles.TotalXp` and `LastXpEarnedAt`, with a reversible `Down` migration).
  - Migration name: `AddAuthenticCompletionTracking` (adds `CourseGamificationConfigs.RequireAuthenticCompletion` default `true`, `StudentCourseProfiles.NonAuthenticCompletionsCount` default `0`, and nullable `LastRetroactiveXpAdjustmentAmount` / `LastRetroactiveXpAdjustmentDate`).

### Repository Implementations (`Guts.Infrastructure/Repositories/StudentCourseProfileDbRepository.cs`)
- `IsUserLectorAsync(int userId)`:
  ```csharp
  return await (from ur in _context.UserRoles
                join r in _context.Roles on ur.RoleId equals r.Id
                where ur.UserId == userId && r.Name == Role.Constants.Lector
                select ur.UserId).AnyAsync();
  ```
- Exclude Lector accounts from `GetByCourseAndPeriodAsync`, `GetForLeaderboardByCourseAndPeriodAsync`, and `CountAssignmentCompletionsAsync` using a subquery on `_context.UserRoles` joined with `_context.Roles` where `r.Name == Role.Constants.Lector`.

---

## 5. API Layer (`Guts.Api`)

### Hosted Background Services (`Guts.Api/BackgroundServices/`)
- **`StreakReminderBackgroundService` (`StreakReminderBackgroundService.cs`)** (`[US-8]`, `[AC-7]`):
  - Inherits from `Microsoft.Extensions.Hosting.BackgroundService`.
  - Injected with `IServiceScopeFactory`, `ILogger<StreakReminderBackgroundService>`, and an optional `TimeProvider` (defaulting to `TimeProvider.System`).
  - Private schedule helper:
    ```csharp
    private static DateTime GetNextThursdayMiddayTrigger(DateTime fromUtc)
    ```
    - Calculates the next Thursday at `12:00:00 UTC`. If `fromUtc` is already past Thursday 12:00 UTC, targets Thursday of next week.
  - Periodic execution loop:
    - Calculates `delay = GetNextThursdayMiddayTrigger(now) - now` using `_timeProvider.GetUtcNow().UtcDateTime`.
    - Awaits `Task.Delay(delay, _timeProvider, stoppingToken)`.
    - Creates DI scope via `IServiceScopeFactory.CreateScope()`.
    - Resolves `IStreakReminderService` and executes `await streakReminderService.SendStreakRemindersAsync(_timeProvider.GetUtcNow().UtcDateTime, stoppingToken)`.
    - Logs errors without terminating the background worker loop.
  - Registered in `Guts.Api/Startup.cs`:
    `services.AddHostedService<StreakReminderBackgroundService>();`

### REST Endpoints (`Guts.Api/Controllers/GamificationController.cs`)
- `GET api/courses/{courseId}/gamification/profile`:
  - Accepts `[FromQuery] int? periodId = null, [FromQuery] int? perspectiveUserId = null`.
  - Invokes `gamificationService.GetStudentCourseProfileAsync(GetUserId(), courseId, periodId, IsLector(), IsLector() ? perspectiveUserId : null)`.
  - Returns `StudentGamificationProfileDto`.
- `GET api/courses/{courseId}/gamification/leaderboard/weekly`:
  - Accepts `[FromQuery] int? periodId = null, [FromQuery] int? perspectiveUserId = null`.
  - Resolves `int effectiveUserId = IsLector() && perspectiveUserId.HasValue ? perspectiveUserId.Value : GetUserId();`
  - Invokes `gamificationService.GetWeeklySprintLeaderboardAsync(courseId, effectiveUserId, periodId)`.
- `GET api/courses/{courseId}/gamification/leaderboard/hall-of-fame`:
  - Accepts `[FromQuery] int? periodId = null, [FromQuery] int? perspectiveUserId = null, [FromQuery] HallOfFameTier? tier = null`.
  - Invokes `gamificationService.GetHallOfFameLeaderboardAsync(courseId, GetUserId(), periodId, IsLector(), IsLector() ? perspectiveUserId : null, IsLector() ? tier : null)`.
  - Produces `HallOfFameLeaderboardDto`.
- `GET api/courses/{courseId}/gamification/leaderboard/classes`:
  - Accepts `[FromQuery] int? periodId = null, [FromQuery] int? perspectiveUserId = null`.
  - Resolves `int? effectiveUserId = IsLector() ? perspectiveUserId : GetUserId();`
  - Invokes `gamificationService.GetClassGroupLeaderboardAsync(courseId, periodId, effectiveUserId)`.
  - Produces `IReadOnlyList<ClassGroupLeaderboardEntryDto>`.
- `GET api/courses/{courseId}/gamification/authenticity/reclaim-preview` (`[Authorize(Roles = Role.Constants.Lector)]`):
  - Returns `RetroactiveAuthenticityReclaimPreviewDto` (`Applied = false`).
- `POST api/courses/{courseId}/gamification/authenticity/reclaim` (`[Authorize(Roles = Role.Constants.Lector)]`):
  - Applies retroactive XP reclamation and returns `RetroactiveAuthenticityReclaimPreviewDto` (`Applied = true`).
- `GET api/assignments/{assignmentId}/foruser/{userId}` and `/forteam/{teamId}`:
  - Populates `AssignmentDetailModel.Authenticity` when all tests are passing (diagnostic counts, required thresholds, elapsed minutes, LOC delta, `HasHighBaselinePassRate`, and `HasBulkProgressPacingViolation` populated only when `IsLector()` is true; `null` for students).
- `GET api/courses/{courseId}/chapters/{chapterCode}/users/{userId}/summary`:
  - Populates `AssignmentSummaryModel.IsAuthentic` (`null` when incomplete, `true` when authentic, `false` when non-authentic) for both teachers and students.

---

## 6. Frontend Layer (`Guts.Web/ClientApp`)

### Services & ViewModels (`src/app/services/gamification.service.ts`, `src/app/viewmodels/gamification.model.ts`)
- `gamification.model.ts`:
  - Add `HallOfFameTier` enum and interfaces `IHallOfFameTierModel`, `IHallOfFameTargetStudentModel`, `IHallOfFameStudentOptionModel`, `IHallOfFameLeaderboardModel`.
- `gamification.service.ts`:
  - `getProfile(courseId: number, periodId?: number, perspectiveUserId?: number): Observable<GetResult<IStudentGamificationProfileModel>>`
  - `getWeeklySprint(courseId: number, periodId?: number, perspectiveUserId?: number): Observable<GetResult<ILeaderboardEntryModel[]>>`
  - `getHallOfFame(courseId: number, periodId?: number, perspectiveUserId?: number, tier?: number): Observable<GetResult<IHallOfFameLeaderboardModel>>`

### Components (`src/app/components/course-gamification/`)
1. **`CourseGamificationComponent` (`course-gamification.component.ts` & `.html`)**:
   - **Teacher Overview vs. Student Perspective**:
     - When `!userProfile.isTeacher()`, loads student profile via `getProfile(courseId, periodId)` and renders `<app-course-gamification-hero>` (editable mode).
     - When `userProfile.isTeacher()`:
       - Default ("All Levels", `perspectiveUserId = null`): `profile` is `null`, hero card is hidden, and Badges tab shows badge catalogue with 0 earned badges.
       - Selected student (`perspectiveUserId != null`): loads that student's profile via `getProfile(courseId, periodId, perspectiveUserId)` and renders `<app-course-gamification-hero [profile]="profile" [readOnly]="true">`, updates Badges tab badge counter `Badges ({{ profile?.earnedBadges?.length || 0 }})`, and passes `[profile]="profile"` to `<app-course-gamification-badges>`.
   - **Teacher Student Perspective Selector**:
     - When `userProfile.isTeacher()`, renders a selector bar at the top of the Gamification page allowing the teacher to pick between `"All Levels (Teacher Overview)"` (`perspectiveUserId = null`) or any student from `studentOptions` (`perspectiveUserId = student.userId`).
     - Passes `[perspectiveUserId]="perspectiveUserId"` and `[isTeacher]="userProfile.isTeacher()"` to `<app-course-gamification-hall-of-fame>` and `<app-course-gamification-sprint>`.
2. **`CourseGamificationHallOfFameComponent` (`course-gamification-hall-of-fame.component.ts`, `.html`, `.scss`)**:
   - Inputs: `courseId`, `periodId`, `isTeacher`, `perspectiveUserId`, `isClassCompetitionEnabled`, `hasClasses`.
   - Output: `studentOptionsLoaded` (emits `IHallOfFameStudentOptionModel[]` to parent so the teacher student selector is populated).
   - **Conditional Class Column**: Only renders the `Class` header (`<th>Class</th>`) and student class group badge (`<td>`) when `isClassCompetitionEnabled && hasClasses` is `true`.
   - **Tier Progression Bar**:
     - Displays `visibleTiers` (filtered to tiers with `studentCount > 0`, showing up to 2 previous tiers, the current tier enlarged, and only the next tier to reach unless in the two lowest levels) with icons (`🌋`, `💎`, `👑`, `⚔️`, `🛡️`, `⚒️`, `🪵`, `📜`).
     - Active tier (`tier.isCurrentTier`) is rendered larger (`hall-of-fame-tier-current`: enlarged icon, bold title, no blur).
     - The neighbor tiers (`!tier.isCurrentTier`) are rendered smaller and slightly blurred (`hall-of-fame-tier-neighbor`: `filter: blur(1.2px); opacity: 0.65; transform: scale(0.88)`).
   - **Overtake Motivation Banner (`nextTargetStudent`)**:
     - Displays a motivational callout above the table when viewing from a student's perspective:
       - If `nextTargetStudent` exists: *"🎯 **Next Overtake Target:** Earn **{{ nextTargetStudent.xpNeededToOvertake }} XP** to surpass **{{ nextTargetStudent.displayName }}** (#{{ nextTargetStudent.rank }} in {{ nextTargetStudent.tierIcon }} {{ nextTargetStudent.tierName }}) and claim up to **+6 daily bonus XP** (+4 XP for 1, +6 XP for 2+)!"*
       - If `currentUserRank === 1`: *"🌋 **Apex Champion!** You hold Rank #1 in the Obsidian League!"*
   - **Teacher All-Levels Switcher**:
     - When `isTeacher && !perspectiveUserId`, renders tier filter pills for all 8 tiers (`allTiers`) plus an `"All Levels"` button so the teacher can inspect any individual tier or view all tiers at once.
3. **`CourseGamificationSprintComponent` (`course-gamification-sprint.component.ts` & `.html`)**:
   - Accepts `@Input() public isTeacher: boolean = false;`, `@Input() public perspectiveUserId?: number | null;`, `@Input() public isClassCompetitionEnabled: boolean = false;`, and `@Input() public hasClasses: boolean = false;`, and passes `perspectiveUserId` to `gamificationService.getWeeklySprint(courseId, periodId, perspectiveUserId)` so the selected student is highlighted (`isCurrentUser`) when a teacher views the Weekly Sprint from a student's perspective.
   - **Conditional Class Column**: Only renders the `Class` header (`<th>Class</th>`) and student class group badge (`<td>`) when `isClassCompetitionEnabled && hasClasses` is `true`.
   - Displays a motivational callout banner (`#weeklySprintGetOnBoardCallout`) when viewing from a student's perspective (`!isTeacher || !!perspectiveUserId`) and the student is not yet on the Weekly Sprint Leaderboard (`!isCurrentUserOnBoard`), triggering the student to earn XP to get on the board.
4. **`CourseGamificationHeroComponent` (`course-gamification-hero.component.ts` & `.html`)**:
   - Accepts `@Input() public readOnly: boolean = false;` and `@Input() public config: ICourseGamificationConfigModel | null = null;`.
   - Includes a compact info icon button (`#openXpInfoModalBtn`, visible in both editable and `readOnly` modes) that opens the `"How XP & Badges Work"` modal (`#xpInfoModal`) summarizing XP & badge reward rules and the **Authentic Completion Bonuses** explanation (`#xpInfoAuthenticSection`, without revealing numeric thresholds).
   - Displays a compact baseline tip (`#heroBaselineTip`) at the bottom of the Hero card when `config?.requireAuthenticCompletion !== false`, advising students to run all tests before starting an exercise.
   - When `readOnly` is `true`, the "Customize Profile" / settings button is hidden and `openSettings()` is disabled so teachers cannot alter a student's profile settings.
5. **`CourseGamificationBadgesComponent` (`course-gamification-badges.component.ts` & `.html`)**:
   - Displays all badge metadata from `GET /api/gamification/badges`, rendering a `+{{ badge.xpReward }} XP` reward pill on every badge card (both locked and unlocked).
6. **`CourseGamificationClassChampionshipComponent` (`course-gamification-class-championship.component.ts` & `.html`)**:
   - Accepts `@Input() public courseId: number = 0;`, `@Input() public periodId?: number;`, `@Input() public isTeacher: boolean = false;`, and `@Input() public perspectiveUserId?: number | null;`.
   - Calls `gamificationService.getClassLeaderboard(courseId, periodId, perspectiveUserId)`.
   - Displays a personal contribution callout banner when an entry has `isCurrentUserClass && currentUserContribution != null` showing the student's class name and their personal contribution in score points (`currentUserContribution` pts), without exposing internal bracket multipliers.
   - Highlights the student's class card (`isCurrentUserClass`) with a `"Your Class"` badge and displays only `Class Score` (`classScore pts`) and participating student count (`Average XP`, `Total XP`, and `Total Green Tests` are not displayed on the cards).
7. **`AssignmentSummaryComponent` (`src/app/components/assignmentsummary/assignmentsummary.component.ts` & `.html`)**:
   - Displays a `⚠️ Non-authentic` warning badge (`[data-testid="assignment-non-authentic-badge"]`) for both teachers and students when `model.isAuthentic === false` (without exposing numeric thresholds).
8. **`AssignmentDetailComponent` (`src/app/components/assignmentdetail/assignmentdetail.component.ts` & `.html`)**:
   - Displays teacher-only authenticity diagnostics when diagnostic fields are populated (`high baseline` when `hasHighBaselinePassRate === true`, `rapid bulk jump` when `hasBulkProgressPacingViolation === true`), while students only see high-level completion status.

---

## 7. Dependency Injection (`Guts.Bootstrapper`)

- `IStreakReminderService` / `StreakReminderService` automatically registered via standard convention (`RegisterTypesWhoseNameEndsWith("Service")` in `StartUpExtensions.cs`).
- `SprintLeaderboardJob` and `StreakReminderJob` are auto-discovered and registered via `services.AddScheduledJobs(Configuration)` in `Guts.Api/Startup.cs` (see `009-scheduled-jobs`).
- `IMailSender` / `MailSender` already registered in `StartUpExtensions.cs` with `ISmtpClient` and `webappbaseurl` configuration.

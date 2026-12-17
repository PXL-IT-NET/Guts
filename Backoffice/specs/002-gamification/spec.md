# Specification: Course Gamification

- **Feature ID**: `002-gamification`
- **Status**: `Implemented`
- **Created**: `2026-10-27`
- **Updated**: `2026-12-11`

---

## 1. Context & Problem Statement

To motivate consistent practice, early assignment completion, and collaboration in programming courses, GUTS provides an opt-in **Course Gamification** subsystem per course and academic period.

When enabled by a Lector for a course (`CourseGamificationConfig`), students earn Experience Points (**XP**), level up through programming ranks, maintain ISO-week coding streaks (`WeeklyStreak`), unlock achievements (`BadgeType`), and compete on individual and class-group leaderboards (**Weekly Sprint**, **Hall of Fame**, and **Class Championship**), while retaining privacy controls (opt-out of leaderboards or display a pseudonym/avatar).

To prevent demotivation among students with lower rankings on the **Hall of Fame Leaderboard**, the Hall of Fame is divided into **8 League Tiers** (**Obsidian**, **Diamond**, **Gold**, **Silver**, **Bronze**, **Iron**, **Wood**, and **Paper**). In the UI, rankings within every league tier **always start at 1** (awarding 🥇 gold, 🥈 silver, 🥉 bronze to the top 3 of that tier, followed by `#4`, `#5`, etc.), no matter the tier. Global rankings across the entire course are **never** displayed in the UI to students or teachers to avoid demotivating lower ranked students. Students only see the leaderboard slice for their own current tier, are visually guided by a 4-icon tier progression bar, and are actively incentivized to overtake the student directly above them (`+4 XP` for overtaking 1 student or `+6 XP` for overtaking multiple students on the same day, capped at `6 XP/day`), climb to higher tiers (`+5 XP` per newly reached tier), and defend their rank from week to week without being overtaken (`+5 XP` per defended ISO week and the `Rank Defender` badge after 3 defended weeks).

Teachers (`Lector`) are completely excluded from all rankings and do not have a personal Hero Summary card. Instead, teachers can view all Hall of Fame levels (teacher overview) or select a specific student to inspect that student's Hero Summary card, earned badges, and the leaderboards from that student's exact perspective.

---

## 2. User Stories & Actors

- **Actors**: `Student`, `Lector (Teacher)`, `Background Scheduler (Quartz.NET: SprintLeaderboardJob, StreakReminderJob; see 009-scheduled-jobs)`

- **US-1 (Configure Course Gamification & Class Groups)**: As a **Lector**, I want to toggle gamification and its individual sub-features (Weekly Streaks, Leaderboards, Class Competition, Team Synergy, Badges, Require Authentic Completion) per course, manage `CourseClassGroup` entities, and audit/reclaim non-authentic completion XP with a preview so I can tailor the experience and uphold hands-on learning integrity.
- **US-2 (Manage Student Profile & Privacy)**: As a **Student**, I want to customize my avatar, pseudonym, class group membership, and leaderboard visibility (`ShowInLeaderBoard`, `UsePseudonym`) so I can participate comfortably.
- **US-3 (Earn XP, Levels, Streaks, Badges, and Ranking Bonuses from Test Runs)**: As a **Student**, I want to automatically earn XP, level progression, weekly streak increments, badges, and Hall of Fame overtake (`+4 XP` for 1 student, `+6 XP` for 2+ students on the same day, capped at `6 XP/day`) and tier-promotion (`+5 XP`) bonuses when my IDE submits passing test runs (`TestRun`) that yield new XP for exercises and project components.
- **US-4 (Review Recent XP Gains)**: As a **Student**, I want to see a concise breakdown of XP events earned since my last visit to the gamification dashboard (`RecentXpGainDto`), where all passing test events are summarized into a single row (`"Made {count} test(s) green"`) while bonus events (including overtake, tier-up, and rank defense bonuses) are listed individually.
- **US-5 (Compete on Tiered Hall of Fame, View Leaderboards & Teacher Inspection of Student Perspective)**:
  - As a **Student**, I want to view the **Weekly Sprint Leaderboard**, the **Class Championship Leaderboard**, and **only my current league tier** of the **Hall of Fame Leaderboard** where rankings always start at #1 (with gold/silver/bronze medals for the top 3 in my tier and no demotivating global rank displayed), alongside a tier progression header (showing up to 2 previous tiers, my current tier enlarged, and only the next tier to reach unless in the two lowest levels, filtering out any tiers without students) and a motivational callout to overtake the student directly above me.
  - As a **Lector (Teacher)**, I want to be excluded from all rankings and not have a personal Hero Summary card; instead, I want to browse **all Hall of Fame levels** (teacher overview) with tier-relative ranks (no global ranks) AND **select a student** to inspect the **Hero Summary card** and **earned badges** of that student and see the **leaderboards** (Weekly Sprint and Hall of Fame tier) from that student's perspective (in read-only mode).
- **US-6 (Automated Weekly Sprint Badge Awarding & Hall of Fame Rank Defense Evaluation)**: As the **Background Scheduler**, I want to evaluate the previous ISO week's Sprint Leaderboard every Monday at `00:01 Europe/Brussels` (using a Friday `23:59:59 UTC` cutoff) to award top-5 sprint badges (`SprintGold` through `SprintTop5`, each granting its difficulty-tiered badge XP on first unlock), after evaluating the Hall of Fame Leaderboard at the end of the completed week to award a `+5 XP` **Weekly Rank Defense** bonus (`HallOfFameRankDefended`) and the `RankDefender` badge (after 3 defended weeks) to active students who held their `BestHallOfFameRank` without being overtaken.
- **US-7 (Weekly Streak Loss & All-Tests-Passed Protection)**: As a **Student**, I want my weekly coding streak (`CurrentStreak`) to be lost if I earn no XP in the last ISO week, **except** when I have already passed all currently available tests in the course, in which case my streak is kept so I am not penalized for having no remaining tests to solve.
- **US-8 (Thursday Midday Streak Reminder Notification & Throttled Queue)**:
  - As a **Student** with an active streak (`CurrentStreak > 0`), I want to receive an encouraging and supportive reminder email every Thursday around midday if I haven't earned any XP yet in the current week, highlighting my current streak, my next Hall of Fame target to beat, and smart assignment suggestions (focusing on exercises I've started but not yet completed), so that I am motivated to practice and keep my streak alive before the week ends.
  - As the **Background Scheduler**, I want to periodically check courses with gamification and streaks enabled every Thursday around midday, queue personalized reminder emails for eligible students who still have incomplete tests in the course, and dispatch them through `IMailSender` using a throttled queue to prevent SMTP servers from classifying the emails as spam.
- **US-9 (Authentic Assignment & Chapter Completion & Teacher Auditing)**:
  - As a **Student**, I want to earn `"Authentic completion bonus"` (`+50 XP`), Quick Top-10 Bonus (`+20–50 XP`), and `"Authentic chapter bonus"` (`+100 XP`) when I genuinely work through exercises iteratively over time, see clear guidance on the Gamification page (without exposing exact numeric thresholds), see my completion bonus status on Assignment Detail, and be notified if a Lector audit adjusts my XP.
  - As a **Lector (Teacher)**, I want non-authentic one-shot completions to be withheld from completion XP bonuses, spot students with non-authentic completions via a teacher-only leaderboard badge and diagnostic Assignment Detail indicator, and preview/apply retroactive XP reclamation in Teacher Controls.

---

## 3. Functional Requirements & Acceptance Criteria

### AC-1: Course Configuration & Feature Toggles
- **Given** a course (`CourseId > 0`)
- **When** the course gamification configuration is requested and none exists yet
- **Then** a default `CourseGamificationConfig` is created with `IsGamificationEnabled = false` and all sub-toggles (`IsWeeklyStreakEnabled`, `IsLeaderboardEnabled`, `IsClassCompetitionEnabled`, `IsTeamSynergyEnabled`, `IsBadgesEnabled`, `RequireAuthenticCompletion`) set to `true`.
- **When** a Lector updates the configuration
- **Then** the feature flags are persisted and govern subsequent test-run processing and leaderboard visibility.

### AC-2: Processing Test Runs for XP, Streaks, Completion Bonuses & Ranking Bonuses (Students Only)
- **Given** a newly registered `TestRun` with at least one passing `TestResult` in a course where `IsGamificationEnabled == true`
- **When** `GamificationService.ProcessTestRunAsync` executes:
  - **If** the user who submitted the `TestRun` is a teacher (`Lector` role), processing exits immediately without creating a `StudentCourseProfile` or awarding XP, so teachers are never included in gamification rankings or completion counts.
  - **If** the user is a student (`Student` role), **Then**:
    1. **First-time Passing Test (`+10 XP`)**: For each passing `TestId` not previously recorded as a `PassedTest` event on the student's `StudentCourseProfile`, `10 XP` is awarded.
    2. **Weekly Streak Update**: If `IsWeeklyStreakEnabled == true`, the student's `WeeklyStreak` is updated for the ISO year/week of `testRun.CreateDateTime`.
    3. **Authentic Assignment Completion Bonus (`+50 XP` + Speed Bonus & Reset-and-Redo Upgrade)**: If the student has now passed **all** tests of the `Assignment`:
       - **First completion** (no prior `AssignmentCompleted` event):
         - When `config.RequireAuthenticCompletion == true`, authenticity is evaluated via `AssignmentAuthenticityPolicy` (`AC-9`, `DR-14`).
         - If **authentic** (or `RequireAuthenticCompletion == false`), `50 XP` is awarded (`AssignmentCompleted`, `"Authentic completion bonus"`). Additionally, based on `previousCompletionsCount` of **authentic** (`XpEarned > 0`) completions in the same course and period:
           - 1st completion (`0` previous): `+50 XP`
           - 2nd completion (`1` previous): `+40 XP`
           - 3rd completion (`2` previous): `+30 XP`
           - 4th–10th completion (`3..9` previous): `+20 XP`
           - 11th+ completion: `+0 XP`
           If a quick bonus (`> 0 XP`) is awarded, an `AssignmentCompletedQuickly` event is logged and the `SpeedDemon` badge is awarded (if badges are enabled).
         - If **non-authentic**, `AssignmentCompleted` is recorded with `XpEarned = 0` (incrementing `NonAuthenticCompletionsCount`), no `AssignmentCompletedQuickly` XP/event is awarded (and no Top-10 speed slot is consumed), while badges (`FirstVictory`, `HighFive`, `SpeedDemon` when in top-10 slot) are still awarded if `IsBadgesEnabled == true`.
       - **Subsequent redo after a non-authentic completion** (`AssignmentCompleted` exists with `XpEarned == 0`):
         - If `EvaluateForAssignmentCompletionAsync` now returns `IsAuthentic == true` (or `RequireAuthenticCompletion == false`), the `AssignmentCompleted` event is upgraded to `50 XP` (at the redo completion timestamp, decrementing `NonAuthenticCompletionsCount`), `WeeklyStreak` is updated if `IsWeeklyStreakEnabled == true`, and the Top-10 Quick Completion Bonus (`AssignmentCompletedQuickly`) is evaluated against current authentic completions without duplicating `PassedTest` XP.
    4. **Authentic Chapter / Topic Completion Bonus (`+100 XP`)**: If the student has now passed **all** tests across **all** assignments in the `Topic`:
       - When `config.RequireAuthenticCompletion == true`, the chapter is **authentic** if and only if **all** assignments in that topic that contain tests were completed authentically (`HasCompletedAssignmentAuthentically`).
       - If no `ChapterCompleted` event exists yet: awards `100 XP` (`ChapterCompleted`, `"Authentic chapter bonus"`) when authentic (or `0 XP` when non-authentic), and awards `CleanSweep` if `IsBadgesEnabled == true`.
       - If a `0-XP` `ChapterCompleted` event already exists and the chapter is now authentic, `ChapterCompleted` is upgraded to `100 XP`.
    5. **Team Synergy Bonus (`+30 XP`)**: If `IsTeamSynergyEnabled == true` and the student belongs to a `ProjectTeam` for the project topic where:
       - Every team member has passed at least one test of the component (`Overlaps`), AND
       - The union of passing tests across all team members covers 100% of the component's tests (`IsSubsetOf`),
       then every team member who has not yet received `TeamSynergy` for that component is awarded `+30 XP` and the `TeamPowerhouse` badge.
    6. **Hall of Fame Overtake Bonus (`+4 XP` for 1 student, `+6 XP` for 2+ students, max `6 XP/day`) & Tier Promotion Bonus (`+5 XP` per newly reached tier)**:
       - If `IsLeaderboardEnabled == true`, the student's profile is opted in (`ShowInLeaderBoard == true`), and the student earned new XP during steps 1–5:
       - The Hall of Fame ranking of opted-in students for `(courseId, periodId)` is evaluated before and after the student's XP gain from steps 1–5 (using the tie-breaking rule in `DR-7`).
       - **Overtake Bonus (`+4 XP` / `+6 XP`, daily cap of `6 XP` per UTC calendar day)**:
         - For each rank position `r` the student improves beyond their previously recorded best Hall of Fame rank (`BestHallOfFameRank`, initialized to their rank prior to the overtake among currently ranked students), a `GamificationEvent` (`GamificationEventType.HallOfFameOvertake`, `TargetId = r`) is recorded and `BestHallOfFameRank` is updated to `newRank`.
         - Within the same UTC calendar day (`timestamp.Date`), the **1st** newly surpassed rank awards `+4 XP`, the **2nd** newly surpassed rank (in the same test run or a subsequent test run on that same UTC day) awards `+2 XP` (topping up to the `6 XP` daily maximum for overtaking multiple students), and the **3rd and subsequent** newly surpassed ranks on the same UTC day award `0 XP`.
       - **Tier Promotion Bonus (`+5 XP`)**: If the student's new Hall of Fame rank places them in a higher Hall of Fame League Tier (`HallOfFameTier`) than their best previously achieved tier (`BestHallOfFameTier`), the student is awarded `+5 XP` for each newly reached tier (`GamificationEventType.HallOfFameTierUp`, `TargetId = (int)tier`).
       - Awarding Overtake and Tier Promotion XP updates the student's `TotalXp` at the end of the test run without triggering recursive secondary overtake evaluations.
       - Note: Any badge unlocked during steps 1–5 (when `IsBadgesEnabled == true`) also awards its one-time difficulty-tiered `BadgeEarned` XP (`20–100 XP`, stacking on top of action bonuses) before step 6 evaluates Hall of Fame overtake/tier-up progression.

### AC-3: Badge Unlock Conditions & Difficulty-Tiered XP Rewards
- **Given** `IsBadgesEnabled == true` for the course
- **When** a qualifying action occurs for a badge the student does not already own
- **Then** a `StudentBadge` is added once per `BadgeType`, **and** a one-time `GamificationEvent` (`GamificationEventType.BadgeEarned`, `TargetId = badge.Value`, `XpEarned = badge.XpReward`) is recorded and added to `TotalXp` (advancing `LastXpEarnedAt` only when `timestamp` is newer than the current `LastXpEarnedAt`). Badge XP stacks on top of existing repeatable action bonuses (`PassedTest`, `AssignmentCompleted`, `AssignmentCompletedQuickly`, `ChapterCompleted`, `TeamSynergy`, `HallOfFameRankDefended`), counts toward Levels, Hall of Fame, Class Championship, and Weekly Sprint, and is awarded cumulatively for each newly unlocked Weekly Sprint badge with no cap:
  - `FirstSpark` (`1`, `"First Spark"`, `🌱`, **`+20 XP`**): First passing test in the course.
  - `QuarterCentury` (`19`, `"Quarter Century"`, `🎯`, **`+40 XP`**): Reached $\ge 25$ unique `PassedTest` events in the course.
  - `HalfCentury` (`20`, `"Half Century"`, `🏅`, **`+40 XP`**): Reached $\ge 50$ unique `PassedTest` events in the course.
  - `CenturyClub` (`8`, `"Century Club"`, `💯`, **`+60 XP`**): Reached $\ge 100$ unique `PassedTest` events in the course.
  - `FirstVictory` (`21`, `"First Victory"`, `🏁`, **`+20 XP`**): Completed 100% of all tests in a first assignment ($\ge 1$ `AssignmentCompleted` event in the course).
  - `HighFive` (`22`, `"High Five"`, `🖐️`, **`+60 XP`**): Completed 100% of all tests in 5 assignments ($\ge 5$ `AssignmentCompleted` events in the course).
  - `SpeedDemon` (`2`, `"Speed Demon"`, `⚡`, **`+60 XP`**): Top-10 fastest completion of all tests in an assignment.
  - `CleanSweep` (`4`, `"Clean Sweep"`, `🧹`, **`+60 XP`**): Passed 100% of tests across all assignments in a chapter/topic.
  - `NightOwl` (`5`, `"Night Owl"`, `🦉`, **`+20 XP`**): Passing test submitted between `00:00` and `04:59` (`Hour >= 0 && Hour < 5`) in `Europe/Brussels` local time.
  - `EarlyBird` (`6`, `"Early Bird"`, `🌅`, **`+20 XP`**): Passing test submitted between `05:00` and `07:59` (`Hour >= 5 && Hour < 8`) in `Europe/Brussels` local time.
  - `WeekendWarrior` (`7`, `"Weekend Warrior"`, `⚔️`, **`+20 XP`**): Passing test submitted on `Saturday` or `Sunday` in `Europe/Brussels` local time.
  - `WarmingUp` (`17`, `"Warming Up"`, `🕯️`, **`+40 XP`**): Reached a `CurrentStreak` of $\ge 2$ consecutive ISO weeks.
  - `OnFire` (`9`, `"On Fire"`, `🔥`, **`+60 XP`**): Reached a `CurrentStreak` of $\ge 4$ consecutive ISO weeks.
  - `Unstoppable` (`18`, `"Unstoppable"`, `☄️`, **`+80 XP`**): Reached a `CurrentStreak` of $\ge 6$ consecutive ISO weeks.
  - `IronWill` (`10`, `"Iron Will"`, `🛡️`, **`+100 XP`**): Reached a `CurrentStreak` of $\ge 8$ consecutive ISO weeks.
  - `TeamPowerhouse` (`12`, `"Team Powerhouse"`, `🤝`, **`+40 XP`**): Earned the Team Synergy bonus on a project component.
  - `SprintGold` (`11`, `"Sprint Gold"`, `🥇`, **`+100 XP`**), `SprintSilver` (`13`, `"Sprint Silver"`, `🥈`, **`+80 XP`**), `SprintBronze` (`14`, `"Sprint Bronze"`, `🥉`, **`+60 XP`**), `SprintTop4` (`15`, `"Sprint Top 4"`, `🎖️`, **`+40 XP`**), `SprintTop5` (`16`, `"Sprint Top 5"`, `⭐`, **`+40 XP`**): Cumulative top-5 placement on the Weekly Sprint Leaderboard as of Friday `23:59:59 UTC` (e.g., Rank #1 earns Gold, Silver, Bronze, Top4, and Top5 if not already earned, granting the XP for each newly unlocked badge; ties with #1 on both `Score` and `GreenTestsCount` also earn `SprintGold`).
  - `RankDefender` (`23`, `"Rank Defender"`, `🏰`, **`+80 XP`**): Defended Hall of Fame rank without being overtaken in $\ge 3$ ISO weeks ($\ge 3$ `HallOfFameRankDefended` events in the course).
- **And** in the **Achievement Badges** tab UI, every badge card (both locked and unlocked) displays its `+XX XP` reward pill.

### AC-4: Leaderboards, Hall of Fame Tiers, Teacher Exclusion & Student Perspective
- **Given** opted-in student profiles (`ShowInLeaderBoard == true`, excluding any user with the `Lector` role) for a `(courseId, periodId)`
- **When** a leaderboard is requested:
  - **Teacher Exclusion**: Users with the `Lector` role are excluded from all rankings (**Weekly Sprint**, **Hall of Fame**, and **Class Championship**).
  - **Weekly Sprint (`leaderboard/weekly`)**: Ranks students who have earned XP (`Score > 0`) between Monday `00:00` of the current ISO week and now by `Score` descending, tie-breaking by weekly `PassedTest` count (`GreenTestsCount`). Students with `0 XP` for the current week are excluded from the Weekly Sprint Leaderboard. In the UI, the `Class` column (`classGroupName`) is only displayed when `IsClassCompetitionEnabled == true` and at least one class group (`CourseClassGroup`) exists for the course (`hasClasses`). When a student (or a Lector viewing a selected student's perspective) is not on the Weekly Sprint Leaderboard, a callout banner triggers the student to earn XP to get on the board. If a Lector passes a `perspectiveUserId` query parameter, `IsCurrentUser` highlights that selected student. Returns empty if `IsGamificationEnabled`, `IsWeeklyStreakEnabled`, or `IsLeaderboardEnabled` is `false`.
  - **Hall of Fame (`leaderboard/hall-of-fame`)**:
    - Ranks opted-in students by all-time `TotalXp` descending.
    - **Tie-Breaking Rule**: When two or more students have equal `TotalXp`, the student who reached that XP level **first** (earliest timestamp of their most recent XP-earning `GamificationEvent`, or earliest `Id` if `TotalXp == 0`) is ranked higher.
    - Assigns each student to one of the **8 Hall of Fame League Tiers** based on their global standing (see `DR-7`).
    - **Tier-Relative Ranks (Starts at 1, No Global Rank Displayed)**: In the UI and returned entries, ranking in a league tier **always starts at 1** (`🥇 1`, `🥈 2`, `🥉 3`, `#4`, ...) for every tier. Global ranks across the whole course are **never** displayed in the UI for students or teachers to avoid demotivating students in lower tiers.
    - **Conditional Class Column**: In the Hall of Fame leaderboard table, the `Class` column (`classGroupName`) is only displayed when `IsClassCompetitionEnabled == true` and at least one class group (`CourseClassGroup`) has been configured for the course (`hasClasses`).
    - **Student View (or Lector with a selected student `perspectiveUserId`)**: Returns only the leaderboard entries belonging to the target student's current Hall of Fame tier (if opted out or unranked, defaults to the lowest active tier / `Paper`), along with:
      - `CurrentTier`: metadata (tier enum/id, name, icon) of the displayed tier. Note: Tier position/rank ranges (e.g., `(#1–#15)`) must **not** be displayed in the UI (e.g., display `"Obsidian League"` rather than `"Obsidian League (#1–#15)"`).
      - `CurrentUserRank`: the student's 1-based relative rank within their tier (`1` for the top student in their tier).
      - `VisibleTiers`: the tier progression window around the student's current tier, showing only the next tier to reach (normally `[PreviousTier2, PreviousTier1, CurrentTier, NextTier1]`; clamped at the boundaries: `[Paper, Wood, Iron, Bronze]` when at `Paper`, `Wood`, or `Iron` so only the two lowest levels `Paper` and `Wood` include two or more next levels, and `[Silver, Gold, Diamond, Obsidian]` when at `Diamond` or `Obsidian`), and **filtered to only include tiers that have actual students (`StudentCount > 0`)**, flagging which tier is active so the UI renders the current tier icon larger and the neighbor icons smaller and slightly blurred.
      - `NextTargetStudent`: information about the student immediately above the target student in overall course order (even if that student is at the bottom of the next tier above), with `Rank` expressing their relative rank within their own tier (e.g., `#15 in 🌋 Obsidian`), including their `DisplayName`, `Avatar`, `Score`, and `XpNeededToOvertake` (`(targetScore - currentScore) + 1`, or `1` when tied on XP), to trigger and motivate the student to overtake them.
    - **Lector (Teacher) Overview & Student Perspective Selector**:
      - Teachers do **not** have a personal Hero Summary card.
      - At the top of the Gamification page, teachers see a **"Student Perspective" selector** allowing them to choose between:
        1. **View All Levels (Default Teacher Mode / No Student Selected)**:
           - Browse and switch between all 8 Hall of Fame tiers (or view all ranked students across all tiers), with each tier displaying tier-relative ranks (starting at 1) without global ranks.
           - Personal Hero Summary card is hidden.
           - The Badges tab displays the general badge catalogue without earned highlights.
        2. **Select a Specific Student**:
           - **Hero Summary Card**: Displays the selected student's Hero Summary card (`app-course-gamification-hero`) showing their level, level title, total XP, streak progress, green tests count, avatar, and pseudonym/name in **read-only mode** (profile customization / settings button is hidden).
           - **Badges**: The Badges tab (`app-course-gamification-badges`) displays that student's earned badges with their unlock dates, and the tab label indicates their earned count (`Badges ({count})`).
           - **Leaderboards**:
             - **Hall of Fame**: Displays only the league tier slice of the selected student with tier-relative ranks (starting at 1), the 4-icon progression header centered on their tier, and the overtake target callout relative to them.
             - **Weekly Sprint**: Highlights the selected student (`IsCurrentUser == true`) and reflects their weekly sprint status (or callout banner if not on the board).
      - `StudentOptions`: populates the teacher dropdown with ranked students showing their tier-relative rank and tier (e.g., `#1 Alice (💎 Diamond — 180 XP)`), completely avoiding global ranks.
    - Returns empty if `IsGamificationEnabled` or `IsLeaderboardEnabled` is `false`.
  - **Class Championship (`leaderboard/classes`)**:
    - Aggregates **all** student profiles (excluding Lectors, and including students who opted out of individual leaderboards via `ShowInLeaderBoard == false` so privacy-conscious students can still contribute to their class) per `CourseClassGroup`.
    - Ranks class groups by **Class Score (`ClassScore`)** descending, tie-breaking by `TotalGreenTests` descending, then `TotalXp` descending (see `DR-13`).
    - **Strictly Positive Class Score Formula**: Within each `CourseClassGroup`, enrolled students are ordered by `TotalXp` descending, then `LastXpEarnedAt` ascending, then `Id` ascending. Each student at 1-based within-class rank $k$ contributes:
      $$\text{StudentContribution}_k = 5 + \text{Round}(\text{TotalXp}_k \times w_k)$$
      where $+5$ is the flat join bonus and $w_k$ is the stepped squad bracket weight (`Ranks 1–5: 1.00`, `Ranks 6–10: 0.60`, `Ranks 11–15: 0.30`, `Ranks 16+: 0.15`). `ClassScore` is the sum of integer `StudentContribution` values across all students in the class (`0` if empty).
    - **Student / Teacher Perspective Highlight & Personal Contribution**: When viewed by a student (or by a Lector inspecting a selected student via `perspectiveUserId`), the student's own class group entry has `IsCurrentUserClass = true` and `CurrentUserContribution` set to their personal integer score contribution (`5 + Round(TotalXp * w_k)`). In the UI, the student's class card is highlighted, a callout banner displays their personal contribution in score points without exposing internal bracket weights, and only `ClassScore` (`pts`) and `StudentCount` are displayed on the class cards (`AverageXp`, `TotalXp`, and `TotalGreenTests` are not displayed on the cards).
    - Returns empty if `IsGamificationEnabled` or `IsClassCompetitionEnabled` is `false`.
- **And** for each student entry, `DisplayName` uses `Pseudonym` when `UsePseudonym == true` (or when full name is blank), and `"FirstName LastName"` otherwise. (For Lectors populating the Student Selector, students are listed so the teacher can easily select any ranked student).

### AC-5: Profile Visit Tracking & Recent XP Gains
- **Given** a student viewing their gamification profile (`GET /api/courses/{courseId}/gamification/profile`)
- **When** the profile is loaded
- **Then** `RecentGains` summarizes all `GamificationEvent` items with `CreatedAt > LastLeaderboardVisitDate` (or all events on first visit):
  - All `GamificationEventType.PassedTest` events in the window are aggregated into a **single** `RecentXpEventDto` with:
    - `Description`: `"Made 1 test green"` when 1 test was passed, or `"Made {count} tests green"` when multiple tests were passed.
    - `XpEarned`: sum of `XpEarned` across all recent `PassedTest` events (e.g., `100` for 10 passed tests).
    - `CreatedAt`: the latest `CreatedAt` timestamp among the aggregated `PassedTest` events.
  - All `GamificationEventType.HallOfFameOvertake` events in the window are summarized into a single `RecentXpEventDto` (`"Overtake bonus (surpassed {count} student(s) in Hall of Fame)"`, where `count` is the total number of `HallOfFameOvertake` events in the window and `XpEarned` is their summed XP) whenever their summed `XpEarned > 0`, `GamificationEventType.HallOfFameTierUp` events are listed as `"Hall of Fame level up bonus ({TierName})"`, `GamificationEventType.HallOfFameRankDefended` events are listed as `"Hall of Fame rank defense bonus"`, and `GamificationEventType.BadgeEarned` events are listed individually as `"Earned badge: {BadgeName}"`.
  - All other non-`PassedTest` positive-XP bonus events (`XpEarned > 0` on `AssignmentCompleted` as `"Authentic completion bonus"`, `AssignmentCompletedQuickly`, `ChapterCompleted` as `"Authentic chapter bonus"`, `TeamSynergy`) remain individual `RecentXpEventDto` items. Zero-XP (`XpEarned == 0`) non-authentic completion events are excluded from `RecentGains`.
  - If `profile.HasPendingRetroactiveXpAdjustment()` is `true` prior to recording the current visit, `RetroactiveXpAdjustment` (`XpReclaimed`, `AdjustedAt`) is populated on `StudentGamificationProfileDto` so the Hero card displays a one-time notice banner until that visit is recorded.
  - The resulting `RecentGains.Events` list is ordered by `CreatedAt` descending.
- **And** `LastLeaderboardVisitDate` is updated to `DateTime.UtcNow` if more than 10 minutes have elapsed since the previous recorded visit (unless the request is made during user impersonation, in which case `LastLeaderboardVisitDate` is not updated).
- **And** when a profile is requested with `perspectiveUserId` (`GET /api/courses/{courseId}/gamification/profile?perspectiveUserId={studentUserId}`):
  - If requested by a teacher (`Lector` role): returns the specified student's `StudentGamificationProfileDto` (including `TotalXp`, `Level`, `LevelTitle`, `CurrentWeeklyStreak`, `TotalGreenTests`, and `EarnedBadges`) for read-only inspection, and does **not** update `LastLeaderboardVisitDate` (preserving the student's recent gains window).
  - If requested by a student (`Student` role): `perspectiveUserId` is ignored and the authenticated student's own profile is returned.

### AC-6: Weekly Streak Loss & All-Tests-Passed Protection
- **Given** a student with an active `WeeklyStreak` (`CurrentStreak > 0`) in a course where `IsGamificationEnabled == true` and `IsWeeklyStreakEnabled == true`
- **When** the previous ISO week has elapsed and the student earned `0 XP` during that week:
  - **If** the student has **not** yet passed all available tests in the course (across all topics/assignments in the active period, or when no tests exist yet), **Then** the student loses their weekly streak (`CurrentStreak` is reset to `0`, while `BestStreak` is preserved).
  - **If** the student has already passed **all** available tests in the course (and the course has at least 1 test), **Then** the student's `CurrentStreak` is kept (preserved without resetting) so they can continue their streak once new tests are provisioned.

### AC-7: Thursday Streak Reminder Notifications & Throttled Queue
- **Given** active courses in the current academic period where `IsGamificationEnabled == true` and `IsWeeklyStreakEnabled == true`
- **When** the scheduled Quartz.NET execution (`StreakReminderJob`; see `009-scheduled-jobs`) occurs each **Thursday around midday** (`12:00 Europe/Brussels`):
  - **Eligibility Filter**: Evaluates each student profile (`StudentCourseProfile`) in the course. A student is eligible to receive a streak reminder email **if and only if**:
    1. The user has the `Student` role (lectors are strictly excluded).
    2. The student has an active streak (`CurrentStreak > 0`).
    3. The student has earned `0 XP` in the current ISO week (from Monday `00:00:00 UTC` up to the execution time).
    4. The student has **not** completed 100% of all currently available tests in the course (i.e. course has tests and student has at least one unpassed test remaining; students who have passed all tests are protected under `AC-6` and do not receive reminders).
- **Then** for each eligible student, a personalized reminder email is prepared and enqueued:
  - **Subject**: `Keep your momentum going in {CourseName}!` (Encouraging and supportive).
  - **Greeting**: Personalized with student's first name (`user.FirstName`), falling back to `Pseudonym` (or `"Student"` if both are empty).
  - **Streak Highlight**: Reminds the student of their current streak (e.g., `"You're currently on a {CurrentStreak}-week coding streak! Don't lose your momentum — earn XP before Sunday 23:59 UTC to keep it going."`).
  - **Next Target to Beat**: If the student is opted into the leaderboard (`ShowInLeaderBoard == true`) and has a target student immediately above them in the course Hall of Fame (`NextTargetStudent != null`), highlights that student (e.g., `"You're close to overtaking {TargetStudentName} in the Hall of Fame! Passing a few more tests could boost your standing."`). If the student is #1 (Apex Champion) or opted out, this section is omitted.
  - **Smart Assignment Recommendations**: Recommends up to 2 specific assignments to help the student earn XP quickly:
    1. **In-Progress Assignments**: Assignments where the student has passed at least 1 test but has remaining unpassed tests, ordered by assignment sequence.
    2. **Untouched Fallbacks**: If fewer than 2 in-progress assignments exist, recommends the earliest unattempted assignment(s) in the course (0 passing tests).
    3. Each recommended assignment includes its title and a direct link to the assignment in the GUTS web application.
  - **Language**: English (matching existing GUTS email templates).
- **And** the emails are dispatched using an asynchronous background queue via `IMailSender`:
  - **Idempotent Delivery Tracking (`MessageTracker`)**: Each reminder is tracked in `MessageTracker` with `EntityType = "StreakReminder:{year}-W{weekNumber:D2}"`, `EntityId = course.Id`, and `Email = student.Email` (see `009-scheduled-jobs`), preventing duplicate emails on retries or manual triggers and allowing up to 3 attempts for failed sends.
  - **Throttling / Anti-Spam Rate Limiting**: The queue dispatches emails sequentially with an enforced throttle delay (e.g. 1 second between consecutive emails) to ensure the SMTP server does not flag or throttle the messages as bulk spam.
  - **Resilience**: An exception when sending an email to a single recipient is logged via `ILogger`, recorded on its `MessageTracker` (`Status = Failed`, `RetryCount++`), and does not terminate the background processing for the remaining queue items.

### AC-8: Weekly Hall of Fame Rank Defense Bonus & Badge
- **Given** a course where `IsGamificationEnabled == true` and `IsLeaderboardEnabled == true` when `AwardWeeklySprintBadgesAsync(year, weekNumber)` executes on Monday at `00:01 Europe/Brussels` (via `SprintLeaderboardJob`; see `009-scheduled-jobs`) for the completed ISO week `(year, weekNumber)`
- **When** the Hall of Fame ranking of opted-in students (`ShowInLeaderBoard == true`, excluding Lectors) with `TotalXp > 0` is evaluated at the end of the completed week (`sundayEndOfWeek = startOfWeek.AddDays(7).AddSeconds(-1)`):
  - A ranked student at 1-based global rank `currentRank` (out of `totalRankedStudents` opted-in students with `TotalXp > 0`) is eligible for the Weekly Rank Defense bonus if and only if:
    1. `BestHallOfFameRank.HasValue && currentRank <= BestHallOfFameRank.Value` (the student held or improved their personal best rank and finished the week without being overtaken below their best rank).
    2. `currentRank == 1 || currentRank < totalRankedStudents` (the student is either Rank #1 overall or has at least one ranked student behind them).
    3. The student was active during the completed ISO week (earned `> 0 XP` between `startOfWeek` and `sundayEndOfWeek`) **OR** has already passed 100% of all currently available tests in the course (with at least 1 test in the course).
    4. The student has not yet received `GamificationEventType.HallOfFameRankDefended` for `TargetId = year * 100 + weekNumber`.
- **Then** the student is awarded `+5 XP` (`GamificationEventType.HallOfFameRankDefended`, `TargetId = year * 100 + weekNumber`, `CreatedAt = sundayEndOfWeek`), and if `IsBadgesEnabled == true` and the student has now accumulated $\ge 3$ `HallOfFameRankDefended` events in the course, the `RankDefender` (`23`, `"Rank Defender"`, `🏰`, `+80 XP`) badge is awarded.
- **Note (Monday Job Evaluation Order)**: In `AwardWeeklySprintBadgesAsync`, Weekly Hall of Fame Rank Defense is evaluated **before** awarding Weekly Sprint badges for the completed week so that Sprint badge XP (`Friday 23:59:59 UTC`) does not retroactively push another student below their `BestHallOfFameRank`.

---

## 4. Domain Rules & Invariants

- **DR-1 (Level Formula & Titles)**:
  $$\text{Level} = \lfloor \sqrt{\text{TotalXp} / 25.0} \rfloor + 1$$
  Titles map from Level 1 (`"Byte Novice"`), 2 (`"Syntax Scout"`), 3 (`"Logic Apprentice"`), 4 (`"Code Crafter"`), 5 (`"Algorithm Ace"`), 6 (`"Refactor Ranger"`), 7 (`"System Architect"`), 8 (`"Bug Whisperer"`), 9 (`"Full-Stack Guru"`), to Level 10+ (`"Code Titan"`).
- **DR-2 (Idempotent XP & Badges)**: Each `(GamificationEventType, TargetId)` combination and each `BadgeType` (together with its `BadgeEarned` XP event, `TargetId = badge.Value`) can be awarded **at most once** per `StudentCourseProfile`.
  - When `AwardBadge` grants XP, `LastXpEarnedAt` is updated only if `!LastXpEarnedAt.HasValue || timestamp > LastXpEarnedAt.Value` so Friday-timestamped sprint badges never move `LastXpEarnedAt` backward behind a later weekend event.
- **DR-3 (`WeeklyStreak` ISO-Week Calculation & Expiration)**:
  - Earning XP in the same ISO year & week leaves the streak unchanged.
  - Earning XP in the immediately following ISO week (`weeksDiff == 1`) increments `CurrentStreak` by 1 and updates `BestStreak = Math.Max(BestStreak, CurrentStreak)`.
  - If no XP is earned in the last ISO week (`weeksDiff > 1`), the streak is lost (`CurrentStreak` resets to `0`, or becomes `1` upon earning new XP in a later week) while preserving `BestStreak` — **unless** the student has already passed 100% of all currently available tests in the course, in which case `CurrentStreak` is kept.
  - `BestStreak` must always be $\ge$ `CurrentStreak`, and all values must be non-negative.
- **DR-4 (Profile Enrollment Defaults)**: Default `Pseudonym` is `"Student_{UserId}"` (if blank/omitted) and default `Avatar` is `"CodeCat"` (if blank/omitted).
- **DR-5 (Unique Class Group Names)**: Within a `(courseId, periodId)`, `CourseClassGroup.Name` cannot be empty/whitespace and must be unique.
- **DR-6 (Resilient Test Run Processing)**: Failures inside `GamificationService.ProcessTestRunAsync` are caught and logged so they never block or fail student test-run registration in `TestRunService.RegisterRunAsync`.
- **DR-7 (Hall of Fame League Tiers, Icons & Tie-Breaking)**:
  - The Hall of Fame orders opted-in students (excluding Lectors) by:
    1. `TotalXp` descending
    2. Timestamp of reaching `TotalXp` (`Events.Where(e => e.XpEarned > 0).Max(e => e.CreatedAt)`) ascending (student who reached that XP level first ranks higher; if `TotalXp == 0`, ordered by `Id` ascending).
  - The 8 Hall of Fame League Tiers (`HallOfFameTier`, ordered from lowest `1` to highest `8`) are defined by 1-based rank intervals:
    | Tier Enum (`int`) | Tier Name | Rank Interval | Icon |
    | :--- | :--- | :--- | :--- |
    | `Obsidian` (`8`) | **Obsidian** | Rank `1 – 15` | `🌋` (Volcanic Obsidian Crystal) |
    | `Diamond` (`7`) | **Diamond** | Rank `16 – 35` | `💎` (Radiant Diamond) |
    | `Gold` (`6`) | **Gold** | Rank `36 – 55` | `👑` (Golden Crown) |
    | `Silver` (`5`) | **Silver** | Rank `56 – 75` | `⚔️` (Silver Blades) |
    | `Bronze` (`4`) | **Bronze** | Rank `76 – 100` | `🛡️` (Bronze Shield) |
    | `Iron` (`3`) | **Iron** | Rank `101 – 150` | `⚒️` (Iron Anvil & Hammers) |
    | `Wood` (`2`) | **Wood** | Rank `151 – 200` | `🪵` (Carved Timber) |
    | `Paper` (`1`) | **Paper** | Rank `201+` | `📜` (Ancient Scroll) |
  - **Tier-Relative Display Rank Invariant**: Within each league tier, student ranking in `LeaderboardEntryDto.Rank`, `CurrentUserRank`, and `HallOfFameStudentOptionDto.Rank` **always starts at 1** (e.g., student at global rank 16 is `#1` in Diamond). Global ranks across the whole course are never exposed in the UI.
- **DR-8 (Overtake Daily Cap, Tier-Up & Weekly Rank Defense Invariant)**:
  - Each `StudentCourseProfile` tracks `BestHallOfFameRank` (`int?`) and `BestHallOfFameTier` (`HallOfFameTier?`).
  - **Daily Overtake Bonus Cap (`+4 XP` / `+6 XP` per UTC day)**:
    - Surpassing a student in the Hall of Fame ranking (`newRank < previousRank && newRank < effectiveBestRank`) records a `GamificationEvent` (`GamificationEventType.HallOfFameOvertake`, `TargetId = r`) for each newly surpassed rank `r` (`effectiveBestRank - 1` down to `newRank`) and updates `BestHallOfFameRank = newRank`.
    - Within the same UTC calendar day (`timestamp.Date`), the 1st newly surpassed rank awards `+4 XP`, the 2nd newly surpassed rank awards `+2 XP` (for a daily maximum of `6 XP` when overtaking multiple students in one day), and the 3rd+ newly surpassed ranks on the same UTC day award `0 XP`.
  - **Tier-Up Bonus (`+5 XP`)**: Rising a Hall of Fame tier awards `+5 XP` per newly reached tier above `BestHallOfFameTier` (`(int)newTier - (int)previousEffectiveBestTier`).
  - **Weekly Rank Defense Bonus (`+5 XP` & `RankDefender` badge)**:
    - At the Monday weekly evaluation for ISO week `(year, weekNumber)` (`weekKey = year * 100 + weekNumber`), an opted-in student with `TotalXp > 0` who finishes the week at `currentRank <= BestHallOfFameRank.Value`, has at least one student ranked behind them (or `currentRank == 1`), and was active in that week (or has passed 100% of available course tests) earns `+5 XP` (`GamificationEventType.HallOfFameRankDefended`, `TargetId = weekKey`, timestamped at Sunday `23:59:59 UTC` of that week so it does not auto-extend the next week's streak).
    - Accumulating $\ge 3$ `HallOfFameRankDefended` events in the course awards `BadgeType.RankDefender` (`23`, `"Rank Defender"`, `🏰`) if `isBadgesEnabled == true`.
  - Because `BestHallOfFameRank` and `BestHallOfFameTier` only move upward (toward Rank 1 / `Obsidian`), two students trading places back and forth cannot farm infinite XP, and overtake/tier/defense bonuses do not trigger cascading re-evaluations.
- **DR-9 (Teacher Exclusion from Gamification)**:
  - Users in the `Lector` role are never enrolled in `StudentCourseProfile` via test runs and are filtered out of all leaderboard queries (`GetForLeaderboardByCourseAndPeriodAsync`, `GetByCourseAndPeriodAsync`, Weekly Sprint badge evaluation, and assignment completion counts).
- **DR-10 (Streak Reminder Eligibility & All-Tests Protection Alignment)**:
  - A student is eligible for a Thursday streak reminder in a course if and only if:
    1. `User` is in the `Student` role (lectors are excluded).
    2. `WeeklyStreak.CurrentStreak > 0`.
    3. The student has earned `0 XP` in the course during the current ISO week.
    4. Total passed tests for the student in the course is strictly less than the total available tests in the course. (If the student has already passed 100% of tests, their streak is protected per `DR-3` and no reminder email is sent).
- **DR-11 (Smart Assignment Recommendation Strategy)**:
  - Up to 2 assignments are selected to motivate the student:
    1. Primary candidates: Assignments in which the student has passed $\ge 1$ test but $< 100\%$ of tests (in-progress), ordered by topic/assignment sequence.
    2. Secondary candidates: If fewer than 2 in-progress assignments exist, the earliest unattempted assignments (0 tests passed) in the course, ordered by sequence.
    3. Fully completed assignments are excluded.
- **DR-12 (SMTP Throttled Delivery Invariant)**:
  - Bulk email notifications generated by the reminder service must be dispatched through an asynchronous queue with an enforced sequential rate limit (e.g. 1 second per message) to prevent overwhelming the SMTP server and avoid spam categorization.
- **DR-13 (Class Championship Stepped-Bracket Scoring & Monotonicity Invariant)**:
  - All non-Lector students assigned to a `CourseClassGroup` (`ClassGroupId == group.Id`), regardless of `ShowInLeaderBoard`, are included in the class group's score calculation.
  - Students within the class group are ordered by `TotalXp` descending, then `LastXpEarnedAt` ascending, then `Id` ascending.
  - Every student at 1-based within-class rank $k$ receives a stepped bracket weight $w_k$:
    - Ranks `1 – 5`: $w_k = 1.00$ (`100%`)
    - Ranks `6 – 10`: $w_k = 0.60$ (`60%`)
    - Ranks `11 – 15`: $w_k = 0.30$ (`30%`)
    - Ranks `16+`: $w_k = 0.15$ (`15%`)
  - Each student's integer contribution to the class score is `5 + (int)Math.Round(TotalXp * w_k, MidpointRounding.AwayFromZero)`, where `5` is the flat recruitment/join bonus.
  - `ClassScore` is the sum of all member contributions in the class group (`0` when `StudentCount == 0`). Because $w_1 \ge w_2 \ge \dots > 0$ and the join bonus is $+5$, a student joining a class (even with `0 XP`) or passing a test strictly increases `ClassScore` and can never lower it.
  - Internal weight multipliers ($100\%, 60\%, 30\%, 15\%$) are never exposed in the UI; students only see the class `ClassScore` and their own personal contribution in score points (`CurrentUserContribution`).
- **DR-14 (Assignment Authenticity Heuristic & Baseline Lock)**:
  - Test runs are ordered chronologically (`CreateDateTime ASC, TestRunId ASC`), and evaluated up to the **first** test run where cumulative passing tests reach 100% of the assignment's tests (`firstCompletionUtc`).
  - The **first test run (`index 0`) serves as the baseline**: any solution files saved up to `firstRunTimeUtc + 2s` are consumed with the baseline and do not count as post-baseline progress.
  - **Progress runs after baseline**: For each subsequent test run up to `firstCompletionUtc`, a run counts as a progress run if either cumulative green tests strictly increase (`passedCount > maxPassedSoFar`) **or** at least one `SolutionFile` was modified after the previous cutoff (`<= runTimeUtc + 2s`).
  - **Meaningful LOC Delta**: Teacher solution files are ignored. When student/team solution files exist, `SolutionCodeDeltaCalculator` compares the student/team's baseline files (`ModifyDateTime <= firstRunTimeUtc + 2s`) against their completion files (`ModifyDateTime <= firstCompletionUtc + 2s`), ignoring blank/whitespace-only lines and solo brace lines (`{` / `}`), without language-specific comment stripping, and summing added/modified line occurrences per normalized file path.
  - **Dynamic Minimal Duration (`RequiredElapsedTime`)**:
    $$\text{locDuration} = 2\text{ min} + \text{locDelta} \times 10\text{ s}, \quad \text{testDuration} = 2\text{ min} + \text{totalAssignmentTests} \times 45\text{ s}$$
    $$\text{RequiredElapsedTime} = \text{Clamp}(\max(\text{locDuration}, \text{testDuration}),\ 5\text{ min},\ 20\text{ min})$$
    When no solution files exist (`locDelta == 0`), `testDuration` naturally drives the estimate. Elapsed time (`firstCompletionUtc - firstRunTimeUtc`) must be $\ge \text{RequiredElapsedTime}$.
  - **Required Progress Runs (`RequiredProgressRuns`)**: `1` post-baseline progress run when `RequiredElapsedTime < 10 minutes`, and `2` post-baseline progress runs (`MinimumProgressRunsAfterBaseline = 2`) when `RequiredElapsedTime >= 10 minutes` (capped at `Math.Min(baseRequiredRuns, totalAssignmentTests)` when no solution files exist).
  - **Baseline Pass-Rate Limit (`MaxBaselinePassRate = 50%`)**:
    - The attempt baseline run must pass at most `50%` of the assignment's tests (`(decimal)baselinePassedCount / totalAssignmentTests <= 0.50m`). Attempts whose baseline exceeds `50%` are marked `HasHighBaselinePassRate = true` and `IsAuthentic = false` (mitigating pre-solved first runs followed by waiting to finish the final test(s)).
  - **Proportional Bulk-Progress Pacing (`BulkProgressThreshold = 60%`, `BulkProgressPaceFactor = 50%`)**:
    - Applies when post-baseline remaining tests `remainingTests = totalAssignmentTests - baselinePassedCount >= 4` (`MinRemainingTestsForBulkProgressCheck = 4`).
    - Each intermediate run before 100% completion where cumulative green tests set a new high records `(PassedCount, ElapsedSinceBaseline)`. If `(decimal)(passedCount - baselinePassedCount) / remainingTests >= 0.60m`, elapsed time since baseline must be at least `Math.Round(RequiredElapsedTime.Ticks * progressRatio * 0.50m, MidpointRounding.AwayFromZero)`; otherwise `HasBulkProgressPacingViolation = true` and `IsAuthentic = false` (mitigating fast single or split bulk pastes followed by an idle wait).
  - **Reset-and-Redo Mitigation (`<= 20%` passing threshold)**:
    - After a **non-authentic** completion (including high-baseline or bulk-jump rejections), if a subsequent test run causes cumulative passing tests to drop to `<= 20%` (`passedCount / totalAssignmentTests <= 0.20`), a new attempt window opens using that reset run as the new baseline.
    - While in a reset attempt before any test passes increase, any further drop in passing tests (e.g. clearing multiple files from `2/10` down to `0/10` or recovering from a high baseline before progress) advances the attempt baseline (`baselineTimeUtc` and `baselinePassedCount`) to the lowest point and clears intermediate milestones without counting clearing edits as progress runs.
    - An already-authentic completion (`IsAuthentic == true`) stops evaluation immediately and can never be downgraded by subsequent runs.
    - Repeated reset-and-redo attempts are supported: the policy returns the **first authentic** completed attempt if any succeeds, or otherwise the **latest completed** attempt's diagnostics (preserving `IsCompleted == true` if a subsequent redo is still in progress).
  - **Scope**: Individual `TestRun`s & `SolutionFile`s for Chapter exercises; combined team `TestRun`s & `SolutionFile`s for Project components.

### AC-9: Authentic Completion Indicators & Student Transparency
- **Leaderboard Badge (Teacher-Only)**:
  - `LeaderboardEntryDto.NonAuthenticCompletionsCount` is populated **only** when requested by a `Lector` (`null` for students on both `leaderboard/weekly` and `leaderboard/hall-of-fame`).
  - Teachers see a subtle warning pill (e.g., `⚠️ {count} non-authentic`) next to any student with `NonAuthenticCompletionsCount > 0`.
- **Assignment Detail Page (`GET /api/assignments/{id}/foruser/{userId}` and `/forteam/{teamId}`)**:
  - When all assignment tests are green, `AssignmentDetailModel.Authenticity` (`IsCompleted = true`, `IsAuthentic`) is returned.
  - Exact diagnostic fields (`CodeChangeRunsCount`, `ProgressRunsCount`, `ElapsedMinutes`, `UsedFallbackProgressCount`, `RequiredProgressRunsCount`, `RequiredElapsedMinutes`, `SolutionFileLocDelta`, `HasSolutionFiles`, `HasHighBaselinePassRate`, `HasBulkProgressPacingViolation`) are populated **only** for `Lector`s (`null` for students).
  - Teachers see a compact diagnostic badge (`✅ Authentic Completion (2/2 progress runs, 8m/12m elapsed, 60 LOC delta)` / `⚠️ Non-Authentic Completion (...)`, appending `, high baseline` and/or `, rapid bulk jump` when triggered, or `no solution files` when absent); students see only the high-level outcome without exact numeric thresholds or diagnostic reason flags.
- **Chapter Test Results Overview (`GET /api/courses/{courseId}/chapters/{chapterCode}/users/{userId}/summary`)**:
  - `AssignmentSummaryModel.IsAuthentic` (`bool?`: `null` when not completed, `true` when completed authentically, `false` when completed non-authentically) is returned for each chapter assignment.
  - Both **teachers and students** see a non-authentic warning badge (`⚠️ Non-authentic`) on each chapter assignment summary card where `isAuthentic === false` (without exposing numeric thresholds).
- **Gamification Dashboard XP & Badges Info Modal & Hero Baseline Tip**:
  - Inside `CourseGamificationHeroComponent` (always visible in both student mode and read-only teacher perspective mode), a compact info icon button (`#openXpInfoModalBtn`) opens a `"How XP & Badges Work"` modal (`#xpInfoModal`) explaining general XP rewards (`+10 XP` per green test, `+50 XP` Authentic Completion Bonus, `+20–50 XP` Top-10 Speed Bonus, `+100 XP` Authentic Chapter Bonus, `+30 XP` Team Synergy, Hall of Fame climbing/defense) and achievement badge XP rewards (`+20–100 XP`).
  - When `RequireAuthenticCompletion == true`, the modal also includes the **Authentic Completion Bonuses** section (`#xpInfoAuthenticSection`) suggesting that students run all tests before starting to establish a baseline and build solutions across **multiple test runs** making progress with **time investment**, without revealing exact numeric thresholds or formulas.
  - Additionally, when `RequireAuthenticCompletion == true`, `CourseGamificationHeroComponent` renders a compact footer tip (`#heroBaselineTip`) at the bottom of the Hero card explicitly advising students to run all tests once before starting an exercise so their progress counts toward Authentic Completion bonuses (without revealing numeric thresholds).

### AC-10: Lector Retroactive Authenticity Preview & XP Reclamation
- **Given** a `Lector` opening **Teacher Controls** for a course
- **When** clicking **Preview Affected Students** (`GET /api/courses/{courseId}/gamification/authenticity/reclaim-preview`)
- **Then** the system evaluates all students in the active period with positive-XP `AssignmentCompleted` or `ChapterCompleted` events against `AssignmentAuthenticityPolicy` (re-evaluating chapters if any assignment in the topic is non-authentic) and returns `RetroactiveAuthenticityReclaimPreviewDto` (`Applied = false`) without mutating data.
- **When** clicking **Apply XP Adjustment** (`POST /api/courses/{courseId}/gamification/authenticity/reclaim`)
- **Then** matching `AssignmentCompleted`, `AssignmentCompletedQuickly`, and `ChapterCompleted` events are zeroed out (`XpEarned = 0`), `TotalXp`, `LastXpEarnedAt`, and `NonAuthenticCompletionsCount` are recalculated, `LastRetroactiveXpAdjustmentAmount` / `LastRetroactiveXpAdjustmentDate` are recorded so affected students see a one-time notice banner on their next visit, and badges / `PassedTest` XP remain untouched.

---

## 5. Authorization & Security Rules

- **All Gamification Endpoints (`/api/courses/{courseId}/gamification/...`)**: Require authentication (`[Authorize]`).
- **Students**:
  - Can view their own profile (`GET profile`) and enroll/update their own preferences (`POST enroll`).
  - Can view leaderboards (`GET leaderboard/weekly`, `GET leaderboard/hall-of-fame`, `GET leaderboard/classes`), course config (`GET config`), class groups (`GET classes`), and badge metadata (`GET badges`).
  - On `GET leaderboard/hall-of-fame`, students only receive the entries for their own current Hall of Fame tier (plus `NextTargetStudent` summary and the 4-tier progression header); any `perspectiveUserId` or `tier` query parameters passed by a non-Lector are ignored.
- **Lectors (`[Authorize(Roles = Role.Constants.Lector)]`)**:
  - Excluded from having a personal Hero Summary card and from appearing in any leaderboard rankings.
  - Can view **all** Hall of Fame tiers (either all entries across all tiers or filtered by a selected tier).
  - Can pass `perspectiveUserId` on `GET profile`, `GET leaderboard/hall-of-fame`, `GET leaderboard/weekly`, and `GET leaderboard/classes` to inspect that student's Hero Summary card, earned badges, and leaderboard perspective in read-only mode.
  - Cannot modify a student's profile or privacy preferences (profile customization is disabled/hidden in student perspective mode).
  - Exclusive permission to update course gamification configuration (`PUT config`), preview retroactive authenticity reclamation (`GET authenticity/reclaim-preview`), and apply retroactive XP reclamation (`POST authenticity/reclaim`).
  - Exclusive permission to create (`POST classes`) and delete (`DELETE classes/{classGroupId}`) course class groups.
  - Exclusive visibility into `NonAuthenticCompletionsCount` on leaderboards and raw authenticity diagnostic counts/minutes on `AssignmentDetailModel`.

---

## 6. Edge Cases & Error Handling

| Scenario | Expected Behavior / Error Type | HTTP Status |
| :--- | :--- | :--- |
| Duplicate or empty `CourseClassGroup` name | Throws `ContractException` | `400 Bad Request` |
| Deleting a `CourseClassGroup` belonging to a different `courseId` | Throws `DataNotFoundException` | `404 Not Found` |
| Two students have identical `TotalXp` on Hall of Fame | Student with the earlier `Max(CreatedAt)` among positive-XP events is ranked higher | `200 OK` |
| Student is global Rank #1 (Apex Champion in Obsidian League) | `NextTargetStudent` is `null`; UI displays congratulatory "Apex Champion! You are currently #1 in the Obsidian League!" message instead of an overtake prompt | `200 OK` |
| Student is opted out of leaderboard (`ShowInLeaderBoard == false`) | Student does not appear in Hall of Fame rankings and does not earn overtake/tier-up bonuses while opted out | `200 OK` |
| Teacher submits passing test run from IDE | Ignored by `GamificationService.ProcessTestRunAsync`; no `StudentCourseProfile` created or updated | `200 OK` |
| Teacher inspects student profile via `GET profile?perspectiveUserId=X` | Profile is returned without updating `LastLeaderboardVisitDate` so student's recent gains notification is preserved | `200 OK` |
| Student passes `perspectiveUserId` of another student to `GET leaderboard/hall-of-fame` or `GET profile` | Parameter is ignored for non-Lectors; endpoint always scopes to the authenticated student's own `userId` | `200 OK` |
| Teacher selects student in perspective dropdown | Hero Summary card and Badges tab display the selected student's data in read-only mode (settings modal hidden) | `200 OK` |
| Rapidly refreshing profile within 10 minutes | `RecordLeaderboardVisit` returns `false`; `LastLeaderboardVisitDate` is not overwritten so recent XP banner stays visible for 10 minutes | `200 OK` |
| Exception thrown during `ProcessTestRunAsync` | Logged via `ILogger<GamificationService>`; `TestRun` registration still succeeds | `200 OK` |
| Student has passed 100% of available tests in course | Streak is protected; no Thursday streak reminder email is sent | N/A (Background) |
| Student is #1 in Hall of Fame (Apex Champion) or opted out | Email is sent without the overtake target section, focusing on streak status and recommended exercises | N/A (Background) |
| Student user record has no first name | Salutation in email greeting falls back to `Pseudonym` or `"Student"` | N/A (Background) |
| SMTP failure sending email to a single recipient | Error logged via `ILogger`; background worker continues processing remaining students in queue | N/A (Background) |
| Student has streaks at risk in multiple courses | Queues a distinct personalized reminder email for each eligible course | N/A (Background) |

---

## 7. Out of Scope

- Cross-course global leaderboards (all profiles, XP, and badges are scoped to `(UserId, CourseId, PeriodId)`).
- Manual XP adjustments by lectors.

---

## 8. Open Questions

- None.

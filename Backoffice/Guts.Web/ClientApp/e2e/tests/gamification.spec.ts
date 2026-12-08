import { test, expect } from "../fixtures/auth.fixture";
import { setupGamificationApiMocks } from "../mocks/gamification.mocks";
import { CourseGamificationPage } from "../pages/gamification.po";

test.describe("Course Gamification (Feature 002)", () => {
  test("student sees disabled alert when gamification is switched off", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, { enabled: false, isTeacher: false });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await expect(gamificationPage.disabledAlert).toBeVisible();
    await expect(gamificationPage.disabledAlert).toContainText(
      "Gamification features and the leaderboard are currently disabled",
    );

    // Hero card and leaderboards should not be visible
    await expect(gamificationPage.heroCard).toHaveCount(0);
    await expect(gamificationPage.tabWeeklySprint).toHaveCount(0);
  });

  test("teacher sees disabled notice banner and can access Teacher Controls when gamification is off", async ({
    teacherPage,
  }) => {
    await setupGamificationApiMocks(teacherPage, { enabled: false, isTeacher: true });

    const gamificationPage = new CourseGamificationPage(teacherPage);
    await gamificationPage.goto(1);

    await expect(gamificationPage.teacherDisabledBanner).toBeVisible();
    await expect(gamificationPage.teacherDisabledBanner).toContainText(
      "Gamification is currently disabled for students",
    );

    // Teacher still has access to Teacher Controls to enable it
    await expect(gamificationPage.tabTeacherControls).toBeVisible();
  });

  test("student views Hero Summary and tier-relative Hall of Fame with overtake callout", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, { enabled: true, isTeacher: false });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    // 1. Hero Summary Card verification
    await expect(gamificationPage.heroCard).toBeVisible();
    await expect(gamificationPage.heroPseudonym).toContainText("SyntaxSlayer");
    await expect(gamificationPage.heroCard).toContainText("Logic Apprentice");
    await expect(gamificationPage.heroCard).toContainText("180 XP");

    // Student should not see teacher perspective bar or teacher controls
    await expect(gamificationPage.teacherPerspectiveBar).toHaveCount(0);
    await expect(gamificationPage.tabTeacherControls).toHaveCount(0);

    // 2. Hall of Fame tab verification
    await gamificationPage.tabHallOfFame.click();

    // 4-icon tier progression bar is rendered
    await expect(gamificationPage.hallOfFameProgression).toBeVisible();
    await expect(gamificationPage.hallOfFameProgression).toContainText("Diamond");

    // Overtake motivation callout banner is visible with daily overtake XP incentive
    await expect(gamificationPage.hallOfFameOvertakeCallout).toBeVisible();
    await expect(gamificationPage.hallOfFameOvertakeCallout).toContainText("AliceDev");
    await expect(gamificationPage.hallOfFameOvertakeCallout).toContainText("+6 daily bonus XP");

    // Tier rankings always start at #1 (🥇) and show Class column when class competition is enabled and classes exist
    await expect(gamificationPage.hallOfFameTableHeaders.filter({ hasText: "Class" })).toHaveCount(1);
    const rows = gamificationPage.hallOfFameTableRows;
    await expect(rows).toHaveCount(2);
    await expect(rows.first()).toContainText("AliceDev");
    await expect(rows.first()).toContainText("1TIN-A");
    await expect(rows.first()).toContainText("🥇");
    await expect(rows.nth(1)).toContainText("SyntaxSlayer");
    await expect(rows.nth(1)).toContainText("🥈");
  });

  test("Hall of Fame and Weekly Sprint hide Class column when class competition is disabled or no classes exist", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, {
      enabled: true,
      isTeacher: false,
      isClassCompetitionEnabled: false,
    });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    // Weekly Sprint hides Class column
    await expect(gamificationPage.weeklySprintTableHeaders.filter({ hasText: "Class" })).toHaveCount(0);
    await expect(gamificationPage.weeklySprintTableRows.first()).toContainText("AliceDev");
    await expect(gamificationPage.weeklySprintTableRows.first()).not.toContainText("1TIN-A");

    // Hall of Fame hides Class column
    await gamificationPage.tabHallOfFame.click();
    await expect(gamificationPage.hallOfFameTableHeaders.filter({ hasText: "Class" })).toHaveCount(0);
    await expect(gamificationPage.hallOfFameTableRows.first()).toContainText("AliceDev");
    await expect(gamificationPage.hallOfFameTableRows.first()).not.toContainText("1TIN-A");
  });

  test("student views Weekly Sprint leaderboard with weekly scores and highlights", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, { enabled: true, isTeacher: false });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await gamificationPage.tabWeeklySprint.click();

    const rows = gamificationPage.weeklySprintTableRows;
    await expect(rows).toHaveCount(2);

    // Top weekly sprint student
    await expect(rows.first()).toContainText("AliceDev");
    await expect(rows.first()).toContainText("80 XP");

    // Current student highlighted in sprint
    const currentUserRow = rows.filter({ hasText: "SyntaxSlayer" });
    await expect(currentUserRow).toHaveClass(/table-primary/);
  });

  test("teacher uses student perspective selector to inspect student in read-only mode", async ({
    teacherPage,
  }) => {
    await setupGamificationApiMocks(teacherPage, { enabled: true, isTeacher: true });

    const gamificationPage = new CourseGamificationPage(teacherPage);
    await gamificationPage.goto(1);

    // Teacher Perspective bar is visible
    await expect(gamificationPage.teacherPerspectiveBar).toBeVisible();

    // In default 'All Levels' mode, teacher has no personal Hero card
    await expect(gamificationPage.heroCard).toHaveCount(0);

    // Select student Bob Coder (first student option in dropdown)
    await gamificationPage.studentPerspectiveSelect.selectOption({ index: 1 });

    // The selected student's Hero card is now rendered in read-only mode
    await expect(gamificationPage.heroCard).toBeVisible();
    await expect(gamificationPage.heroPseudonym).toContainText("Bob Coder");
    await expect(gamificationPage.heroCard).toContainText("Code Crafter");
    await expect(gamificationPage.heroCard).toContainText("280 XP");
  });

  test("teacher can manage class groups in Teacher Controls", async ({
    teacherPage,
  }) => {
    await setupGamificationApiMocks(teacherPage, { enabled: true, isTeacher: true });

    const gamificationPage = new CourseGamificationPage(teacherPage);
    await gamificationPage.goto(1);

    await gamificationPage.tabTeacherControls.click();

    // Existing classes are listed
    await expect(gamificationPage.adminClassList.filter({ hasText: "1TIN-A" })).toBeVisible();
    await expect(gamificationPage.adminClassList.filter({ hasText: "1TIN-B" })).toBeVisible();

    // Add a new class group
    await gamificationPage.adminNewClassNameInput.fill("1TIN-C");
    await gamificationPage.adminAddClassButton.click();

    // New class appears in list
    await expect(gamificationPage.adminClassList.filter({ hasText: "1TIN-C" })).toBeVisible();
  });

  test("student views Class Championship with Class Score, highlighted class card, and personal contribution in score points", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, { enabled: true, isTeacher: false });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await gamificationPage.tabClassChampionship.click();

    // Personal contribution callout shows class name, rank, and score points without exposing internal multipliers
    await expect(gamificationPage.classPersonalContributionCallout).toBeVisible();
    await expect(gamificationPage.classPersonalContributionCallout).toContainText("1TIN-A");
    await expect(gamificationPage.classPersonalContributionCallout).toContainText("+113 pts");
    await expect(gamificationPage.classPersonalContributionCallout).toContainText("Class Rank #1");

    // Student's class card has 'Your Class' badge and displays Class Score (never Average XP, Total XP, or Total Green Tests)
    await expect(gamificationPage.yourClassBadge).toBeVisible();
    await expect(gamificationPage.classChampionshipCards).toHaveCount(2);
    await expect(gamificationPage.classChampionshipCards.first()).toContainText("385 pts");
    await expect(gamificationPage.classChampionshipCards.first()).not.toContainText("Average XP");
    await expect(gamificationPage.classChampionshipCards.first()).not.toContainText("Total XP");
    await expect(gamificationPage.classChampionshipCards.first()).not.toContainText("Total Green Tests");
  });

  test("student sees badge XP rewards in Recent XP Gains and on locked/unlocked badge cards", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, { enabled: true, isTeacher: false });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await expect(gamificationPage.recentGainsAlert).toBeVisible();
    await expect(gamificationPage.recentGainsAlert).toContainText("Earned badge: On Fire");
    await expect(gamificationPage.recentGainsAlert).toContainText("+60 XP");

    await gamificationPage.tabBadges.click();
    await expect(gamificationPage.badgeCards).toHaveCount(3);

    const onFireCard = gamificationPage.badgeCards.filter({ hasText: "On Fire" });
    await expect(onFireCard).toContainText("+60 XP");
    await expect(onFireCard).toContainText("Unlocked");

    const ironWillCard = gamificationPage.badgeCards.filter({ hasText: "Iron Will" });
    await expect(ironWillCard).toContainText("+100 XP");
    await expect(ironWillCard).toContainText("Locked");
  });

  test("student opens How XP & Badges Work modal from hero info icon and sees retroactive XP notice without exact thresholds", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, {
      enabled: true,
      isTeacher: false,
      requireAuthenticCompletion: true,
      retroactiveXpAdjustment: {
        xpReclaimed: 150,
        adjustedAt: "2026-12-08T08:00:00Z",
      },
    });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    // One-time retroactive XP notice alert in hero card
    await expect(gamificationPage.retroactiveXpAdjustmentAlert).toBeVisible();
    await expect(gamificationPage.retroactiveXpAdjustmentAlert).toContainText("150 XP");

    // No separate info bar taking up vertical space outside hero card
    await expect(studentPage.locator("#authenticCompletionInfoBar")).toHaveCount(0);

    // Compact baseline tip at the bottom of the Hero card
    await expect(gamificationPage.heroBaselineTip).toBeVisible();
    await expect(gamificationPage.heroBaselineTip).toContainText(
      "Run all tests once before you start working on an exercise",
    );
    await expect(gamificationPage.heroBaselineTip).not.toContainText("10 min");
    await expect(gamificationPage.heroBaselineTip).not.toContainText("2 runs");

    // Info icon button in Hero card opens general XP & badges + authentic completion modal
    await expect(gamificationPage.openXpInfoModalBtn).toBeVisible();
    await gamificationPage.openXpInfoModalBtn.click();

    await expect(gamificationPage.xpInfoModal).toBeVisible();
    await expect(gamificationPage.xpInfoModal).toContainText("How XP & Badges Work");
    await expect(gamificationPage.xpInfoModal).toContainText("+10 XP / test");
    await expect(gamificationPage.xpInfoModal).toContainText("Overtaking in the Hall of Fame");
    await expect(gamificationPage.xpInfoModal).toContainText("+6 XP/day");
    await expect(gamificationPage.xpInfoModal).toContainText("Achievement Badges & Bonus XP");
    await expect(gamificationPage.xpInfoAuthenticSection).toBeVisible();
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText(
      "When is an assignment completed authentically?",
    );
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("before you start");
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("multiple test runs");
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("time investment");
    await expect(gamificationPage.xpInfoModal).not.toContainText("5 min");
    await expect(gamificationPage.xpInfoModal).not.toContainText("10 min");
    await expect(gamificationPage.xpInfoModal).not.toContainText("2 runs");

    await gamificationPage.closeXpInfoModalBtn.click();
    await expect(gamificationPage.xpInfoModal).toHaveCount(0);

    // Re-open and close with Escape key
    await gamificationPage.openXpInfoModalBtn.click();
    await expect(gamificationPage.xpInfoModal).toBeVisible();
    await studentPage.keyboard.press("Escape");
    await expect(gamificationPage.xpInfoModal).toHaveCount(0);

    // Non-authentic badges must NOT appear for students
    await expect(gamificationPage.sprintNonAuthenticBadges).toHaveCount(0);
    await gamificationPage.tabHallOfFame.click();
    await expect(gamificationPage.hofNonAuthenticBadges).toHaveCount(0);
  });

  test("How XP & Badges Work modal shows authentic completion bonuses and tip when requireAuthenticCompletion is true", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, {
      enabled: true,
      isTeacher: false,
      requireAuthenticCompletion: true,
    });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await gamificationPage.openXpInfoModalBtn.click();
    await expect(gamificationPage.xpInfoModal).toBeVisible();
    await expect(gamificationPage.xpInfoModal).toContainText("Authentic Completion Bonus");
    await expect(gamificationPage.xpInfoModal).toContainText("Authentic Chapter Bonus");
    await expect(gamificationPage.xpInfoModal).toContainText(
      "authentically complete an exercise",
    );
    await expect(gamificationPage.xpInfoAuthenticSection).toBeVisible();
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText(
      "When is an assignment completed authentically?",
    );
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("before you start");
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("multiple test runs");
    await expect(gamificationPage.xpInfoAuthenticSection).toContainText("time investment");
    await expect(gamificationPage.xpInfoModal).not.toContainText("5 min");
    await expect(gamificationPage.xpInfoModal).not.toContainText("10 min");
    await expect(gamificationPage.xpInfoModal).not.toContainText("2 runs");
  });

  test("How XP & Badges Work modal hides authentic completion section when disabled in course config", async ({
    studentPage,
  }) => {
    await setupGamificationApiMocks(studentPage, {
      enabled: true,
      isTeacher: false,
      requireAuthenticCompletion: false,
    });

    const gamificationPage = new CourseGamificationPage(studentPage);
    await gamificationPage.goto(1);

    await expect(gamificationPage.heroBaselineTip).toHaveCount(0);
    await gamificationPage.openXpInfoModalBtn.click();
    await expect(gamificationPage.xpInfoModal).toBeVisible();
    await expect(gamificationPage.xpInfoModal).toContainText("How XP & Badges Work");
    await expect(gamificationPage.xpInfoModal).toContainText("Completion Bonus");
    await expect(gamificationPage.xpInfoModal).toContainText("Chapter Bonus");
    await expect(gamificationPage.xpInfoModal).not.toContainText("Authentic Completion Bonus");
    await expect(gamificationPage.xpInfoModal).not.toContainText("Authentic Chapter Bonus");
    await expect(gamificationPage.xpInfoAuthenticSection).toHaveCount(0);
  });

  test("teacher sees non-authentic completion badges on leaderboards and can preview/apply retroactive audit", async ({
    teacherPage,
  }) => {
    await setupGamificationApiMocks(teacherPage, { enabled: true, isTeacher: true });

    const gamificationPage = new CourseGamificationPage(teacherPage);
    await gamificationPage.goto(1);

    // Weekly Sprint shows teacher-only non-authentic badge
    await expect(gamificationPage.sprintNonAuthenticBadges).toHaveCount(1);
    await expect(gamificationPage.sprintNonAuthenticBadges.first()).toContainText("2 non-authentic");

    // Hall of Fame shows teacher-only non-authentic badge
    await gamificationPage.tabHallOfFame.click();
    await expect(gamificationPage.hofNonAuthenticBadges).toHaveCount(1);
    await expect(gamificationPage.hofNonAuthenticBadges.first()).toContainText("2 non-authentic");

    // Teacher Controls: feature switch + audit preview & apply
    await gamificationPage.tabTeacherControls.click();
    await expect(gamificationPage.cfgRequireAuthenticCompletion).toBeChecked();

    await gamificationPage.previewAuthenticityReclaimBtn.click();
    await expect(gamificationPage.reclaimPreviewSummary).toContainText("150 XP");

    await gamificationPage.applyAuthenticityReclaimBtn.click();
    await expect(gamificationPage.reclaimAppliedBanner).toContainText("150 XP");
  });

  test("teacher controls show loading indicator while previewing and applying retroactive XP adjustment", async ({
    teacherPage,
  }) => {
    await setupGamificationApiMocks(teacherPage, { enabled: true, isTeacher: true });

    let releasePreview!: () => void;
    let releaseApply!: () => void;
    const previewPayload = {
      affectedStudentsCount: 1,
      affectedAssignmentsCount: 2,
      affectedChaptersCount: 1,
      totalXpToReclaim: 150,
      applied: false,
      studentImpacts: [],
    };

    await teacherPage.route("**/gamification/authenticity/**", async (route) => {
      const url = route.request().url();
      if (url.includes("/reclaim-preview")) {
        await new Promise<void>((resolve) => {
          releasePreview = resolve;
        });
        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify(previewPayload),
        });
        return;
      }

      if (url.includes("/reclaim")) {
        await new Promise<void>((resolve) => {
          releaseApply = resolve;
        });
        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify({ ...previewPayload, applied: true }),
        });
      }
    });

    const gamificationPage = new CourseGamificationPage(teacherPage);
    await gamificationPage.goto(1);
    await gamificationPage.tabTeacherControls.click();

    await gamificationPage.previewAuthenticityReclaimBtn.click();
    await expect(gamificationPage.previewAuthenticityReclaimBtn).toBeDisabled();
    await expect(gamificationPage.previewAuthenticityReclaimBtn).toContainText("Scanning...");
    await expect(gamificationPage.reclaimLoadingIndicator).toContainText(
      "Scanning student completions...",
    );
    await expect.poll(() => Boolean(releasePreview)).toBe(true);
    releasePreview();

    await expect(gamificationPage.reclaimLoadingIndicator).toHaveCount(0);
    await expect(gamificationPage.reclaimPreviewSummary).toContainText("150 XP");

    await gamificationPage.applyAuthenticityReclaimBtn.click();
    await expect(gamificationPage.applyAuthenticityReclaimBtn).toBeDisabled();
    await expect(gamificationPage.applyAuthenticityReclaimBtn).toContainText("Applying...");
    await expect(gamificationPage.reclaimLoadingIndicator).toContainText(
      "Applying retroactive XP adjustments...",
    );
    await expect.poll(() => Boolean(releaseApply)).toBe(true);
    releaseApply();

    await expect(gamificationPage.reclaimLoadingIndicator).toHaveCount(0);
    await expect(gamificationPage.reclaimAppliedBanner).toContainText("150 XP");
  });
});

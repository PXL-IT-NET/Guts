import { test, expect } from "../fixtures/auth.fixture";
import {
  mockCourseStatistics,
  mockPeriodsWithPast,
  setupCourseApiMocks,
} from "../mocks/course.mocks";
import { CoursePage } from "../pages/course.po";
import { CourseStatisticsPage } from "../pages/course-statistics.po";

test.describe("Course Statistics Visualization", () => {
  test("lector views statistics, sorts students, and sees chapters and assignments sorted by description with code fallback", async ({
    teacherPage,
  }) => {
    await setupCourseApiMocks(teacherPage);

    const coursePage = new CoursePage(teacherPage);
    await coursePage.goto(1);
    await coursePage.courseStatisticsButton.click();

    await expect(teacherPage).toHaveURL(/\/courses\/1\/statistics/);

    const statsPage = new CourseStatisticsPage(teacherPage);

    // Overview cards display course totals
    await expect(statsPage.overviewCards).toHaveCount(3);
    await expect(statsPage.overviewCards.nth(0)).toContainText("Assignments");
    await expect(statsPage.overviewCards.nth(0)).toContainText("4");
    await expect(statsPage.overviewCards.nth(1)).toContainText("Total tests");
    await expect(statsPage.overviewCards.nth(1)).toContainText("10");
    await expect(statsPage.overviewCards.nth(2)).toContainText(
      "Students with results",
    );
    await expect(statsPage.overviewCards.nth(2)).toContainText("2");

    // Default sorting: Last name ascending (Alpha before Zeta)
    await expect(statsPage.studentRows).toHaveCount(2);
    await expect(statsPage.studentRows.nth(0)).toContainText("Alpha");
    await expect(statsPage.studentRows.nth(1)).toContainText("Zeta");

    // Toggle last name sort to descending (Zeta before Alpha)
    await statsPage.sortByLastNameButton.click();
    await expect(statsPage.studentRows.nth(0)).toContainText("Zeta");
    await expect(statsPage.studentRows.nth(1)).toContainText("Alpha");

    // Sort by course completion ascending (40% Zeta before 100% Alpha)
    await statsPage.sortByCompletionButton.click();
    await expect(statsPage.studentRows.nth(0)).toContainText("40%");
    await expect(statsPage.studentRows.nth(1)).toContainText("100%");

    // Expand Bob Zeta's accordion row
    await statsPage.studentRowByLastName("Zeta").click();
    await expect(statsPage.expandedBreakdownCard).toBeVisible();
    await expect(statsPage.expandedBreakdownCard).toContainText(
      "Assignment breakdown for Zeta Bob",
    );

    // Chapters sorted by description (with code fallback for empty description)
    await expect(statsPage.expandedChapterHeadings).toHaveText([
      "Alpha Chapter",
      "ch02",
      "Zeta Chapter",
    ]);

    // Alpha Chapter has no assignments
    await expect(statsPage.chapterSection("Alpha Chapter")).toContainText(
      "No assignments in this chapter.",
    );

    // Chapter ch02 (fallback title): assignments sorted by description with code fallback -> ex03 (Alpha Exercise) before ex09 (empty description -> ex09)
    const ch02AssignmentCodes = statsPage
      .chapterSection("ch02")
      .locator("tbody tr td:first-child strong");
    await expect(ch02AssignmentCodes).toHaveText(["ex03", "ex09"]);

    // Zeta Chapter: assignments sorted by description -> ex02 (First Exercise) before ex01 (Second Exercise)
    const zetaAssignmentCodes = statsPage
      .chapterSection("Zeta Chapter")
      .locator("tbody tr td:first-child strong");
    await expect(zetaAssignmentCodes).toHaveText(["ex02", "ex01"]);
  });

  test("lector sees empty state alert when no students have submitted results", async ({
    teacherPage,
  }) => {
    await setupCourseApiMocks(teacherPage, {
      ...mockCourseStatistics,
      students: [],
    });

    const statsPage = new CourseStatisticsPage(teacherPage);
    await statsPage.goto(1);

    await expect(statsPage.emptyStateAlert).toBeVisible();
    await expect(statsPage.emptyStateAlert).toContainText(
      "No student test results have been submitted for this course in this period yet.",
    );
    await expect(statsPage.studentRows).toHaveCount(0);
  });

  test("student navigating directly to course statistics is redirected away", async ({
    studentPage,
  }) => {
    await setupCourseApiMocks(studentPage);

    const statsPage = new CourseStatisticsPage(studentPage);
    await statsPage.goto(1);

    await expect(studentPage).not.toHaveURL(/\/courses\/1\/statistics/);
    await expect(statsPage.studentRows).toHaveCount(0);
  });

  test("lector filters by 'Status on' date while preserving expanded student accordion, sees custom-date empty state, and resets", async ({
    teacherPage,
  }) => {
    await setupCourseApiMocks(teacherPage);

    const requestedDates: (string | null)[] = [];
    await teacherPage.route(
      "**/api/courses/1/statistics**",
      async (route) => {
        const parsedUrl = new URL(route.request().url());
        const dateParam = parsedUrl.searchParams.get("date");
        requestedDates.push(dateParam);

        if (dateParam?.startsWith("2025-09-01")) {
          await route.fulfill({
            status: 200,
            contentType: "application/json",
            body: JSON.stringify({ ...mockCourseStatistics, students: [] }),
          });
          return;
        }

        if (dateParam?.startsWith("2025-11-15")) {
          const checkpointStats = {
            ...mockCourseStatistics,
            students: mockCourseStatistics.students.map((s) =>
              s.lastName === "Alpha"
                ? {
                    ...s,
                    assignmentsWorkedOn: 2,
                    totalPassedTests: 5,
                    completionPercentage: 50,
                  }
                : s,
            ),
          };
          await route.fulfill({
            status: 200,
            contentType: "application/json",
            body: JSON.stringify(checkpointStats),
          });
          return;
        }

        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify(mockCourseStatistics),
        });
      },
    );

    const statsPage = new CourseStatisticsPage(teacherPage);
    await statsPage.goto(1);

    await expect(statsPage.statusOnCard).toBeVisible();
    await expect(statsPage.statusDateInput).toBeVisible();
    await expect(statsPage.resetDateButton).toHaveCount(0);
    expect(requestedDates[0]).toBeTruthy();

    // Expand Alice Alpha's accordion row (currently 100%)
    await expect(statsPage.studentRowByLastName("Alpha")).toContainText("100%");
    await statsPage.studentRowByLastName("Alpha").click();
    await expect(statsPage.expandedBreakdownCard).toContainText(
      "Assignment breakdown for Alpha Alice",
    );

    // Filter to checkpoint date 2025-11-15 -> Alice updates to 50% and accordion stays expanded
    await statsPage.statusDateInput.fill("2025-11-15T12:00");
    await statsPage.statusDateInput.dispatchEvent("change");

    await expect(statsPage.resetDateButton).toBeVisible();
    await expect(statsPage.studentRowByLastName("Alpha")).toContainText("50%");
    await expect(statsPage.expandedBreakdownCard).toContainText(
      "Assignment breakdown for Alpha Alice",
    );

    // Filter to date prior to any submissions -> custom-date empty state, filter + Reset stay visible
    await statsPage.statusDateInput.fill("2025-09-01T08:00");
    await statsPage.statusDateInput.dispatchEvent("change");

    await expect(statsPage.statusOnCard).toBeVisible();
    await expect(statsPage.resetDateButton).toBeVisible();
    await expect(statsPage.emptyStateAlert).toContainText(
      "No student test results had been submitted for this course by the selected date.",
    );
    await expect(statsPage.studentRows).toHaveCount(0);

    // Click Reset -> restores default results and hides Reset button
    await statsPage.resetDateButton.click();

    await expect(statsPage.resetDateButton).toHaveCount(0);
    await expect(statsPage.studentRows).toHaveCount(2);
    await expect(statsPage.studentRowByLastName("Alpha")).toContainText("100%");
  });

  test("switching to a past academic period defaults 'Status on' to end-of-day of period.until", async ({
    teacherPage,
  }) => {
    await setupCourseApiMocks(teacherPage);
    await teacherPage.route("**/api/periods", async (route) => {
      await route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify(mockPeriodsWithPast),
      });
    });

    const requestedPeriodIds: (string | null)[] = [];
    await teacherPage.route(
      "**/api/courses/1/statistics**",
      async (route) => {
        const parsedUrl = new URL(route.request().url());
        requestedPeriodIds.push(parsedUrl.searchParams.get("periodId"));
        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify(mockCourseStatistics),
        });
      },
    );

    const statsPage = new CourseStatisticsPage(teacherPage);
    await statsPage.goto(1);

    await expect(statsPage.studentRows).toHaveCount(2);

    // Open navbar period dropdown and select past period 2024-2025 (until: 2025-08-31T00:00:00)
    await teacherPage
      .locator("header .nav-item.dropdown button.dropdown-toggle", {
        hasText: "2025-2026",
      })
      .click();
    await teacherPage
      .locator("header .dropdown-item", { hasText: "2024-2025" })
      .click();

    await expect(statsPage.statusDateInput).toHaveValue("2025-08-31T23:59");
    await expect(statsPage.resetDateButton).toHaveCount(0);
    expect(requestedPeriodIds).toContain("2");
  });
});

import { test, expect } from "../fixtures/auth.fixture";
import { setupCourseApiMocks } from "../mocks/course.mocks";
import { CoursePage } from "../pages/course.po";

test.describe("Course & Exercise Progress Dashboard", () => {
  test("student can view course, chapters, and exercise test results", async ({
    studentPage,
  }) => {
    await setupCourseApiMocks(studentPage);

    const coursePage = new CoursePage(studentPage);
    await coursePage.goto(1);

    // Course heading displays course name and code
    await expect(coursePage.courseHeading).toContainText(".NET Advanced");
    await expect(coursePage.courseHeading).toContainText("(NET-ADV)");

    // Test outcomes card displays aggregate passed/total test count
    await expect(coursePage.testOutcomesHeader).toBeVisible();
    await expect(coursePage.testOutcomesHeader).toContainText(
      "(4 / 5 tests)",
    );

    // Exercise summary card shows exercise description and ratio
    await expect(coursePage.assignmentTitle).toHaveText("Exercise 1: Calculator");
    await expect(coursePage.assignmentTestRatio).toContainText("4 / 5 tests");

    // Student should NOT see management buttons
    await expect(coursePage.courseStatisticsButton).toHaveCount(0);
    await expect(coursePage.chapterSettingsTab).toHaveCount(0);
  });

  test("teacher sees management options for course statistics and chapter settings", async ({
    teacherPage,
  }) => {
    await setupCourseApiMocks(teacherPage);

    const coursePage = new CoursePage(teacherPage);
    await coursePage.goto(1);

    // Course heading is rendered
    await expect(coursePage.courseHeading).toContainText(".NET Advanced");

    // Teacher has access to Course statistics button
    await expect(coursePage.courseStatisticsButton).toBeVisible();

    // Navigate to chapter to see chapter sub-tabs including Chapter settings
    await teacherPage.goto("/courses/1/chapters/ch1/testresults");

    // Teacher has access to Chapter settings tab
    await expect(coursePage.chapterSettingsTab).toBeVisible();
  });

  test("shows non-authentic badge in chapter overview for both student and teacher", async ({
    studentPage,
    teacherPage,
  }) => {
    const chapterSummaryWithAuthenticity = {
      id: 11,
      code: "ch1",
      description: "Chapter 1: C# Internals",
      totalGreenTests: 5,
      totalTests: 6,
      assignmentSummaries: [
        {
          assignmentId: 101,
          code: "ex1",
          description: "Exercise 1: Authentic",
          numberOfTests: 2,
          numberOfPassedTests: 2,
          numberOfFailedTests: 0,
          numberOfUsers: 1,
          isAuthentic: true,
          tests: [],
        },
        {
          assignmentId: 102,
          code: "ex2",
          description: "Exercise 2: One-Shot",
          numberOfTests: 2,
          numberOfPassedTests: 2,
          numberOfFailedTests: 0,
          numberOfUsers: 1,
          isAuthentic: false,
          tests: [],
        },
        {
          assignmentId: 103,
          code: "ex3",
          description: "Exercise 3: Incomplete",
          numberOfTests: 2,
          numberOfPassedTests: 1,
          numberOfFailedTests: 1,
          numberOfUsers: 1,
          isAuthentic: null,
          tests: [],
        },
      ],
    };

    for (const page of [studentPage, teacherPage]) {
      await setupCourseApiMocks(page);
      await page.route("**/api/courses/1/chapters/ch1/users/**", async (route) => {
        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify(chapterSummaryWithAuthenticity),
        });
      });

      await page.goto("/courses/1/chapters/ch1/testresults");

      await expect(page.getByText("Exercise 1: Authentic")).toBeVisible();
      await expect(page.getByText("Exercise 2: One-Shot")).toBeVisible();
      await expect(page.getByText("Exercise 3: Incomplete")).toBeVisible();

      const badges = page.getByTestId("assignment-non-authentic-badge");
      await expect(badges).toHaveCount(1);
      await expect(badges.first()).toContainText("Non-authentic");

      const oneShotCard = page.locator("assignment-summary", {
        hasText: "Exercise 2: One-Shot",
      });
      await expect(
        oneShotCard.getByTestId("assignment-non-authentic-badge"),
      ).toBeVisible();
    }
  });
});


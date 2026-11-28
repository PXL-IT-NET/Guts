# Specification: Course Statistics Visualization, Breakdown Ordering & Status Date Filtering

- **Feature ID**: `008-course-statistics`
- **Status**: `Implemented`
- **Created**: `2026-11-19`
- **Updated**: `2026-11-28`

---

## 1. Context & Problem Statement

Lectors teaching a course in GUTS need a centralized overview of how all students in a given academic period are progressing across the course's chapters and exercises (assignments). The **Course Statistics** view (`/courses/:courseId/statistics`) aggregates the latest test results across all chapter assignments of a course in a period, displays high-level course totals, lists all students who have submitted at least one test result in a sortable table, and lets lectors expand any student row (accordion) to inspect that student's chapter-by-chapter and assignment-by-assignment test pass breakdown.

### Capabilities & Improvements

1. **Curriculum-Aligned Breakdown Ordering**:
   When a lector expands a student's accordion row in the Course Statistics view, chapters in the breakdown are sorted by **Chapter `Description`** (falling back to `Code` when `Description` is empty or whitespace), and assignments within each chapter are sorted by **Assignment `Description`** (falling back to `Code` when `Description` is empty or whitespace), matching the curriculum ordering used elsewhere in the course.
2. **"Status on" Historical Date-Time Filtering**:
   Just like the Chapter Overview and Project Overview pages, lectors need a **"Status on"** date-time filter on the Course Statistics page so they can inspect course-wide student progress at a specific historical point in time (such as a weekly checkpoint, intermediate deadline, or exam cutoff) rather than only seeing all submissions up to the present moment.

---

## 2. User Stories & Actors

- **Actors**: `Lector (Teacher) | Student`

- **US-1**: As a **Lector**, I want to open a Course Statistics tab on a course so that I can monitor overall student progress across all chapters and assignments in the selected academic period.
- **US-2**: As a **Lector**, I want to sort students by last name, first name, number of assignments worked on, or course completion percentage so that I can quickly identify top performers or students who are falling behind.
- **US-3**: As a **Lector**, I want to expand a student's accordion row to see their per-chapter and per-assignment test results in the logical curriculum order (sorted by description, with code as fallback) so that the breakdown matches the chapter and exercise order used elsewhere in the course.
- **US-4**: As a **Lector**, I want the Course Statistics view to reload automatically when I switch the selected academic period so that I can compare or review progress from previous periods.
- **US-5**: As a **Lector**, I want to filter Course Statistics by a **"Status on"** date and time—defaulting to now for the active period or the period end for past periods, with a quick reset action—so that I can inspect student progress as of any historical deadline or checkpoint.

---

## 3. Functional Requirements & Acceptance Criteria

### AC-1: Course Statistics Tab Visibility & Navigation
- **Given** an authenticated user viewing a course (`/courses/:courseId`)
- **When** the course contents have loaded
- **Then**:
  - The top-level **"Course statistics"** tab (`routerLink="/courses/:courseId/statistics"`) is rendered **if and only if** the user has the `lector` role (`userProfile.isLector()`) **and** the course has at least one assignment in any chapter or project (`hasAssignments`).
  - Students (and users without the `lector` role) do **not** see the Course statistics tab.
  - Clicking the tab navigates to `/courses/:courseId/statistics` and marks the tab as active.

### AC-2: Course Statistics API Retrieval, Optional Date Cutoff & Domain Progress Calculation
- **Given** an authenticated `lector` requesting `GET /api/courses/{courseId}/statistics` (with optional query parameters `periodId` and `date`)
- **When** the backend processes the request via `CourseController.GetCourseStatistics` ➔ `CourseService.GetCourseStatisticsAsync` ➔ `CourseProgressCalculator.CalculateProgress`
- **Then**:
  - If `date` (`DateTime?`) is provided, `CourseController` converts it to UTC (`date.Value.ToUniversalTime()`) and passes `dateUtc` to `CourseService.GetCourseStatisticsAsync(courseId, periodId, dateUtc)`.
  - `CourseService` queries `ITestResultRepository.GetLastTestResultsOfAssignmentsAsync(assignmentIds, dateUtc)`, which selects each student's latest `TestResult` per test with `CreateDateTime <= dateUtc` (or all latest `TestResult` records when `dateUtc` is `null`).
  - The response returns `200 OK` with a `CourseStatisticsModel` containing:
    - Course metadata: `courseId`, `courseCode`, `courseName`.
    - Course totals for the period (scoped to `Chapter` assignments): `totalAssignments` (count of all assignments across the course's chapters in that period) and `totalTests` (count of distinct tests across those assignments).
    - `students`: one `CourseStudentStatisticsModel` per student who has at least one latest `TestResult` (on or before `dateUtc` when provided) for any of those assignments (students with no submitted test results up to that cutoff are omitted; if `totalAssignments == 0`, `students` is empty).
    - For each student:
      - `studentId`, `firstName`, `lastName`, `fullName` (`"{firstName} {lastName}".Trim()`).
      - `assignmentsWorkedOn`: count of assignments in the course for which the student has at least one latest test result (on or before `dateUtc` when provided).
      - `totalPassedTests`: sum of passed latest tests belonging to each assignment's test set.
      - `totalTests`: equal to the course's `totalTests`.
      - `completionPercentage`: `Math.Round((double)totalPassedTests / totalTests * 100.0, 2)` when `totalTests > 0`, otherwise `0.0`.
      - Default student ordering from the API: `LastName` ascending, then `FirstName` ascending.
      - `chapters`: all chapters of the course in the period, each containing all its assignments with `assignmentId`, `code`, `description`, `numberOfPassedTests`, and `numberOfTests`.

### AC-3: Period Selection, Period-Aware Default "Status on" Date & Loading State
- **Given** a `lector` is on `/courses/:courseId/statistics`
- **When** the component initializes or the selected period changes in `PeriodProvider.period$`
- **Then**:
  - The `"Status on"` date (`selectedDate`) resets to the period's default and `isCustomDate` resets to `false`:
    - **Active period** (`period.isActive === true`, or when `period` / `period.until` is unavailable): `selectedDate` is set to the **current local date and time** (`new Date()`).
    - **Past / inactive period** (`period.isActive === false` and `period.until` is present): `selectedDate` is set to `new Date(period.until)`, normalized to **end-of-day (`23:59:59.999`)** whenever its local time component is `00:00:00.000` (since `Period.Until` in GUTS is stored as a calendar date at `00:00:00`, normalizing ensures submissions made on the final day of the period are included).
  - Expanded student accordion state (`expandedStudentIds`) is cleared when switching to a different period.
  - A loading overlay is shown while `GET /api/courses/{courseId}/statistics` (with `periodId` when `> 0` and `date=${selectedDate.toISOString()}`) is in flight.
  - On success, the view updates with the statistics for the selected period and `"Status on"` date.
  - On API error, the loading overlay is hidden and a toast error notification is displayed (`result.message || "Failed to load course statistics."`).

### AC-4: Overview Summary Cards, Right-Hand "Status on" Column & Context-Aware Empty State
- **Given** course statistics have loaded in `CourseStatisticsComponent`
- **When** the view renders
- **Then**:
  - A 4-column top header row (`row g-2 mb-3`) is displayed regardless of whether `model.students.length` is `0` or `> 0`:
    1. **Assignments** (`col-sm-6 col-md-3`): `model.totalAssignments`
    2. **Total tests** (`col-sm-6 col-md-3`): `model.totalTests`
    3. **Students with results** (`col-sm-6 col-md-3`): `model.students.length`
    4. **Status on** (`col-sm-6 col-md-3`): contains the `"Status on"` label, the `<app-ng-datetime>` date-time picker bound to `selectedDate` (matching Chapter Overview), and—when `isCustomDate === true`—a **Reset** action button.
  - If `model.students.length === 0`, the student table is hidden and an info alert is displayed:
    - When `isCustomDate === false`: `"No student test results have been submitted for this course in this period yet."`
    - When `isCustomDate === true`: `"No student test results had been submitted for this course by the selected date."`
  - If `model.students.length > 0`, the sortable student progress table is displayed.

### AC-5: Sortable Student Progress Table & Completion Progress Bar
- **Given** `model.students.length > 0`
- **When** the lector views and interacts with the student table
- **Then**:
  - The table displays columns: expand chevron, **Last name**, **First name**, **Assignments worked on** (`{assignmentsWorkedOn} / {totalAssignments}` badge), and **Course completion** (progress bar + `{completionPercentage}% ({totalPassedTests}/{totalTests})`).
  - Default sorting is **Last name** ascending (`asc`), with **First name** as tie-breaker.
  - Clicking an inactive column header sorts ascending on that column (`lastName`, `firstName`, `assignmentsWorkedOn`, or `completionPercentage`); clicking the active column header toggles between `asc` and `desc`.
  - Tie-breakers: `lastName` breaks ties by `firstName`; `firstName`, `assignmentsWorkedOn`, and `completionPercentage` break ties by `lastName`. Text comparisons are case-insensitive (`sensitivity: "base"`).
  - Column header icons indicate inactive (`bi-arrow-down-up text-muted`), ascending (`bi-sort-down text-primary`), and descending (`bi-sort-up-alt text-primary`).
  - The completion progress bar uses contextual color classes:
    - `>= 100%`: `bg-success`
    - `>= 50%` and `< 100%`: `bg-primary`
    - `> 0%` and `< 50%`: `bg-warning`
    - `0%`: `bg-secondary`

### AC-6: Expandable Student Accordion & Assignment Breakdown Display
- **Given** the student progress table is displayed
- **When** the lector clicks a student row (or presses `Enter` while focused on the row)
- **Then**:
  - The row toggles between collapsed (`bi-chevron-right`) and expanded (`bi-chevron-down`, `table-active`). Multiple student rows can be expanded independently at the same time.
  - When expanded, a detail card displays `"Assignment breakdown for {lastName} {firstName}"` followed by one section per chapter:
    - Chapter header displays the chapter's `description` (falling back to `code` if `description` is empty/whitespace).
    - If a chapter has no assignments, `"No assignments in this chapter."` is shown.
    - Otherwise, a nested table lists each assignment with:
      - **Assignment**: `code` (bold), followed by ` - {description}` when `description` is non-empty and differs from `code`.
      - **Green tests**: `{numberOfPassedTests} / {numberOfTests}`.
      - **Status** badge:
        - `numberOfTests === 0` ➔ `No tests` (`bg-secondary`)
        - `numberOfPassedTests === numberOfTests` ➔ `All passed` (`bg-success`)
        - `numberOfPassedTests > 0` ➔ `Partially passed` (`bg-warning text-dark`)
        - `numberOfPassedTests === 0` ➔ `0 passed` (`bg-danger`)

### AC-7: Chapter Sorting in Student Breakdown
- **Given** a course with multiple chapters whose `Description` order differs from their `Code` order (and/or chapters where `Description` is null, empty, or whitespace)
- **When** course progress is calculated by `CourseProgressCalculator` and rendered in an expanded student accordion in `CourseStatisticsComponent`
- **Then**:
  - Chapters are sorted using standard case-insensitive alphabetical ascending order (`StringComparer.OrdinalIgnoreCase` in .NET / `localeCompare` with `sensitivity: "base"` in Angular) by their effective display label: `Description` when non-empty/non-whitespace, otherwise `Code`.
  - When two chapters have the same effective display label, `Code` (standard case-insensitive alphabetical ascending) acts as the deterministic tie-breaker.

### AC-8: Assignment Sorting within Each Chapter
- **Given** a chapter with multiple assignments whose `Description` order differs from their `Code` order (and/or assignments where `Description` is null, empty, or whitespace)
- **When** course progress is calculated by `CourseProgressCalculator` and rendered in an expanded student accordion in `CourseStatisticsComponent`
- **Then**:
  - Assignments within each chapter are sorted using standard case-insensitive alphabetical ascending order (`StringComparer.OrdinalIgnoreCase` in .NET / `localeCompare` with `sensitivity: "base"` in Angular) by their effective display label: `Description` when non-empty/non-whitespace, otherwise `Code`.
  - When two assignments have the same effective display label, `Code` (standard case-insensitive alphabetical ascending) acts as the deterministic tie-breaker.
  - Note: Because `Assignment.Description` automatically formats positive numeric codes (e.g., `"1"` ➔ `"Assignment 1"`) when no explicit description is set, sorting by `Description` with `Code` fallback naturally uses the resolved `Assignment.Description` value (falling back to `Code` if still blank).

### AC-9: "Status on" Date-Time Filtering & Reset Interaction
- **Given** `CourseStatisticsComponent` has loaded for a course
- **When** the lector changes the `"Status on"` `<app-ng-datetime>` control or clicks **Reset**
- **Then**:
  - Selecting a new date/time in `<app-ng-datetime>` updates `selectedDate`, sets `isCustomDate = true`, displays the **Reset** button in the `"Status on"` card/column, and reloads course statistics via `CourseService.getCourseStatistics(courseId, periodId, selectedDate)`.
  - Currently expanded student accordion rows (`expandedStudentIds`) remain preserved across `"Status on"` date changes so a lector can inspect how an expanded student's breakdown changes across dates.
  - Clicking **Reset** restores `selectedDate` to the current period's default (`new Date()` when `selectedPeriod` is active or unset; end-of-day `selectedPeriod.until` when `selectedPeriod` is inactive), sets `isCustomDate = false` (hiding the **Reset** button), and reloads course statistics.

---

## 4. Domain Rules & Invariants

- **DR-1**: `CourseProgressCalculator.CalculateProgress(course, chapters, testResults)` enforces `Contracts.Require(course != null, "Course cannot be null.")`. Null `chapters` or `testResults` collections are safely treated as empty.
- **DR-2**: Only `Chapter` assignments (individual exercises) are included in `CourseProgressReport`; `Project` components are not part of per-student course statistics.
- **DR-3**: A student's `TotalPassedTests` only counts latest `TestResult` records (filtered to `CreateDateTime <= dateUtc` when a status cutoff is specified) where `Passed == true` and `TestId` belongs to the assignment's current `Tests` collection.
- **DR-4**: `CompletionPercentage` is rounded to 2 decimal places (`Math.Round(..., 2)`) and defaults to `0.0` when `TotalTests == 0`.
- **DR-5**: Canonical chapter ordering inside `CourseStudentProgress.Chapters` is standard case-insensitive alphabetical ascending (`StringComparer.OrdinalIgnoreCase`) by effective sort key `string.IsNullOrWhiteSpace(chapter.Description) ? (string)chapter.Code : chapter.Description`, then by `(string)chapter.Code`.
- **DR-6**: Canonical assignment ordering inside `CourseChapterProgress.Assignments` is standard case-insensitive alphabetical ascending (`StringComparer.OrdinalIgnoreCase`) by effective sort key `string.IsNullOrWhiteSpace(assignment.Description) ? assignment.Code : assignment.Description`, then by `assignment.Code`.

---

## 5. Authorization & Security Rules

- **Students**:
  - Do not see the "Course statistics" navigation tab in `CourseComponent`.
  - Direct navigation to `/courses/:courseId/statistics` triggers a client-side guard check in `CourseStatisticsComponent` that shows an error toast (`"Only lectors can view course statistics."`) and redirects to `/courses/:courseId`.
  - Direct API calls to `GET /api/courses/{courseId}/statistics` are rejected by `[Authorize(Policy = ApiConstants.LectorsOnlyPolicy)]` with `403 Forbidden`.
- **Lectors**:
  - Users holding the `lector` role are authorized to access `GET /api/courses/{courseId}/statistics` (including optional `periodId` and `date` query parameters) and view `/courses/:courseId/statistics`.
- **Administrators (without `lector` role)**:
  - `LectorsOnlyPolicy` requires the `lector` role specifically (non-lector admins receive `403 Forbidden`, matching current behavior).
- **Unauthenticated Users**:
  - Frontend route `/courses/:courseId/statistics` is protected by `authGuard` (redirects to `/login`).
  - API endpoint returns `401 Unauthorized`.

---

## 6. Edge Cases & Error Handling

| Scenario | Expected Behavior / Error Type | HTTP Status |
| :--- | :--- | :--- |
| `courseId < 1` on `GET /api/courses/{courseId}/statistics` | `CourseController` rejects invalid ID | `400 Bad Request` |
| `course` or `period` not found | Repository throws `DataNotFoundException`; controller returns NotFound | `404 Not Found` |
| `CalculateProgress` called with `null` `Course` | Throws `ContractException` (`Contracts.Require`) | N/A (Domain) |
| Authenticated non-lector accesses endpoint | Blocked by `LectorsOnlyPolicy` | `403 Forbidden` |
| Unauthenticated caller accesses endpoint | Blocked by JWT auth middleware | `401 Unauthorized` |
| `date` query parameter omitted (`null`) | Backend passes `dateUtc = null` and returns all latest test results in the period | `200 OK` |
| `date` query parameter provided with timezone offset or `Z` | Converted via `date.Value.ToUniversalTime()` and matched inclusively (`CreateDateTime <= dateUtc`) | `200 OK` |
| `"Status on"` set earlier than any student test run | API returns `students: []`; UI keeps `"Status on"` column + **Reset** button visible and renders `"No student test results had been submitted for this course by the selected date."` | `200 OK` |
| Past period has `until` stored at `00:00:00` (e.g. `2025-08-31T00:00:00`) | Frontend normalizes default `selectedDate` to `23:59:59.999` on that date so test runs submitted during the last day of the period are included | `200 OK` |
| Course has 0 chapters or 0 assignments | Returns `totalAssignments: 0`, `totalTests: 0`, `students: []`; UI shows empty-state alert | `200 OK` |
| Course has assignments with 0 tests (`totalTests == 0`) | `completionPercentage` is `0.0`; assignment status shows `No tests` badge | `200 OK` |
| Chapter has no `description` (`null` / `""` / whitespace) | Sorted by `code`; chapter heading in accordion falls back to `code` | `200 OK` |
| Assignment has no `description` (`null` / `""` / whitespace) | Sorted by `code`; assignment cell renders `code` only without ` - ` suffix | `200 OK` |
| Test results contain entries with `User == null` | Ignored during grouping in `CourseProgressCalculator` | `200 OK` |

---

## 7. Non-Functional & Quality Gate Requirements

- **Test Coverage**: Unit and integration tests must cover all new and modified lines and branches across `Guts.Application.Tests` (`CourseServiceTests`), `Guts.Infrastructure.Tests` (`TestResultDbRepositoryTests`), `Guts.Api.Tests` (`CourseControllerTests`), and `Guts.Web/ClientApp` (`course.service.spec.ts`, `coursestatistics.component.spec.ts`), satisfying the SonarCloud new-code coverage Quality Gate (`>= 80%`, targeting `~100%`).
- **Playwright E2E Coverage**: Update Playwright E2E scenarios in `Backoffice/Guts.Web/ClientApp/e2e/tests/course-statistics.spec.ts` (and Page Object `course-statistics.po.ts`) to verify `"Status on"` date filtering, the context-aware empty state, the **Reset** action, and period-switching default date behavior alongside existing overview/sorting/accordion tests.
- **Static Analysis & Security**: SonarCloud / SonarAnalyzer checks must pass with `0` open issues, `0` unreviewed security hotspots, and `0` ESLint errors.

---

## 8. Out of Scope

- Including Project components / team test results in Course Statistics (remains scoped to individual Chapter assignments).
- Exporting Course Statistics to CSV/Excel or filtering/searching students by name.
- Changing how `ChapterConverter`, `ProjectConverter`, or `TopicConverter` sort chapters/assignments in other endpoints outside Course Statistics.

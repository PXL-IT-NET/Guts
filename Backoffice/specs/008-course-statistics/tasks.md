# TDD Implementation Plan: Course Statistics Visualization, Breakdown Ordering & Status Date Filtering

- **Feature ID**: `008-course-statistics`
- **Specification**: [`spec.md`](./spec.md)
- **Technical Design**: [`design.md`](./design.md)

> **Instructions**: Follow Test-Driven Development (TDD) strictly. For each slice, write or update the failing unit test first, implement the production code to make it pass, and mark the checkbox (`[x]`) once verified.

---

## Phase 1: Domain Layer (`Guts.Domain.Tests` ➔ `Guts.Domain`)

- [x] **[T1.1]** `[AC-7, AC-8, DR-5, DR-6]` Write failing unit tests in `Backoffice/Guts.Domain.Tests/CourseAggregate/CourseProgressCalculatorTests.cs` covering:
  - Sorting chapters by `Description` (case-insensitive alphabetical ascending) when `Description` order differs from `Code` order.
  - Falling back to chapter `Code` when `Description` is `null`, empty, or whitespace, and breaking equal-description ties by `Code`.
  - Sorting assignments within each chapter by `Description` (case-insensitive alphabetical ascending) when `Description` order differs from `Code` order.
  - Falling back to assignment `Code` when `Description` is `null`, empty, or whitespace, and breaking equal-description ties by `Code`.
- [x] **[T1.2]** `[AC-7, AC-8, DR-5, DR-6]` Implement `GetSortKey(description, code)` and update chapter and assignment ordering in `Backoffice/Guts.Domain/CourseAggregate/CourseProgressCalculator.cs` using `StringComparer.OrdinalIgnoreCase` with `Code` tie-breaker.
- [x] **[T1.3]** Run `dotnet test Backoffice/Guts.Domain.Tests/Guts.Domain.Tests.csproj` and verify all tests pass.

---

## Phase 2: Application Layer (`Guts.Application.Tests` ➔ `Guts.Application`)

- [x] **[T2.1]** `[AC-2, DR-3]` Update `ICourseService.GetCourseStatisticsAsync` in `Backoffice/Guts.Application/Services/ICourseService.cs` to accept `DateTime? dateUtc = null`.
- [x] **[T2.2]** `[AC-2, DR-3]` Write failing unit tests in `Backoffice/Guts.Application.Tests/Services/CourseServiceTests.cs` verifying that `GetCourseStatisticsAsync` forwards `dateUtc` (both `null` and a specific UTC `DateTime`) to `ITestResultRepository.GetLastTestResultsOfAssignmentsAsync`.
- [x] **[T2.3]** `[AC-2, DR-3]` Update `CourseService.GetCourseStatisticsAsync` in `Backoffice/Guts.Application/Services/CourseService.cs` to pass `dateUtc` to `testResultRepository.GetLastTestResultsOfAssignmentsAsync(assignmentIds, dateUtc)`.
- [x] **[T2.4]** Run `dotnet test Backoffice/Guts.Application.Tests/Guts.Application.Tests.csproj` and verify all tests pass.

---

## Phase 3: Infrastructure Layer (`Guts.Infrastructure.Tests` ➔ `Guts.Infrastructure`)

- [x] **[T3.1]** `[AC-2, DR-3]` Add repository tests in `Backoffice/Guts.Infrastructure.Tests/Repositories/TestResultDbRepositoryTests.cs` verifying `GetLastTestResultsOfAssignmentsAsync` with historical `dateUtc` cutoffs (mid-timeline `_t1` returning earlier test statuses and omitting later users, pre-submission cutoff `< _t1` returning empty results, and `null` returning latest results).
- [x] **[T3.2]** Run `dotnet test Backoffice/Guts.Infrastructure.Tests/Guts.Infrastructure.Tests.csproj` and verify all tests pass.

---

## Phase 4: API Layer (`Guts.Api.Tests` ➔ `Guts.Api`)

- [x] **[T4.1]** `[AC-2]` Write failing unit tests in `Backoffice/Guts.Api.Tests/Controllers/CourseControllerTests.cs` covering `GetCourseStatistics` with `date = null` (passes `dateUtc: null`) and with a local/unspecified/UTC `date` query value (normalizes via `ToUniversalTime()` and forwards `dateUtc` to `ICourseService.GetCourseStatisticsAsync`).
- [x] **[T4.2]** `[AC-2]` Update `CourseController.GetCourseStatistics` in `Backoffice/Guts.Api/Controllers/CourseController.cs` to accept `[FromQuery] DateTime? date = null`, convert `date?.ToUniversalTime()`, and pass `dateUtc` to `courseService.GetCourseStatisticsAsync`.
- [x] **[T4.3]** Run `dotnet test Backoffice/Guts.Api.Tests/Guts.Api.Tests.csproj` and verify all tests pass.

---

## Phase 5: Frontend SPA (`Guts.Web/ClientApp`)

- [x] **[T5.1]** `[AC-6, AC-7, AC-8]` Write failing Jasmine unit tests in `Backoffice/Guts.Web/ClientApp/src/app/components/coursestatistics/coursestatistics.component.spec.ts` covering chapter/assignment description-first sorting and code fallback.
- [x] **[T5.2]** `[AC-6, AC-7, AC-8]` Implement `getSortedChapters`, `getSortedAssignments`, `getChapterTitle`, and `compareByDescriptionThenCode` in `CourseStatisticsComponent`.
- [x] **[T5.3]** `[AC-1, AC-4, AC-5, AC-6, AC-7, AC-8]` Initial Playwright E2E coverage for Course Statistics overview, sorting, and breakdown ordering.
- [x] **[T5.5]** `[AC-2, AC-3, AC-9]` Write failing Jasmine unit tests in `Backoffice/Guts.Web/ClientApp/src/app/services/course.service.spec.ts` verifying `getCourseStatistics(courseId, periodId, date)` URL query building (`courseId` only, `periodId` only, `Date` / string `date` only, and combined `periodId` + `date`), then implement in `course.service.ts`.
- [x] **[T5.6]** `[AC-3, AC-4, AC-9]` Write failing Jasmine unit tests in `Backoffice/Guts.Web/ClientApp/src/app/components/coursestatistics/coursestatistics.component.spec.ts` covering:
  - `resolveDefaultStatusDate`: active period (`new Date()`), past period at `00:00:00` normalized to `23:59:59.999`, past period with explicit non-midnight time preserved, and null/invalid `until` fallback.
  - Period switching in `PeriodProvider.period$`: resets `selectedDate` to period default, resets `isCustomDate` to `false`, clears `expandedStudentIds`, and reloads statistics.
  - `onStatusDateChange(date)`: updates `selectedDate`, sets `isCustomDate = true`, preserves `expandedStudentIds`, and reloads statistics with the chosen date.
  - `resetStatusDate()`: restores period default date, sets `isCustomDate = false` (hiding the **Reset** button), preserves `expandedStudentIds`, and reloads statistics.
  - Template rendering: 4th column `"Status on"` card (`<app-ng-datetime>` + conditional **Reset** button) visible even when `students` is empty, and context-aware empty-state alert message (`isCustomDate === false` vs `isCustomDate === true`).
- [x] **[T5.7]** `[AC-3, AC-4, AC-9]` Implement `"Status on"` signals, `resolveDefaultStatusDate`, `onStatusDateChange`, `resetStatusDate`, and template updates in `coursestatistics.component.ts` and `coursestatistics.component.html`.
- [x] **[T5.8]** `[AC-3, AC-4, AC-9]` Update Playwright E2E mocks, Page Object, and test suite (`e2e/mocks/course.mocks.ts`, `e2e/pages/course-statistics.po.ts`, `e2e/tests/course-statistics.spec.ts`) covering:
  - Changing `"Status on"` date in the 4th column, verifying `date=` query param, updated student progress while preserving expanded student accordion rows, custom-date empty state when filtering before any submissions, and clicking **Reset** to restore default results.
  - Switching to a past academic period and verifying `"Status on"` defaults to the past period's end date at `23:59`.
- [x] **[T5.9]** Run `npm run lint`, `npm test -- --watch=false`, `npm run build`, and Playwright E2E tests in `Backoffice/Guts.Web/ClientApp` and verify all pass.

---

## Phase 6: Final Verification & Quality Gate

- [x] **[T6.1]** Run full backend test suite: `dotnet test Backoffice/Guts.slnx`.
- [x] **[T6.2]** Run frontend production build, lint, unit tests, and Playwright E2E tests (`e2e/tests/course-statistics.spec.ts` and `e2e/tests/course-progress.spec.ts`).
- [x] **[T6.3]** Run SonarCloud analysis (`.\run-sonarqube.ps1 -UseSonarCloud` from `Backoffice/`), inspect per-file new-code coverage across backend and frontend, and ensure Quality Gate is `OK` (`>= 80%` targeting `~100%`, `0` open issues, `0` unreviewed hotspots).
- [x] **[T6.4]** Update `spec.md` and `design.md` status to `Implemented`.

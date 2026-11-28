# Technical Design: Course Statistics Visualization, Breakdown Ordering & Status Date Filtering

- **Feature ID**: `008-course-statistics`
- **Specification**: [`spec.md`](./spec.md)
- **Status**: `Implemented`

---

## 1. Architectural Overview

The Course Statistics feature spans the full GUTS Backoffice stack:

```mermaid
flowchart TD
    UI["Angular SPA: CourseStatisticsComponent\n(Overview Cards + 'Status on' NgDatetime + Student Accordion)"]
    Svc["Angular: CourseService.getCourseStatistics(courseId, periodId, date)"]
    API["Guts.Api: CourseController.GetCourseStatistics(courseId, periodId, date)\n➔ date?.ToUniversalTime() ➔ CourseConverter"]
    App["Guts.Application: CourseService.GetCourseStatisticsAsync(courseId, periodId, dateUtc)"]
    Infra["Guts.Infrastructure: TestResultDbRepository.GetLastTestResultsOfAssignmentsAsync(assignmentIds, dateUtc)"]
    Domain["Guts.Domain: CourseProgressCalculator.CalculateProgress(course, chapters, lastTestResults)"]

    UI --> Svc
    Svc -- "GET /api/courses/{courseId}/statistics?periodId=...&date=..." --> API
    API --> App
    App --> Infra
    App --> Domain
```

- **Pure Domain Calculation (`Guts.Domain`)**: `CourseProgressCalculator` remains a stateless, persistence-ignorant domain service enforcing curriculum ordering (`DR-5`, `DR-6`) and progress aggregation (`DR-1`–`DR-4`) over whatever point-in-time `TestResult` set is supplied.
- **Thin Use-Case Orchestration (`Guts.Application`)**: `CourseService.GetCourseStatisticsAsync` accepts an optional `DateTime? dateUtc = null` parameter and forwards it directly to `ITestResultRepository.GetLastTestResultsOfAssignmentsAsync(assignmentIds, dateUtc)` without introducing business branching.
- **Infrastructure Query (`Guts.Infrastructure`)**: `TestResultDbRepository.GetLastTestResultsOfAssignmentsAsync(int[] assignmentIds, DateTime? dateUtc)` already filters `TestResults` using `dateUtc == null || testresult.CreateDateTime <= dateUtc` before selecting each `(TestId, UserId)` group's latest `CreateDateTime`. No schema or EF migration changes are required.
- **API Endpoint (`Guts.Api`)**: `CourseController.GetCourseStatistics` accepts `[FromQuery] DateTime? date = null`, normalizes it to UTC via `date?.ToUniversalTime()` (matching `ChapterController` and `ProjectController`), and passes `dateUtc` to `ICourseService.GetCourseStatisticsAsync`.
- **Frontend SPA (`Guts.Web/ClientApp`)**: `CourseStatisticsComponent` renders `<app-ng-datetime>` and a conditional **Reset** button in the 4th column alongside the 3 overview summary cards, computes period-aware default timestamps (`now` for active periods; end-of-day `23:59:59.999` on `period.until` for past periods stored at `00:00:00`), preserves expanded student accordions across date changes, and displays a date-aware empty-state message when a custom cutoff precedes all submissions.

---

## 2. Domain Layer (`Guts.Domain`)

### Domain Service (`Guts.Domain/CourseAggregate/`)

- **Existing Type (Unchanged for Date Cutoff)**: `CourseProgressCalculator` (`Guts.Domain/CourseAggregate/CourseProgressCalculator.cs`) implementing `ICourseProgressCalculator`
  - Enforces `Contracts.Require(course != null, "Course cannot be null.")` (`DR-1`).
  - Sorts chapters and assignments case-insensitively by `Description` with `Code` fallback and `Code` tie-breaking (`DR-5`, `DR-6`).
  - Aggregates student pass counts and completion percentages over the supplied `IReadOnlyCollection<TestResult>` snapshot (`DR-2`–`DR-4`).
- **Supporting Read-Only Models (Unchanged)**: `CourseProgressReport`, `CourseStudentProgress`, `CourseChapterProgress`, `CourseAssignmentProgress`.

---

## 3. Application Layer (`Guts.Application`) — Use-Case Orchestration Only

> [!IMPORTANT]
> Zero domain logic allowed here. `CourseService` strictly coordinates repository loading, delegates progress calculation to `ICourseProgressCalculator`, and maps the domain report to DTOs.

### Repository Contracts (`Guts.Application/Repositories/`)
- **`ITestResultRepository`** (already declared):
  - `Task<IList<TestResult>> GetLastTestResultsOfAssignmentsAsync(int[] assignmentIds, DateTime? dateUtc);`

### Application Services (`Guts.Application/Services/`)
- **Interface**: `ICourseService` (`Guts.Application/Services/ICourseService.cs`)
  - Update signature (backwards-compatible optional parameter):
    ```csharp
    Task<CourseStatisticsDto> GetCourseStatisticsAsync(int courseId, int? periodId = null, DateTime? dateUtc = null);
    ```
- **Implementation**: `CourseService` (`Guts.Application/Services/CourseService.cs`)
  - Update `GetCourseStatisticsAsync(int courseId, int? periodId = null, DateTime? dateUtc = null)`:
    1. Loads `Course` via `ICourseRepository.GetByIdAsync(courseId)`.
    2. Resolves `Period` via `IPeriodRepository.GetPeriodAsync(periodId)`.
    3. Loads chapters with assignments and tests via `IChapterRepository.GetByCourseIdWithAssignmentsAndTestsAsync(courseId, period.Id)`.
    4. When `assignments.Count > 0`, loads latest test results on or before `dateUtc` via `ITestResultRepository.GetLastTestResultsOfAssignmentsAsync(assignmentIds, dateUtc)` (replacing hardcoded `null`).
    5. Delegates calculation to `ICourseProgressCalculator.CalculateProgress(course, [.. chapters], [.. lastTestResults])`.
    6. Maps `CourseProgressReport` to `CourseStatisticsDto`.

### DTOs (`Guts.Application/Dtos/`)
- `CourseStatisticsDto`, `CourseStudentStatisticsDto`, `CourseStudentChapterStatisticsDto`, `CourseStudentAssignmentStatisticsDto`: unchanged.

---

## 4. Infrastructure Layer (`Guts.Infrastructure`)

### EF Core Configuration & Migrations
- **Migration Required?**: `No`

### Repository Implementations (`Guts.Infrastructure/Repositories/`)
- **`TestResultDbRepository.GetLastTestResultsOfAssignmentsAsync(int[] assignmentIds, DateTime? dateUtc)`** (`Guts.Infrastructure/Repositories/TestResultDbRepository.cs`):
  - Existing LINQ query already filters `where assignmentIds.Contains(testresult.Test.AssignmentId) && (dateUtc == null || testresult.CreateDateTime <= dateUtc)`, groups by `{ TestId, UserId }` taking `Max(CreateDateTime)`, and eagerly loads `.Include(tr => tr.Test).Include(tr => tr.User).AsNoTracking()`.
  - Extend `TestResultDbRepositoryTests` in `Guts.Infrastructure.Tests` to explicitly cover non-null `dateUtc` cutoffs (mid-timeline cutoff `_t1`, pre-submission cutoff `< _t1`, and `null` latest).

---

## 5. API Layer (`Guts.Api`)

### REST Endpoints (`Guts.Api/Controllers/`)
- **Controller**: `CourseController` (`Guts.Api/Controllers/CourseController.cs`)
- **Endpoint**: `GET /api/courses/{courseId}/statistics`
- **Authorization**: `[Authorize(Policy = ApiConstants.LectorsOnlyPolicy)]`
- **Updated Action Signature & UTC Normalization**:
  ```csharp
  [HttpGet("{courseId}/statistics")]
  [Authorize(Policy = ApiConstants.LectorsOnlyPolicy)]
  [ProducesResponseType(typeof(CourseStatisticsModel), (int)HttpStatusCode.OK)]
  [ProducesResponseType((int)HttpStatusCode.BadRequest)]
  [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
  [ProducesResponseType((int)HttpStatusCode.NotFound)]
  public async Task<IActionResult> GetCourseStatistics(
      int courseId,
      [FromQuery] int? periodId = null,
      [FromQuery] DateTime? date = null)
  {
      if (courseId < 1)
      {
          return BadRequest();
      }

      DateTime? dateUtc = date?.ToUniversalTime();

      try
      {
          var statsDto = await courseService.GetCourseStatisticsAsync(courseId, periodId, dateUtc);
          var model = courseConverter.ToCourseStatisticsModel(statsDto);
          return Ok(model);
      }
      catch (DataNotFoundException)
      {
          return NotFound();
      }
  }
  ```
- **Response Model & Converter**: `CourseStatisticsModel` and `CourseConverter.ToCourseStatisticsModel` remain unchanged.

---

## 6. Frontend Layer (`Guts.Web/ClientApp`)

### Services & ViewModels (`src/app/services/`, `src/app/viewmodels/`)
- **Modified Service**: `CourseService.getCourseStatistics` (`src/app/services/course.service.ts`)
  - Signature:
    ```typescript
    public getCourseStatistics(
      courseId: number,
      periodId: number = 0,
      date?: Date | string | null,
    ): Observable<GetResult<ICourseStatisticsModel>>
    ```
  - Builds query parameters cleanly:
    - Includes `periodId=${periodId}` when `periodId > 0`.
    - Includes `date=${date instanceof Date ? date.toISOString() : encodeURIComponent(date)}` when `date` is non-null/non-empty (consistent with `TopicServiceBase.appendPeriodAndDateQuery`).
- **ViewModels**: `ICourseStatisticsModel` and child interfaces in `src/app/viewmodels/course.model.ts` remain unchanged.

### Components (`src/app/components/coursestatistics/`)
- **Modified Component**: `CourseStatisticsComponent` (`coursestatistics.component.ts` & `coursestatistics.component.html`)
  - **New Signals / Properties**:
    - `_selectedDate = signal<Date>(new Date())` with `public get/set selectedDate: Date`.
    - `_isCustomDate = signal<boolean>(false)` with `public get/set isCustomDate: boolean`.
  - **Period-Aware Default Date Resolution (`AC-3`)**:
    ```typescript
    public resolveDefaultStatusDate(period: IPeriodModel | null): Date {
      if (period && !period.isActive && period.until) {
        const untilDate = new Date(period.until);
        if (!Number.isNaN(untilDate.getTime())) {
          if (
            untilDate.getHours() === 0 &&
            untilDate.getMinutes() === 0 &&
            untilDate.getSeconds() === 0 &&
            untilDate.getMilliseconds() === 0
          ) {
            untilDate.setHours(23, 59, 59, 999);
          }
          return untilDate;
        }
      }
      return new Date();
    }
    ```
  - **Lifecycle & Event Handlers (`AC-3`, `AC-9`)**:
    - On `periodProvider.period$` emission:
      - `this.selectedPeriod = period;`
      - `this.selectedDate = this.resolveDefaultStatusDate(period);`
      - `this.isCustomDate = false;`
      - `this._expandedStudentIds.set(new Set());`
      - Calls `this.loadStatistics()` when `this.courseId > 0`.
    - `public onStatusDateChange(date: Date): void`:
      - Updates `this.selectedDate = date`, sets `this.isCustomDate = true`, and calls `this.loadStatistics()` while keeping `expandedStudentIds` intact.
    - `public resetStatusDate(): void`:
      - Restores `this.selectedDate = this.resolveDefaultStatusDate(this.selectedPeriod)`, sets `this.isCustomDate = false`, and calls `this.loadStatistics()` while keeping `expandedStudentIds` intact.
    - `public loadStatistics(): void`:
      - Calls `this.courseService.getCourseStatistics(this.courseId, periodId, this.selectedDate)`.
  - **Template Updates (`coursestatistics.component.html`, `AC-4`, `AC-9`)**:
    - Keep the 3 read-only summary metric cards (`card bg-light border-0 h-100` in `col-sm-6 col-md-3` each) and add the 4th column (`col-sm-6 col-md-3`) in the same `row g-2 mb-3`:
      - Uses `card bg-white border h-100 status-on-card` (keeping `.card.bg-light` scoped strictly to the 3 read-only overview stat cards while visually distinguishing the interactive filter control).
      - Header inside `card-body p-2`: `"Status on"` `<small class="text-muted">` label on the left and—when `isCustomDate` is `true`—a compact `<button type="button" class="btn btn-link btn-sm p-0 text-decoration-none" (click)="resetStatusDate()">Reset</button>` on the right.
      - Control: `<app-ng-datetime [date]="selectedDate" (dateChange)="onStatusDateChange($event)"></app-ng-datetime>` (using one-way `[date]` + explicit `(dateChange)` so programmatic period resets never trigger duplicate reloads).
    - Context-aware empty-state alert (`@if (model.students.length === 0)`):
      - `@if (isCustomDate)` ➔ `"No student test results had been submitted for this course by the selected date."`
      - `@else` ➔ `"No student test results have been submitted for this course in this period yet."`

### Testing Strategy (Frontend)
- **Unit Tests**:
  - `course.service.spec.ts`: verify `getCourseStatistics` query URL generation with `courseId` only, `periodId` only, `date` (`Date` and `string`) only, and both `periodId` + `date`.
  - `coursestatistics.component.spec.ts`: verify `resolveDefaultStatusDate` (active period, past period at `00:00:00` normalized to `23:59:59.999`, past period with explicit time preserved, invalid/null `until` fallback), `onStatusDateChange` (sets `isCustomDate = true`, preserves `expandedStudentIds`, reloads with new date), `resetStatusDate` (restores period default, sets `isCustomDate = false`, hides Reset button, reloads), period switch resetting custom date & clearing expanded accordions, and both empty-state alert messages.
- **Playwright E2E Tests**:
  - Update `e2e/mocks/course.mocks.ts`, `e2e/pages/course-statistics.po.ts`, and `e2e/tests/course-statistics.spec.ts` to test:
    - Filtering via the `"Status on"` picker in the 4th column (verifying `date=` query param, updated student progress while keeping an expanded accordion open, custom-date empty state when filtering before any submissions, and clicking **Reset** to restore full results).
    - Switching to a past academic period and verifying `"Status on"` defaults to the past period's end date (`23:59`).

---

## 7. Dependency Injection (`Guts.Bootstrapper`)

- No new classes require DI registration. Existing conventions in `Guts.Bootstrapper/StartUpExtensions.cs` automatically register `CourseService` (`ICourseService`), `TestResultDbRepository` (`ITestResultRepository`), and `CourseProgressCalculator` (`ICourseProgressCalculator`).

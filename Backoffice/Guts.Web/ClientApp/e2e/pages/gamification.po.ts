import { Locator, Page } from "@playwright/test";

export class CourseGamificationPage {
  readonly page: Page;
  readonly disabledAlert: Locator;
  readonly teacherDisabledBanner: Locator;
  readonly teacherPerspectiveBar: Locator;
  readonly studentPerspectiveSelect: Locator;
  readonly heroCard: Locator;
  readonly heroPseudonym: Locator;
  readonly tabWeeklySprint: Locator;
  readonly tabHallOfFame: Locator;
  readonly tabClassChampionship: Locator;
  readonly tabBadges: Locator;
  readonly tabTeacherControls: Locator;
  readonly hallOfFameProgression: Locator;
  readonly hallOfFameOvertakeCallout: Locator;
  readonly hallOfFameTableHeaders: Locator;
  readonly hallOfFameTableRows: Locator;
  readonly weeklySprintTableHeaders: Locator;
  readonly weeklySprintTableRows: Locator;
  readonly classPersonalContributionCallout: Locator;
  readonly yourClassBadge: Locator;
  readonly classChampionshipCards: Locator;
  readonly adminNewClassNameInput: Locator;
  readonly adminAddClassButton: Locator;
  readonly adminClassList: Locator;
  readonly badgeCards: Locator;
  readonly recentGainsAlert: Locator;

  constructor(page: Page) {
    this.page = page;
    this.disabledAlert = page.locator("#gamificationDisabledAlert");
    this.teacherDisabledBanner = page.locator("#teacherGamificationDisabledBanner");
    this.teacherPerspectiveBar = page.locator("#teacherStudentPerspectiveBar");
    this.studentPerspectiveSelect = page.locator("#studentPerspectiveSelect");
    this.heroCard = page.locator("app-course-gamification-hero");
    this.heroPseudonym = page.locator("app-course-gamification-hero h3");
    this.tabWeeklySprint = page.getByRole("button", { name: /Weekly Sprint/i });
    this.tabHallOfFame = page.getByRole("button", { name: /Course Hall of Fame/i });
    this.tabClassChampionship = page.getByRole("button", { name: /Class Championship/i });
    this.tabBadges = page.getByRole("button", { name: /Badges/i });
    this.tabTeacherControls = page.getByRole("button", { name: /Teacher Controls/i });
    this.hallOfFameProgression = page.locator("#hallOfFameTierProgression");
    this.hallOfFameOvertakeCallout = page.locator("#hallOfFameOvertakeCallout");
    this.hallOfFameTableHeaders = page.locator("app-course-gamification-hall-of-fame thead th");
    this.hallOfFameTableRows = page.locator("app-course-gamification-hall-of-fame tbody tr");
    this.weeklySprintTableHeaders = page.locator("app-course-gamification-sprint thead th");
    this.weeklySprintTableRows = page.locator("app-course-gamification-sprint tbody tr");
    this.classPersonalContributionCallout = page.locator("#classPersonalContributionCallout");
    this.yourClassBadge = page.locator("#yourClassBadge");
    this.classChampionshipCards = page.locator("app-course-gamification-class-championship .row > div > .card");
    this.adminNewClassNameInput = page.locator("#adminNewClassNameInput");
    this.adminAddClassButton = page.getByRole("button", { name: /Add Class/i });
    this.adminClassList = page.locator("app-course-gamification-admin .list-group-item");
    this.badgeCards = page.locator("app-course-gamification-badges .card.h-100");
    this.recentGainsAlert = page.locator("#recentGainsAlert");
  }

  async goto(courseId = 1) {
    await this.page.goto(`/courses/${courseId}/gamification`);
  }
}

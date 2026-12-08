import { NO_ERRORS_SCHEMA, SimpleChange } from "@angular/core";
import { ComponentFixture, TestBed } from "@angular/core/testing";
import { of } from "rxjs";
import { CourseGamificationHeroComponent } from "./course-gamification-hero.component";
import { GamificationService } from "../../services/gamification.service";
import { AuthService } from "../../services/auth.service";
import { ToastrService } from "ngx-toastr";
import { createToastrSpy } from "../../testing/test-helpers";
import { GetResult } from "../../util/result";
import { IStudentGamificationProfileModel } from "../../viewmodels/gamification.model";
import { UserProfile } from "../../viewmodels/user.model";

describe("CourseGamificationHeroComponent", () => {
  let component: CourseGamificationHeroComponent;
  let fixture: ComponentFixture<CourseGamificationHeroComponent>;
  let gamificationServiceSpy: jasmine.SpyObj<GamificationService>;
  let authServiceSpy: jasmine.SpyObj<AuthService>;
  let toastrSpy: jasmine.SpyObj<ToastrService>;

  const mockProfile: IStudentGamificationProfileModel = {
    userId: 5,
    firstName: "Alice",
    lastName: "Smith",
    courseId: 10,
    periodId: 1,
    showInLeaderBoard: true,
    usePseudonym: true,
    pseudonym: "PixelMage",
    avatar: "Wizard",
    classGroupId: 1,
    classGroupName: "1TIN-A",
    totalXp: 180,
    level: 3,
    levelTitle: "Logic Apprentice",
    currentWeeklyStreak: 2,
    bestWeeklyStreak: 4,
    isActiveThisWeek: true,
    totalGreenTests: 18,
    earnedBadges: [],
  };

  beforeEach(() => {
    gamificationServiceSpy = jasmine.createSpyObj<GamificationService>(
      "GamificationService",
      ["getProfile", "enroll"],
    );
    gamificationServiceSpy.getProfile.and.returnValue(
      of(GetResult.success(mockProfile)),
    );
    gamificationServiceSpy.enroll.and.returnValue(
      of(GetResult.success(mockProfile)),
    );

    const userProfile = new UserProfile();
    userProfile.id = 5;
    userProfile.email = "student@pxl.be";

    authServiceSpy = jasmine.createSpyObj<AuthService>("AuthService", [
      "getUserProfile",
    ]);
    authServiceSpy.getUserProfile.and.returnValue(of(userProfile));
    toastrSpy = createToastrSpy();

    TestBed.configureTestingModule({
      declarations: [CourseGamificationHeroComponent],
      providers: [
        { provide: GamificationService, useValue: gamificationServiceSpy },
        { provide: AuthService, useValue: authServiceSpy },
        { provide: ToastrService, useValue: toastrSpy },
      ],
      schemas: [NO_ERRORS_SCHEMA],
    });

    fixture = TestBed.createComponent(CourseGamificationHeroComponent);
    component = fixture.componentInstance;
    component.courseId = 10;
    fixture.detectChanges();
  });

  it("should create and load profile", () => {
    expect(component).toBeTruthy();
    expect(component.profile).toEqual(mockProfile);
    expect(gamificationServiceSpy.getProfile).toHaveBeenCalledWith(10, undefined);
  });

  it("should not call getProfile when profile input is already provided", () => {
    gamificationServiceSpy.getProfile.calls.reset();
    const testFixture = TestBed.createComponent(CourseGamificationHeroComponent);
    const testComponent = testFixture.componentInstance;
    testComponent.courseId = 10;
    testComponent.profile = mockProfile;
    testFixture.detectChanges();

    expect(gamificationServiceSpy.getProfile).not.toHaveBeenCalled();
  });

  it("should never call getProfile or emit profileLoaded when readOnly is true", () => {
    gamificationServiceSpy.getProfile.calls.reset();
    const testFixture = TestBed.createComponent(CourseGamificationHeroComponent);
    const testComp = testFixture.componentInstance;
    testComp.courseId = 10;
    testComp.readOnly = true;
    testComp.profile = null;
    spyOn(testComp.profileLoaded, "emit");

    testFixture.detectChanges();

    expect(gamificationServiceSpy.getProfile).not.toHaveBeenCalled();
    expect(testComp.profileLoaded.emit).not.toHaveBeenCalled();

    testComp.loadProfile();
    expect(gamificationServiceSpy.getProfile).not.toHaveBeenCalled();
    expect(testComp.profileLoaded.emit).not.toHaveBeenCalled();
  });

  it("should reload profile on ngOnChanges when profile is null and courseId/periodId change", () => {
    gamificationServiceSpy.getProfile.calls.reset();
    component.profile = null;
    component.ngOnChanges({
      courseId: new SimpleChange(10, 20, false),
    });
    expect(gamificationServiceSpy.getProfile).toHaveBeenCalled();

    gamificationServiceSpy.getProfile.calls.reset();
    component.profile = null;
    component.ngOnChanges({
      periodId: new SimpleChange(1, 2, false),
    });
    expect(gamificationServiceSpy.getProfile).toHaveBeenCalled();
  });

  it("should provide 40 distinct avatars and fallback icon for unknown avatar", () => {
    expect(component.availableAvatars).toHaveSize(40);
    const ids = new Set(component.availableAvatars.map((a) => a.id));
    expect(ids.size).toBe(40);
    const icons = new Set(component.availableAvatars.map((a) => a.icon));
    expect(icons.size).toBe(40);
    expect(component.getAvatarIcon("UnknownAvatar")).toBe("🐱");
  });

  it("should open settings modal and populate editModel", () => {
    component.openSettings();
    expect(component.showSettingsModal).toBeTrue();
    expect(component.editModel.pseudonym).toBe("PixelMage");
    expect(component.editModel.showInLeaderBoard).toBeTrue();
  });

  it("should save settings and emit updated profile or handle error", () => {
    spyOn(component.profileUpdated, "emit");
    component.openSettings();
    component.editModel.pseudonym = "NewHero";
    component.saveSettings();

    expect(gamificationServiceSpy.enroll).toHaveBeenCalled();
    expect(toastrSpy.success).toHaveBeenCalled();
    expect(component.showSettingsModal).toBeFalse();
    expect(component.profileUpdated.emit).toHaveBeenCalledWith(mockProfile);

    gamificationServiceSpy.enroll.and.returnValue(of({ success: false, message: "Save err" } as any));
    component.saveSettings();
    expect(toastrSpy.error).toHaveBeenCalledWith("Save err", "Error");
  });

  it("should update class group badge when saving settings with new class group", () => {
    component.classGroups = [{ id: 2, name: "1TIN-B", courseId: 10, periodId: 1 }];
    const updatedProfileWithoutName: IStudentGamificationProfileModel = {
      ...mockProfile,
      classGroupId: 2,
      classGroupName: undefined,
    };
    gamificationServiceSpy.enroll.and.returnValue(of(GetResult.success(updatedProfileWithoutName)));

    component.openSettings();
    component.editModel.classGroupId = 2;
    component.saveSettings();

    expect(component.profile?.classGroupName).toBe("1TIN-B");
    fixture.detectChanges();
    const badgeEl = fixture.nativeElement.querySelector(".badge.bg-secondary");
    expect(badgeEl.textContent.trim()).toBe("1TIN-B");
  });

  it("should have centering classes on the avatar element", () => {
    const avatarEl = fixture.nativeElement.querySelector(".rounded-circle");
    expect(avatarEl).toBeTruthy();
    expect(avatarEl.classList.contains("d-flex")).toBeTrue();
    expect(avatarEl.classList.contains("align-items-center")).toBeTrue();
    expect(avatarEl.classList.contains("justify-content-center")).toBeTrue();
    expect(avatarEl.classList.contains("mx-auto")).toBeTrue();
  });

  it("should display recent XP gains alert with event breakdown when recent gains exist", () => {
    component.profile = {
      ...mockProfile,
      recentGains: {
        totalXpGained: 150,
        previousVisitDate: "2026-10-20T10:00:00Z",
        events: [
          { description: "Completed assignment bonus", xpEarned: 50, createdAt: "2026-10-22T10:05:00Z" },
          { description: "Made 10 tests green", xpEarned: 100, createdAt: "2026-10-22T10:00:00Z" },
        ],
      },
    };
    fixture.detectChanges();

    const alertEl = fixture.nativeElement.querySelector("#recentGainsAlert");
    expect(alertEl).toBeTruthy();
    expect(alertEl.textContent).toContain("+150 XP earned since your last visit");
    expect(alertEl.textContent).toMatch(/Last visited on \d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/);
    expect(alertEl.textContent).toContain("Completed assignment bonus");
    expect(alertEl.textContent).toContain("Made 10 tests green");
    expect(alertEl.textContent).toContain("+100 XP");
  });

  it("should display no recent gains info when visited before but 0 XP gained", () => {
    component.profile = {
      ...mockProfile,
      recentGains: {
        totalXpGained: 0,
        previousVisitDate: "2026-10-20T10:00:00Z",
        events: [],
      },
    };
    fixture.detectChanges();

    const infoEl = fixture.nativeElement.querySelector("#noRecentGainsInfo");
    expect(infoEl).toBeTruthy();
    expect(infoEl.textContent).toContain("Last leaderboard visit");
    expect(infoEl.textContent).toMatch(/Last leaderboard visit: \d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/);
  });

  it("should display pseudonym when usePseudonym is true", () => {
    component.profile = {
      ...mockProfile,
      usePseudonym: true,
      pseudonym: "PixelMage",
    };
    fixture.detectChanges();

    const nameEl = fixture.nativeElement.querySelector("h3");
    expect(nameEl.textContent.trim()).toBe("PixelMage");
  });

  it("should display firstname and lastname or fallback to email when usePseudonym is false", () => {
    component.profile = {
      ...mockProfile,
      usePseudonym: false,
      firstName: "Alice",
      lastName: "Smith",
    };
    fixture.detectChanges();

    const nameEl = fixture.nativeElement.querySelector("h3");
    expect(nameEl.textContent.trim()).toBe("Alice Smith");

    component.profile = {
      ...mockProfile,
      usePseudonym: false,
      firstName: "",
      lastName: "",
    };
    expect(component.getDisplayName()).toBe("student@pxl.be");

    component.readOnly = true;
    component.profile = {
      ...mockProfile,
      userId: 42,
      usePseudonym: false,
      firstName: "",
      lastName: "",
      pseudonym: "",
    };
    expect(component.getDisplayName()).toBe("Student_42");

    component.profile = null;
    expect(component.getDisplayName()).toBe("");
  });

  it("should hide settings button and prevent opening settings when readOnly is true", () => {
    component.profile = mockProfile;
    component.readOnly = true;
    fixture.detectChanges();

    const settingsBtn = fixture.nativeElement.querySelector("#openSettingsBtn");
    expect(settingsBtn).toBeNull();

    const badge = fixture.nativeElement.querySelector("#teacherPerspectiveBadge");
    expect(badge).toBeTruthy();

    component.openSettings();
    expect(component.showSettingsModal).toBeFalse();
  });

  it("should display retroactive XP adjustment notice only when present", () => {
    expect(fixture.nativeElement.querySelector("#retroactiveXpAdjustmentAlert")).toBeNull();

    component.profile = {
      ...mockProfile,
      retroactiveXpAdjustment: {
        xpReclaimed: 150,
        adjustedAt: "2026-12-08T08:00:00Z",
      },
    };
    fixture.detectChanges();

    const alert = fixture.nativeElement.querySelector("#retroactiveXpAdjustmentAlert");
    expect(alert).toBeTruthy();
    expect(alert.textContent).toContain("150 XP");
  });

  it("should open How XP & Badges Work modal from info button without exposing exact authenticity thresholds", () => {
    component.config = {
      courseId: 10,
      isGamificationEnabled: true,
      isWeeklyStreakEnabled: true,
      isLeaderboardEnabled: true,
      isClassCompetitionEnabled: true,
      isTeamSynergyEnabled: true,
      isBadgesEnabled: true,
      requireAuthenticCompletion: true,
    };
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector("#xpInfoModal")).toBeNull();
    const infoBtn: HTMLButtonElement | null = fixture.nativeElement.querySelector("#openXpInfoModalBtn");
    expect(infoBtn).toBeTruthy();
    infoBtn?.click();
    fixture.detectChanges();

    const modal: HTMLElement | null = fixture.nativeElement.querySelector("#xpInfoModal");
    expect(modal).toBeTruthy();
    expect(modal?.textContent).toContain("How XP & Badges Work");
    expect(modal?.textContent).toContain("+10 XP / test");
    expect(modal?.textContent).toContain("Authentic Completion Bonus");
    expect(modal?.textContent).toContain("Achievement Badges & Bonus XP");

    const overtakeItem: HTMLElement | null = fixture.nativeElement.querySelector("#xpInfoOvertakeItem");
    expect(overtakeItem).toBeTruthy();
    expect(overtakeItem?.textContent).toContain("Overtaking in the Hall of Fame");
    expect(overtakeItem?.textContent).toContain("+4 XP");
    expect(overtakeItem?.textContent).toContain("+6 XP/day");
    expect(overtakeItem?.textContent).toContain("new personal best rank");

    const authSection: HTMLElement | null = fixture.nativeElement.querySelector("#xpInfoAuthenticSection");
    expect(authSection).toBeTruthy();
    const authText = authSection?.textContent ?? "";
    expect(authText).toContain("When is an assignment completed authentically?");
    expect(authText).toContain("before you start");
    expect(authText).toContain("multiple test runs");
    expect(authText).toContain("time investment");
    expect(authText).not.toContain("5 min");
    expect(authText).not.toContain("10 min");
    expect(authText).not.toContain("2 runs");

    // Hides authentic completion section and switches bonus labels when disabled in course config
    component.config = { ...component.config, requireAuthenticCompletion: false };
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#xpInfoAuthenticSection")).toBeNull();
    expect(fixture.nativeElement.querySelector("#xpInfoModal")?.textContent).not.toContain("Authentic Completion Bonus");
    expect(fixture.nativeElement.querySelector("#xpInfoModal")?.textContent).toContain("Completion Bonus");

    // Closes on Escape key
    component.onEscapeKey();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#xpInfoModal")).toBeNull();

    // Also renders in readOnly teacher perspective mode and closes via footer button
    component.readOnly = true;
    fixture.detectChanges();
    const teacherInfoBtn: HTMLButtonElement | null = fixture.nativeElement.querySelector("#openXpInfoModalBtn");
    expect(teacherInfoBtn).toBeTruthy();
    teacherInfoBtn?.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#xpInfoModal")).toBeTruthy();

    const closeBtn: HTMLButtonElement | null = fixture.nativeElement.querySelector("#closeXpInfoModalBtn");
    closeBtn?.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#xpInfoModal")).toBeNull();
  });

  it("should show compact baseline tip at the bottom of Hero only when authentic completion is not disabled", () => {
    component.config = null;
    fixture.detectChanges();

    const defaultTip: HTMLElement | null = fixture.nativeElement.querySelector("#heroBaselineTip");
    expect(defaultTip).toBeTruthy();
    const tipText = defaultTip?.textContent ?? "";
    expect(tipText).toContain("Run all tests once before you start working on an exercise");
    expect(tipText).not.toContain("10 min");
    expect(tipText).not.toContain("2 runs");
    expect(tipText).not.toContain("5 min");

    component.config = {
      courseId: 10,
      isGamificationEnabled: true,
      isWeeklyStreakEnabled: true,
      isLeaderboardEnabled: true,
      isClassCompetitionEnabled: true,
      isTeamSynergyEnabled: true,
      isBadgesEnabled: true,
      requireAuthenticCompletion: true,
    };
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#heroBaselineTip")).toBeTruthy();

    component.config = { ...component.config, requireAuthenticCompletion: false };
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector("#heroBaselineTip")).toBeNull();
  });
});

import { ComponentFixture, TestBed } from "@angular/core/testing";
import {
  ActivatedRoute,
  convertToParamMap,
  ParamMap,
  provideRouter,
} from "@angular/router";
import { BehaviorSubject } from "rxjs";
import { LoginSessionStatusComponent } from "./login-session-status.component";

describe("LoginSessionStatusComponent", () => {
  let queryParamMap$: BehaviorSubject<ParamMap>;
  let fixture: ComponentFixture<LoginSessionStatusComponent>;

  beforeEach(async () => {
    queryParamMap$ = new BehaviorSubject(convertToParamMap({ status: "success" }));

    await TestBed.configureTestingModule({
      imports: [LoginSessionStatusComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            queryParamMap: queryParamMap$.asObservable(),
            snapshot: { queryParamMap: queryParamMap$.value },
          },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(LoginSessionStatusComponent);
    fixture.detectChanges();
  });

  it("should render success message and dashboard link when status is success", () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector("h2")?.textContent).toContain("Login Successful");
    expect(el.querySelector('[data-testid="session-success-alert"]')?.textContent).toContain(
      "test results will now be sent to the GUTS system",
    );
    const dashboardLink = el.querySelector('[data-testid="go-to-dashboard-link"]');
    expect(dashboardLink?.getAttribute("href")).toBe("/home");
    expect(el.querySelector('[data-testid="session-cancelled-alert"]')).toBeNull();
  });

  it("should render cancelled message and back-to-login link when status is cancelled", () => {
    queryParamMap$.next(convertToParamMap({ status: "cancelled" }));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector("h2")?.textContent).toContain("Login Session Cancelled");
    expect(el.querySelector('[data-testid="session-cancelled-alert"]')?.textContent).toContain(
      "test results will not be sent",
    );
    expect(el.querySelector('[data-testid="back-to-login-link"]')?.getAttribute("href")).toBe(
      "/login",
    );
    expect(el.querySelector('[data-testid="go-to-dashboard-link"]')?.getAttribute("href")).toBe(
      "/home",
    );
  });
});

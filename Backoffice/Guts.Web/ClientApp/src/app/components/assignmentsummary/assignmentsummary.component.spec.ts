import { NO_ERRORS_SCHEMA } from "@angular/core";
import { ComponentFixture, TestBed } from "@angular/core/testing";
import { Router } from "@angular/router";
import {
  createActivatedRouteProvider,
  createRouterSpy,
} from "../../testing/test-helpers";
import { AssignmentSummaryModel } from "../../viewmodels/assignmentsummary.model";
import { AssignmentSummaryComponent } from "./assignmentsummary.component";

describe("AssignmentSummaryComponent", () => {
  let component: AssignmentSummaryComponent;
  let fixture: ComponentFixture<AssignmentSummaryComponent>;
  let routerSpy: jasmine.SpyObj<Router>;

  beforeEach(() => {
    routerSpy = createRouterSpy();
    TestBed.overrideComponent(AssignmentSummaryComponent, {
      set: { template: "" },
    });
    TestBed.configureTestingModule({
      declarations: [AssignmentSummaryComponent],
      schemas: [NO_ERRORS_SCHEMA],
      providers: [
        createActivatedRouteProvider(),
        { provide: Router, useValue: routerSpy },
      ],
    });
    fixture = TestBed.createComponent(AssignmentSummaryComponent);
    component = fixture.componentInstance;
    component.courseId = 3;
    component.topicCode = "Topic1";
    component.model.assignmentId = 7;
  });

  it("navigateToDetail should navigate to chapter testresults when topicType is chapter", () => {
    component.topicType = "chapter";

    component.navigateToDetail();

    expect(routerSpy.navigate).toHaveBeenCalledWith(
      ["courses", 3, "chapters", "Topic1", "testresults"],
      { queryParams: { assignmentId: 7 } },
    );
  });

  it("navigateToDetail should navigate to project testresults when topicType is project", () => {
    component.topicType = "project";

    component.navigateToDetail();

    expect(routerSpy.navigate).toHaveBeenCalledWith(
      ["courses", 3, "projects", "Topic1", "testresults"],
      { queryParams: { assignmentId: 7 } },
    );
  });

  it("showNonAuthenticBadge should be true only when isAuthentic is false", () => {
    component.model = new AssignmentSummaryModel({
      assignmentId: 7,
      code: "Ex1",
      description: "Exercise 1",
      numberOfTests: 2,
      numberOfPassedTests: 2,
      numberOfFailedTests: 0,
      numberOfUsers: 1,
      tests: [],
      isAuthentic: false,
    });
    expect(component.showNonAuthenticBadge).toBeTrue();

    component.model = new AssignmentSummaryModel({
      ...component.model,
      isAuthentic: true,
    });
    expect(component.showNonAuthenticBadge).toBeFalse();

    component.model = new AssignmentSummaryModel({
      ...component.model,
      isAuthentic: null,
    });
    expect(component.showNonAuthenticBadge).toBeFalse();
  });
});


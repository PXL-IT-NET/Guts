import { Component, Input, ChangeDetectionStrategy } from "@angular/core";
import { ChartOptions } from "chart.js";
import { AssignmentSummaryModel } from "../../viewmodels/assignmentsummary.model";
import { ActivatedRoute, Router } from "@angular/router";

@Component({
  standalone: false,
  selector: "assignment-summary",
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: "./assignmentsummary.component.html",
})
export class AssignmentSummaryComponent {
  @Input()
  public model: AssignmentSummaryModel;

  @Input()
  public topicType: string;

  @Input()
  public topicCode: string;

  @Input()
  public courseId: number;

  public chartOptions: ChartOptions<"doughnut"> = {};

  constructor(
    private readonly router: Router,
    private readonly route: ActivatedRoute,
  ) {
    this.model = new AssignmentSummaryModel();
    this.courseId = 0;
    this.topicType = "";
    this.topicCode = "";
  }

  public get showNonAuthenticBadge(): boolean {
    return this.model.isAuthentic === false;
  }

  public navigateToDetail(): void {
    if (this.topicType === "chapter") {
      void this.router.navigate(
        ["courses", this.courseId, "chapters", this.topicCode, "testresults"],
        {
          queryParams: { assignmentId: this.model.assignmentId },
        },
      );
    } else if (this.topicType === "project") {
      void this.router.navigate(
        ["courses", this.courseId, "projects", this.topicCode, "testresults"],
        {
          queryParams: { assignmentId: this.model.assignmentId },
        },
      );
    }
  }
}

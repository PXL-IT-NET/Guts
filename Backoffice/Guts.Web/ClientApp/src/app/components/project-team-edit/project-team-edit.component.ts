import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import {
  Component,
  Input,
  OnInit,
  Optional,
  ChangeDetectionStrategy,
  DestroyRef,
  inject,
  signal,
} from "@angular/core";
import {
  ITeamDetailsModel,
  ITeamMemberModel,
} from "../../viewmodels/team.model";
import { BsModalRef } from "ngx-bootstrap/modal";
import {
  FormGroup,
  FormControl,
  Validators,
  AbstractControl,
} from "@angular/forms";
import { forkJoin, Observable } from "rxjs";
import { ProjectService, ProjectTeamAssessmentService } from "../../services";
import { ProjectAssessmentService } from "../../services/project.assessment.service";
import { PostResult } from "../../util/result";
import { ProjectAssessmentModel } from "../../viewmodels/projectassessment.model";
import { ToastrService } from "ngx-toastr";

@Component({
  standalone: false,
  selector: "app-project-team-edit",
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: "./project-team-edit.component.html",
})
export class ProjectTeamEditComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  @Input() public courseId: number;
  @Input() public projectCode: string;

  private readonly _team = signal<ITeamDetailsModel>({} as ITeamDetailsModel);
  @Input()
  public get team(): ITeamDetailsModel {
    return this._team();
  }
  public set team(v: ITeamDetailsModel) {
    this._team.set(v);
  }

  private readonly _loading = signal<boolean>(false);
  public get loading(): boolean {
    return this._loading();
  }
  public set loading(v: boolean) {
    this._loading.set(v);
  }

  private readonly _incompleteAssessments = signal<ProjectAssessmentModel[]>(
    [],
  );
  public get incompleteAssessments(): ProjectAssessmentModel[] {
    return this._incompleteAssessments();
  }
  public set incompleteAssessments(v: ProjectAssessmentModel[]) {
    this._incompleteAssessments.set(v);
  }

  private readonly _openedAssessments = signal<ProjectAssessmentModel[]>([]);
  public get openedAssessments(): ProjectAssessmentModel[] {
    return this._openedAssessments();
  }

  private readonly _hasPeerInclusionChanges = signal<boolean>(false);
  public get hasPeerInclusionChanges(): boolean {
    return this._hasPeerInclusionChanges();
  }

  private readonly initialPeerIdsByAssessment = new Map<number, number[]>();

  public editTeamForm: FormGroup<{
    name: FormControl<string | null>;
  }>;

  constructor(
    public readonly modalRef: BsModalRef,
    private readonly projectService: ProjectService,
    private readonly toastr: ToastrService,
    @Optional()
    private readonly projectAssessmentService?: ProjectAssessmentService,
    @Optional()
    private readonly projectTeamAssessmentService?: ProjectTeamAssessmentService,
  ) {}

  ngOnInit() {
    this.editTeamForm = new FormGroup({
      name: new FormControl<string | null>(null, Validators.required),
    });

    this.editTeamForm.patchValue(this.team);
    this.initialPeerIdsByAssessment.clear();
    this._hasPeerInclusionChanges.set(false);
    this.loadIncompleteAssessments();
  }

  private loadIncompleteAssessments() {
    if (
      !this.projectAssessmentService ||
      !this.projectTeamAssessmentService ||
      !this.courseId ||
      !this.projectCode ||
      !this.team?.id ||
      !this.team?.members?.length
    ) {
      return;
    }

    const projectDetails$ = this.projectService.getProjectDetails?.(
      this.courseId,
      this.projectCode,
    );
    if (!projectDetails$) {
      return;
    }

    projectDetails$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((projectResult) => {
        if (!projectResult?.success || !projectResult.value?.id) {
          return;
        }
        this.projectAssessmentService
          .getAssessmentsOfProject(projectResult.value.id)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((assessmentsResult) => {
            if (!assessmentsResult?.success) {
              return;
            }
            const openedAssessments = assessmentsResult.value.filter(
              (a) => a.isAfterOpenOn,
            );
            this._openedAssessments.set([]);
            this.incompleteAssessments = [];
            openedAssessments.forEach((assessment) => {
              this.refreshAssessmentStatus(assessment);
            });
          });
      });
  }

  private refreshAssessmentStatus(assessment: ProjectAssessmentModel) {
    if (!this.projectTeamAssessmentService || !this.team?.id) {
      return;
    }
    this.projectTeamAssessmentService
      .getStatusOfProjectTeamAssessment(assessment.id, this.team.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((statusResult) => {
        if (statusResult?.success) {
          assessment.teamStatus = statusResult.value;
          this.initialPeerIdsByAssessment.set(assessment.id, [
            ...(statusResult.value.peerIds || []),
          ]);
          this._openedAssessments.update((current) => {
            const withoutCurrent = current.filter(
              (a) => a.id !== assessment.id,
            );
            return [...withoutCurrent, assessment].sort((a, b) => a.id - b.id);
          });
          this._incompleteAssessments.update((current) => {
            const withoutCurrent = current.filter(
              (a) => a.id !== assessment.id,
            );
            if (!assessment.teamStatus.isComplete) {
              return [...withoutCurrent, assessment].sort(
                (a, b) => a.id - b.id,
              );
            }
            return withoutCurrent;
          });
          this.updateHasPeerInclusionChanges();
        }
      });
  }

  public getManageableAssessmentsForMember(
    member: ITeamMemberModel,
  ): ProjectAssessmentModel[] {
    return this._openedAssessments().filter((assessment) => {
      if (!assessment.teamStatus?.isComplete) {
        return true;
      }
      const initialPeerIds =
        this.initialPeerIdsByAssessment.get(assessment.id) || [];
      return !initialPeerIds.includes(member.userId);
    });
  }

  public isPeerIncluded(
    assessment: ProjectAssessmentModel,
    member: ITeamMemberModel,
  ): boolean {
    return assessment.teamStatus?.peerIds?.includes(member.userId) ?? false;
  }

  public togglePeerInclusion(
    assessment: ProjectAssessmentModel,
    member: ITeamMemberModel,
    isIncluded: boolean,
  ) {
    if (!assessment.teamStatus) {
      return;
    }
    const currentPeerIds = assessment.teamStatus.peerIds || [];
    if (isIncluded && !currentPeerIds.includes(member.userId)) {
      assessment.teamStatus.peerIds = [...currentPeerIds, member.userId];
    } else if (!isIncluded) {
      assessment.teamStatus.peerIds = currentPeerIds.filter(
        (id) => id !== member.userId,
      );
    }
    this._openedAssessments.update((list) => [...list]);
    this._incompleteAssessments.update((list) => [...list]);
    this.updateHasPeerInclusionChanges();
  }

  private updateHasPeerInclusionChanges() {
    this._hasPeerInclusionChanges.set(
      this.getPendingPeerInclusionChanges().length > 0,
    );
  }

  private getPendingPeerInclusionChanges(): {
    assessment: ProjectAssessmentModel;
    member: ITeamMemberModel;
    isIncluded: boolean;
    reopensCompleted: boolean;
  }[] {
    const changes: {
      assessment: ProjectAssessmentModel;
      member: ITeamMemberModel;
      isIncluded: boolean;
      reopensCompleted: boolean;
    }[] = [];

    for (const assessment of this._openedAssessments()) {
      const initialPeerIds =
        this.initialPeerIdsByAssessment.get(assessment.id) || [];
      for (const member of this.team.members || []) {
        const initiallyIncluded = initialPeerIds.includes(member.userId);
        const currentlyIncluded = this.isPeerIncluded(assessment, member);
        if (initiallyIncluded !== currentlyIncluded) {
          changes.push({
            assessment,
            member,
            isIncluded: currentlyIncluded,
            reopensCompleted: Boolean(
              assessment.teamStatus?.isComplete && currentlyIncluded,
            ),
          });
        }
      }
    }

    return changes;
  }

  private buildPeerInclusionConfirmMessage(
    changes: {
      assessment: ProjectAssessmentModel;
      member: ITeamMemberModel;
      isIncluded: boolean;
      reopensCompleted: boolean;
    }[],
  ): string {
    const lines: string[] = [
      `You are about to change peer inclusion for team '${this.team.name}':`,
    ];

    for (const change of changes) {
      const action = change.isIncluded ? "include" : "exclude";
      const suffix = change.reopensCompleted
        ? " (reopens completed assessment)"
        : "";
      lines.push(
        `- '${change.assessment.description}': ${action} ${change.member.name}${suffix}`,
      );
    }

    const hasInclusions = changes.some((c) => c.isIncluded);
    const hasCompletedReopens = changes.some((c) => c.reopensCompleted);
    const hasExclusions = changes.some((c) => !c.isIncluded);

    lines.push("");
    if (hasCompletedReopens) {
      lines.push(
        "• Reopening a completed assessment preserves all existing peer evaluations and marks the assessment as incomplete so teammates can evaluate the newly included peer(s) and the newly included peer(s) can evaluate everyone.",
      );
    }
    if (hasInclusions && !hasCompletedReopens) {
      lines.push(
        "• Including a peer means that team members who have already submitted the assessment form will need to edit and save their evaluation again to assess the newly included peer(s).",
      );
    }
    if (hasExclusions) {
      lines.push(
        "• Excluding a peer will permanently delete all peer evaluations already saved by or for that peer in the assessment. If all remaining included peers have already evaluated each other, the team assessment will automatically be marked as completed and locked.",
      );
    }

    lines.push("", "Are you sure you want to save these changes?");
    return lines.join("\n");
  }

  onSubmit() {
    if (this.editTeamForm.invalid) return;

    const pendingChanges = this.getPendingPeerInclusionChanges();
    if (
      pendingChanges.length > 0 &&
      !confirm(this.buildPeerInclusionConfirmMessage(pendingChanges))
    ) {
      return;
    }

    const inclusionRequests: Observable<PostResult>[] = this
      .projectTeamAssessmentService
      ? pendingChanges.map((change) =>
          this.projectTeamAssessmentService.setPeerInclusion(
            change.assessment.id,
            this.team.id,
            change.member.userId,
            change.isIncluded,
          ),
        )
      : [];

    const requests: Observable<PostResult>[] = [];
    if (!this.editTeamForm.pristine || inclusionRequests.length === 0) {
      //copy form values to team model
      Object.assign(this.team, this.editTeamForm.getRawValue());
      requests.push(
        this.projectService.updateTeam(
          this.courseId,
          this.projectCode,
          this.team,
        ),
      );
    }
    requests.push(...inclusionRequests);

    this.loading = true;
    forkJoin(requests)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((results: PostResult[]) => {
        this.loading = false;
        const failedResult = results.find((r) => !r.success);
        if (!failedResult) {
          this.modalRef.hide();
        } else {
          this.toastr.error(
            failedResult.message || "unknown error",
            inclusionRequests.length > 0 && this.editTeamForm.pristine
              ? "Could not update peer inclusion"
              : "Could not update team",
          );
        }
      });
  }

  public removeFromTeam(member: ITeamMemberModel) {
    let confirmMessage =
      "Are you sure you want to remove '" +
      member.name +
      "' from '" +
      this.team.name +
      "'? All test results and incomplete peer assessments of this member will also be deleted. Completed peer assessments will remain unchanged.";
    if (confirm(confirmMessage)) {
      this.loading = true;
      this.projectService
        .removeFromTeam(
          this.courseId,
          this.projectCode,
          this.team.id,
          member.userId,
        )
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((result: PostResult) => {
          this.loading = false;
          if (result.success) {
            //remove member from team
            this.team = {
              ...this.team,
              members: this.team.members.filter(
                (m) => m.userId !== member.userId,
              ),
            };
            this.incompleteAssessments.forEach((assessment) =>
              this.refreshAssessmentStatus(assessment),
            );
          } else {
            this.toastr.error(
              result.message || "unknown error",
              "Could not remove user from team",
            );
          }
        });
    }
  }

  public isInvalid(formControl: AbstractControl): boolean {
    return formControl.invalid && (formControl.dirty || formControl.touched);
  }
}

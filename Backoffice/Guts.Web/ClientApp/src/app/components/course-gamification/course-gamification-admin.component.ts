import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnInit,
  OnChanges,
  SimpleChanges,
  ChangeDetectionStrategy,
  computed,
  signal,
} from "@angular/core";
import { finalize } from "rxjs";
import { GamificationService } from "../../services/gamification.service";
import { ToastrService } from "ngx-toastr";
import {
  ICourseGamificationConfigModel,
  ICourseClassGroupModel,
  IRetroactiveAuthenticityReclaimPreviewModel,
} from "../../viewmodels/gamification.model";

@Component({
  selector: "app-course-gamification-admin",
  templateUrl: "./course-gamification-admin.component.html",
  changeDetection: ChangeDetectionStrategy.OnPush,
  standalone: false,
})
export class CourseGamificationAdminComponent implements OnInit, OnChanges {
  @Input() public courseId: number = 0;
  @Input() public periodId?: number;

  @Output() public classesChanged = new EventEmitter<void>();
  @Output() public configChanged = new EventEmitter<ICourseGamificationConfigModel>();
  @Output() public reclaimApplied = new EventEmitter<void>();

  public readonly reclaimPreview = signal<IRetroactiveAuthenticityReclaimPreviewModel | null>(null);
  public readonly reclaimAction = signal<"preview" | "apply" | null>(null);
  public readonly reclaimLoading = computed(() => this.reclaimAction() !== null);

  private readonly _config = signal<ICourseGamificationConfigModel | null>(null);
  public get config(): ICourseGamificationConfigModel | null {
    return this._config();
  }
  public set config(v: ICourseGamificationConfigModel | null) {
    this._config.set(v);
  }

  private readonly _classGroups = signal<ICourseClassGroupModel[]>([]);
  public get classGroups(): ICourseClassGroupModel[] {
    return this._classGroups();
  }
  public set classGroups(v: ICourseClassGroupModel[]) {
    this._classGroups.set(v);
  }

  private readonly _newClassName = signal<string>("");
  public get newClassName(): string {
    return this._newClassName();
  }
  public set newClassName(v: string) {
    this._newClassName.set(v);
  }

  private readonly _loading = signal<boolean>(false);
  public get loading(): boolean {
    return this._loading();
  }
  public set loading(v: boolean) {
    this._loading.set(v);
  }

  constructor(
    private readonly gamificationService: GamificationService,
    private readonly toastr: ToastrService,
  ) {}

  public ngOnInit(): void {
    this.loadAdminData();
  }

  public ngOnChanges(changes: SimpleChanges): void {
    if ((changes["courseId"] && !changes["courseId"].firstChange) ||
        (changes["periodId"] && !changes["periodId"].firstChange)) {
      this.loadAdminData();
    }
  }

  public loadAdminData(): void {
    if (this.courseId <= 0) return;
    this.loading = true;

    this.gamificationService.getConfig(this.courseId).subscribe((res) => {
      if (res.success && res.value) {
        this.config = res.value;
      }
    });

    this.gamificationService.getClasses(this.courseId, this.periodId).subscribe((res) => {
      this.loading = false;
      if (res.success && res.value) {
        this.classGroups = res.value;
      }
    });
  }

  public saveConfig(): void {
    if (!this.config || this.courseId <= 0) return;
    this.gamificationService.updateConfig(this.courseId, this.config).subscribe((res) => {
      if (res.success && res.value) {
        this.config = res.value;
        this.toastr.success("Gamification configuration saved.", "Success");
        this.configChanged.emit(res.value);
      } else {
        this.toastr.error(res.message || "Failed to update configuration.", "Error");
      }
    });
  }

  public addClass(): void {
    if (!this.newClassName?.trim() || this.courseId <= 0) return;
    this.gamificationService.addClass(this.courseId, this.newClassName.trim(), this.periodId).subscribe((res) => {
      if (res.success && res.value) {
        this.classGroups = [...this.classGroups, res.value];
        this.newClassName = "";
        this.toastr.success("Class group added.", "Success");
        this.classesChanged.emit();
      } else {
        this.toastr.error(res.message || "Failed to add class.", "Error");
      }
    });
  }

  public deleteClass(classGroupId: number): void {
    if (!confirm("Are you sure you want to delete this class group?")) return;
    this.gamificationService.deleteClass(this.courseId, classGroupId).subscribe((res) => {
      if (res.success) {
        this.classGroups = this.classGroups.filter((g) => g.id !== classGroupId);
        this.toastr.success("Class group deleted.", "Success");
        this.classesChanged.emit();
      } else {
        this.toastr.error(res.message || "Failed to delete class.", "Error");
      }
    });
  }

  public previewAuthenticityReclaim(): void {
    if (this.courseId <= 0 || this.reclaimLoading()) return;
    this.reclaimAction.set("preview");
    this.gamificationService
      .previewAuthenticityReclaim(this.courseId, this.periodId)
      .pipe(finalize(() => this.reclaimAction.set(null)))
      .subscribe((res) => {
        if (res.success && res.value) {
          this.reclaimPreview.set(res.value);
        } else {
          this.toastr.error(
            res.message || "Failed to preview authentic completion audit.",
            "Error",
          );
        }
      });
  }

  public applyAuthenticityReclaim(): void {
    if (this.courseId <= 0 || this.reclaimLoading()) return;
    this.reclaimAction.set("apply");
    this.gamificationService
      .applyAuthenticityReclaim(this.courseId, this.periodId)
      .pipe(finalize(() => this.reclaimAction.set(null)))
      .subscribe((res) => {
        if (res.success && res.value) {
          this.reclaimPreview.set(res.value);
          this.toastr.success(
            `Reclaimed ${res.value.totalXpToReclaim} XP across ${res.value.affectedStudentsCount} student(s).`,
            "XP Adjusted",
          );
          this.reclaimApplied.emit();
        } else {
          this.toastr.error(
            res.message || "Failed to apply retroactive XP adjustment.",
            "Error",
          );
        }
      });
  }
}


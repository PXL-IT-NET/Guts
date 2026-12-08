import { ChangeDetectionStrategy, Component, computed, inject } from "@angular/core";
import { toSignal } from "@angular/core/rxjs-interop";
import { ActivatedRoute, RouterLink } from "@angular/router";
import { map } from "rxjs";

@Component({
  standalone: true,
  imports: [RouterLink],
  selector: "app-login-session-status",
  templateUrl: "./login-session-status.component.html",
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginSessionStatusComponent {
  private readonly route = inject(ActivatedRoute);

  private readonly statusParam = toSignal(
    this.route.queryParamMap.pipe(map((params) => params.get("status"))),
    { initialValue: this.route.snapshot.queryParamMap.get("status") },
  );

  public readonly isCancelled = computed(() => this.statusParam() === "cancelled");
}

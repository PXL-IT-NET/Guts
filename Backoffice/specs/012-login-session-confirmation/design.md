# Technical Design: IDE Login Session Confirmation Pages

- **Feature ID**: `012-login-session-confirmation`
- **Specification**: [`spec.md`](./spec.md)
- **Status**: `Implemented`

---

## 1. Frontend Architecture (`Guts.Web/ClientApp`)

### Routing (`src/app/app-routing.module.ts`)
- Add lazy-loaded standalone route:
  - `path: "login-session-status"` -> `LoginSessionStatusComponent` (no `authGuard`).

### Components
1. **`LoginSessionStatusComponent`** (`src/app/components/login-session-status/login-session-status.component.ts` & `.html`):
   - Standalone Angular component (`standalone: true`, `ChangeDetectionStrategy.OnPush`).
   - Reads `status` query parameter from `ActivatedRoute` (`"cancelled"` vs `"success"` default).
   - Renders a centered Bootstrap card consistent with `LectorVerificationSentComponent`.
2. **`LoginComponent`** (`src/app/components/login/login.component.ts`):
   - In `handleLoginResult(result)`: when `result.success` is `true`, if `this.model.loginSessionPublicIdentifier?.trim()`, navigates to `["/login-session-status"]` with `{ queryParams: { status: "success" } }`; otherwise navigates to `["/"]`.
   - In `cancelSession()`: upon `cancelLoginSession(...)` completion, navigates to `["/login-session-status"]` with `{ queryParams: { status: "cancelled" } }`.

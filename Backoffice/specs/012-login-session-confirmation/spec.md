# Specification: IDE Login Session Confirmation Pages

- **Feature ID**: `012-login-session-confirmation`
- **Status**: `Implemented`
- **Created**: `2026-12-08`

---

## 1. Context & Problem Statement

When students or teachers run monitored tests from their IDE (`DotNetClient` or `JavaClients`), the IDE opens `/login?s=<loginSessionPublicIdentifier>` in the browser to authenticate the CLI/IDE login session. Previously, submitting or cancelling `/login?s=...` redirected the browser to `/home`, leaving users unsure whether their IDE test results were transmitted or cancelled.

This feature redirects session-based logins and cancellations to a dedicated confirmation view (`/login-session-status`) in the Angular SPA that clearly informs the user of the outcome, lets them safely close the tab to return to their IDE, and offers convenient secondary navigation.

---

## 2. User Stories & Actors

- **Actors**: `Student`, `Lector (Teacher)`
- **US-1 (Session Login Confirmation)**: As an IDE user authenticating via `/login?s=<sessionId>`, I want to be redirected to a clear confirmation page stating that my login was successful and my test results will now be sent to the GUTS system, so I know I can close the tab and return to my IDE.
- **US-2 (Session Login Cancellation Confirmation)**: As an IDE user who clicks Cancel on `/login?s=<sessionId>`, I want to be redirected to a clear cancellation confirmation page stating that the login session was cancelled and test results will not be sent.

---

## 3. Functional Requirements & Acceptance Criteria

### AC-1: Session Login Success Redirect
- **Given** a user visits `/login?s=<loginSessionPublicIdentifier>` (non-empty `s` query parameter)
- **When** login succeeds (`result.success == true`)
- **Then** the user is navigated to `/login-session-status?status=success`, displaying:
  - A success heading (`Login Successful`),
  - A message stating that the login was successful and the test results will now be sent to the GUTS system,
  - Guidance that the user can close the browser tab and return to their IDE,
  - A secondary `"Go to GUTS Dashboard"` link to `/home`.

### AC-2: Normal Login Unchanged
- **Given** a user visits `/login` without a session query parameter `s`
- **When** login succeeds (`result.success == true`)
- **Then** the user is navigated to `/` (`/home`) as before.

### AC-3: Session Login Cancel Redirect
- **Given** a user visits `/login?s=<loginSessionPublicIdentifier>`
- **When** the user clicks **Cancel**
- **Then** `authService.cancelLoginSession(s)` is invoked and the user is navigated to `/login-session-status?status=cancelled`, displaying:
  - A cancellation heading (`Login Session Cancelled`),
  - A message stating that the login session was cancelled and test results will not be sent to the GUTS system,
  - Guidance that the user can close the browser tab and return to their IDE,
  - Links back to `/login` and `/home`.

---

## 4. Authorization & Security Rules
- `/login-session-status` does not require `authGuard` so both the signed-in success state and the unauthenticated cancelled state render cleanly without redirect loops.

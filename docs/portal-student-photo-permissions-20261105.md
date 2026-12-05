# Student creation photo permissions and outstanding-note shortcut

Implemented **locally on 5 November 2026** after the user's request, then separately authorized and **deployed to Erebor in the midnight run on 6 November**. See [production evidence and recovery](production-student-photo-permissions-20261106.md). The original local implementation did not access the VM/Erebor. The existing dirty working tree was preserved; no commit/push was requested.

## Add student

Admin → Students → Add student now includes the existing two independent permission choices directly beneath the child's name:

- Private photos for the child's linked family.
- Inclusion in group photos shared with other school families.

Both start unchecked. Selecting either reveals the permission record/source field (nonblank, at most 500 characters) and the explicit school-record verification checkbox. These describe permission already held by the school; creating a portal account does not grant photo permission. Leaving both unchecked creates no permission record and keeps both audiences blocked.

The optional `initialPhotoPermission` payload is accepted only when creating a student, with `expectedVersion: 0`. Student details, teacher/parent links, permission and the ordinary photo-permission audit save in **one database transaction**. Failure rolls back all of them. The same permission-writing logic is reused by the existing photo screen, preserving administrator checks, actor/time/source evidence, audience separation and version checks. Older create requests remain valid. Ordinary edits to existing students leave photo permissions unchanged; the photo-screen controls remain available for later changes/revocations.

Existing tables/functions are reused: **no migration, seed, bootstrap, password/account reset or permission backfill is needed**. Private photo access, admin review, 16:00 release and weekly expiry rules remain in place. A later deployment needs both the new API and frontend.

![New student photo choices](portal-designs/student-photo-permissions/add-student-20261105.png)

## Today shortcut

“Need teacher attention” is now a keyboard-accessible link with hover/focus styling, an arrow and a phone-sized touch target. It opens `/portal/admin/daily-notes?status=outstanding&date=YYYY-MM-DD` using the overview's displayed school date. It remains available when the count is zero. The existing outstanding filter includes Not started, Draft and Changes requested; no counting/review/release rule changed.

![Clickable Today summary](portal-designs/student-photo-permissions/today-20261105.png)

## Verification

- Full PostgreSQL-backed backend suite: **252 passed, zero skipped/failed**. Five new HTTP tests cover default-denied permissions, independent audience choices, source/actor/version/audit, linked teachers/parents, atomic rollback for invalid verification/source, create-only scope, preservation on later edits, role and CSRF boundaries. All five were rerun successfully after a test assertion cleanup.
- Focused frontend checks: **37 passed**. Full frontend suite: **220 passed**. Added cases cover unchecked defaults, required evidence/verification, audience payloads, preserving input after failures, keeping existing edits separate, and the shortcut date/status including zero count.
- Production frontend build passes. No service-worker/runtime/dependency changes were required.
- Actual local API/Angular browser check used the existing fictional Morgan Local Preview admin. Clicked the Today summary and confirmed Outstanding notes, the correct date and matching student rows. Checked new-student defaults, conditional evidence/verification and desktop layout. No student/permission was submitted in the browser; integration tests used temporary/rollback-isolated records. No email/push was sent.

## Local review

Frontend: <http://localhost:4200/portal/admin/students/new>. Development API: loopback port 5222, dedicated `knowledgevine_local` database. The existing fictional local preview admin is signed into the in-app tab. The form was left with both choices unchecked. Screenshots contain fictional local records only.

For this preview process, account mail uses private Preview mode, contact delivery is disabled, photo cleanup and notification workers are stopped and real notification sending is disabled using process environment overrides. No private configuration files or SMTP credentials were changed. Existing local records/passwords are preserved.

To review: open Add student; select the sharing covered by the school's permission; enter its source and confirm verification; select teachers/parents as usual and save once. Existing students' permissions remain managed on the photo screen. Click Today → Need teacher attention to see the filtered notes list.

The user subsequently authorized Erebor deployment for **6 November 2026 at 00:00 SAST**. The exact frozen API/frontend was deployed in that scheduled run, with a fresh restore-verified encrypted backup, preserved live data/media/keys and GOTR/shared services unchanged. See [actual production results](production-student-photo-permissions-20261106.md) and [the original schedule](production-student-photo-permissions-20261106-plan.md). Six PWA upgrade tests against the prior live build also pass. No VM deployment was requested. Future deployments need fresh authorization.

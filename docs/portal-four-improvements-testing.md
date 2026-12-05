# Four portal improvements — 19 October 2026

Scope: password eye controls, multiple teachers, scheduled parent availability and an admin daily-note overview. These were initially authorized for the testing VM only. The user's later production authorization was completed in [release `20261019-104724`](production-portal-20261019.md), together with the daily-care checklist. The VM history below remains unchanged.

## What changed

1. **Passwords:** New password and Confirm new password each have an independent eye control on setup/reset. Both start hidden. Showing a password does not submit the form or change its value. The controls work with keyboard and touch and have accessible Show/Hide names.
2. **Teachers:** Admin can select multiple active, setup-complete teachers on a student. They share one note per student/school date. Either may save, submit or correct it. The first author stays recorded, the last editor is attributed, and an outdated version cannot overwrite a newer save. Removing/deactivating one teacher removes only that teacher's links; reactivation does not restore them automatically.
3. **16:00 release:** A new submission becomes available at 16:00 South African time on its **submission day**, including a note for an earlier date. After 16:00, new submissions are immediately available. Correcting an unreleased note keeps its original release time. Correcting an already released note is immediately visible. Parent feeds and individual-note requests enforce the server timestamp; there is no email/push delivery task or read receipt. Open, online parent/admin views refresh at the release boundary.
4. **Daily notes:** This is the admin landing screen. It shows enrolled students, all assigned teachers and Not started / Draft / Awaiting 16:00 / Released to parents. Use the date, student/teacher search and status filter. The submitted/outstanding/released/awaiting counts refer to the selected day's full enrolled roster; the visible-row count follows filters. Released means available in the portal, not read by a parent.

## Try it on the VM

Open [the testing portal](http://127.0.0.1:8803/portal/login) and use your existing admin password.

1. On **Daily notes**, check today's roster, change the status filter and select an earlier date. Future dates are rejected. Open a student's name to manage that student.
2. On **Students**, open a student, select two ready teachers and save. Pending/inactive accounts cannot be newly assigned. Sign in as each assigned teacher: the same student/date must show the same saved note.
3. Save a draft: admin should show Draft and parents should see nothing. Submit before 16:00: admin/teacher should show awaiting release, with parents still unable to retrieve it. At 16:00, reopen/refresh the parent view (an open online view also refreshes at the boundary). Check a new submission after 16:00 appears immediately.
4. Repeat with a note dated yesterday: submission time, rather than the date selected in the note editor, determines its release deadline.
5. Correct a released note as the other assigned teacher. Parents should see the correction immediately; the original author stays the same. Open the same note in two teacher windows and save in one first: the second stale save should ask you to compare/reload.
6. Remove one teacher and check that teacher loses access while the other remains assigned. Deactivating one teacher should preserve the other person's assignments.
7. Open a valid setup or password-reset link. Toggle each eye independently and confirm fields start masked and match the typed values. Do not replace your own password merely to inspect the buttons. Existing 24-hour, single-use setup/reset rules remain unchanged.

Parents still see only the current South African calendar year's notes for their linked enrolled children. Leaving school or removing a parent link revokes access immediately. The 30-minute inactivity timeout is unchanged.

## Verification

- 141 PostgreSQL-backed backend tests passed, including exact 15:59:59/16:00 boundaries, late/backdated notes, pre/post-release corrections, assignment readiness/deactivation, two-teacher conflicts, parent direct-note privacy and admin-only statuses.
- 119 frontend tests passed, including independent eye controls, multiple teacher selection and dashboard status/filter rendering.
- Production build passed; all 5 production service-worker tests passed. Private notes remain online-only and are excluded from service-worker caches.
- VM release `improvements-20261019-103017` is deployed and verified. All 72 files match through VM port 8083 and laptop port 8803; nine deep links, same-origin database readiness, private 401/no-store and service-worker scope/revalidation checks pass.
- Real VM API tests covered migrated assignments and older shared-note visibility, both teachers opening the same note, a second-teacher correction, stale save rejection, all four dashboard statuses, pending parent feed/direct-note/SQL-helper exclusion, assignment readiness and removal/deactivation. No real email was sent. The VM clock was not changed; exact release-time boundaries were tested with isolated test clocks locally.
- Desktop and 390px browser checks verified dashboard totals/search/outstanding filters, two selected teachers, awaiting-release wording, parent withholding/released correction attribution and independent keyboard/touch password eye controls. Password values were not changed during browser review.
- Five disposable accounts, four students, three notes and private test invitation/credential files were removed. Every preexisting application-table fingerprint and original teacher mapping matches the baseline after projecting out the changed schema columns. Password/account records, persisted keys, settings, database container and host services match. API/web alone were recreated; runtime versions/ports were retained.
- The first cutover caught settings ownership that prevented the non-root API from reading its configuration. Automatic rollback restored the prior build and schema; data preservation was verified. The corrected image uses `COPY --chown=1654:1654` and passed the final checks. The host publish files also retain their original settings modes so the existing root Dockerfile remains compatible. Environment comparisons normalize ordering and verify values against the unchanged Compose/env files and original images. No Erebor, production or GOTR access occurred.

## Database and compatibility

Migration `20261019080654_SharedTeachersAndDailyRelease` copies existing assignments into `student_teachers` before removing the old student column. It adds `daily_updates.release_at`. Already shared notes receive `release_at = shared_at`, retaining visibility and all original note text, versions, authors and timestamps.

The schema has four migrations, twelve public tables including migration history, sixteen functions and six triggers. Released earlier migration resources remain unchanged. The admin API retains the old single-teacher request shape for older clients, but rejects such edits for a student who already has multiple teachers so an older screen cannot silently discard links. Reload the portal after updating it.

The reverse migration refuses to discard multiple assignments or release waiting notes early. Retain the previous API/web images and assets plus the KnowledgeVine-only database recovery dump. Any later rollback needs a fresh check for writes made since deployment; do not blindly replace current records with the dump.


## Deployed screenshots

These screens use disposable fictional accounts/children; those records have been removed.

![Admin daily-note overview on the VM](portal-designs/four-improvements/admin-daily-notes-vm.jpg)

[Phone dashboard](portal-designs/four-improvements/admin-daily-notes-phone-vm.jpg) · [Multiple teachers](portal-designs/four-improvements/multiple-teachers-vm.jpg) · [Phone teacher editor](portal-designs/four-improvements/teacher-pending-phone-vm.jpg) · [Password eye controls](portal-designs/four-improvements/password-eyes-phone-vm.jpg)

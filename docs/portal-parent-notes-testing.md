# Parent notes: implementation and testing

22 October 2026. The user approved the [parent-to-teacher note concept](portal-parent-notes-proposal.md) and explicitly authorised local implementation and deployment to the testing VM. The user subsequently authorised production deployment after passing tests; that release has its own preservation and recovery record.

## Behaviour implemented

- Parents use **Note to the teacher** for a linked, enrolled child. The accessible dialog displays the child's name and server-calculated delivery date, accepts up to 500 characters of plain text, and confirms a saved note only after the API succeeds. Escape/backdrop/Cancel preserve a dirty draft until explicit discard. Drafts remain in the current tab only; private data is never written to local/session storage or PWA caches.
- Delivery is **the next weekday in Africa/Johannesburg**. Thursday goes to Friday; Friday/weekend notes go to Monday. The form explicitly states that school holidays are not automatically excluded; no school-calendar feature or email/push/WhatsApp notification was added.
- The sender sees Scheduled, Awaiting review, Reviewed or Cancelled, with original target/submission dates. Reviewed shows the teacher and review time. Parents see only their own notes, including when another parent is linked to the same child.
- The teacher worklist has a parent-note panel above its student list. It shows due/overdue notes for enrolled students currently assigned to the signed-in teacher. Its date is today's school date, independently of the date selected for daily reports. New scheduled messages become due on the next load/refresh, with a school-midnight refresh and a one-minute visible-page refresh for already-open dashboards.
- **Mark reviewed** is explicit. One acknowledgement removes the note from every assigned teacher's outstanding queue. Reviewed history retains the first reviewer and timestamp. Reviewing does not certify that a requested task was completed. Unreviewed notes carry forward.
- The sender can cancel an unreviewed note after inline confirmation. Review/cancel operations are serialised with database locks and version checks; retries retain the first completed decision. Sent text, student, sender and original dates are immutable. Changes are a cancellation/new message or a later follow-up.
- Admin has a **Parent notes** navigation entry with read-only To review, Reviewed notes, Scheduled and All history views. Inactive students leave live due/scheduled queues; retained historical records remain accessible in history.
- Parent history includes records sent, reviewed or cancelled during the current school calendar year, plus still-outstanding older messages so they cannot vanish at New Year. Departure/unlinking ends parent access; teacher reassignment/deactivation is rechecked on reads and writes. Current-year acknowledgement of a prior-year outstanding note remains visible.
- Incoming parent notes are independent of daily-report admin approval/16:00 publication. No changes were made to those existing rules.

## Data and security

The ninth additive migration, `20261022120856_ParentTeacherMessages`, adds `parent_notes`, three indexes, restricted foreign keys, check constraints and database functions/trigger. Existing application rows are not rewritten. Each row stores a client request UUID, student, sender, message, server-derived target/submission dates, optional reviewer/time or cancellation time, and concurrency version.

The same request UUID is reused after uncertain delivery. The API resolves it within the current sender's access and returns the already-saved message instead of creating another row. A changed delivery date returns 409 and retains the draft for explicit resubmission. Review/cancel operations lock the active actor, student, current relationship and message in a consistent order. A second acknowledgement returns the original reviewer instead of overwriting it. A cancel/review race preserves whichever decision committed first.

All routes enforce their Parent/Teacher/Admin policy, current account readiness and relationships; all mutations require antiforgery validation. Sends have a per-account rate limit of 12 per minute, an 8 KB request limit, and a 500-character message limit. Reads are bounded to 20 rows with pagination and no-store responses. UI text uses Angular interpolation, without HTML rendering.

Database rules independently derive the timestamp/next-weekday date, validate active parent links/teacher assignments, prevent early review, protect immutable message/audit fields and prevent runtime deletion. Provisioning helpers retain the restricted runtime permissions for this table. The database owner remains responsible for any separately reviewed retention operation.

The privacy notice now has a **new immutable version**, `privacy-2026-10-22-v1`, describing parent-authored messages, review/cancellation metadata and recipient boundaries. The previous `privacy-2026-10-21-v1` resource remains available, and prior agreement records/text/hashes are untouched. Parent terms are unchanged. Initial parent setup uses the new notice version; existing accounts are not assigned invented new acceptances.

## Local verification

- All **201 backend tests** pass, including the new HTTP/PostgreSQL/date cases. They cover school-midnight/weekend/year boundaries; scheduling and overdue carry-forward; shared teachers and first-reviewer preservation; cancellation/review ordering; duplicate request IDs; changed dates; same-child parent isolation; removed assignments, unlinking and departure; role/CSRF/content validation; database immutability/deletion rules; current-year history and bounded pagination.
- All **181 frontend tests** pass, including the real form-submit button regression, server-date display, length validation, uncertain retry payload/UUID preservation, stale dates, offline/expiry handling, status/history/cancellation and read-only admin views. The production build passes without budget warnings.
- The production service-worker suite passes **five checks** for scope, private-data exclusion, offline behaviour and safe update navigation.
- Actual local desktop/390px browser checks pass: dialog focus/layout/no horizontal overflow; real send/save confirmation; scheduled items excluded from the teacher queue; explicit acknowledgement removes a due card and appears in sender history with teacher/time; cancellation; historical report date leaves today's reminders visible; read-only admin overview; no browser console errors. Screenshots use a guarded, temporary fictional account/child and messages. No real email was sent; those fixture records are removed afterwards.
- The local migration preserved fingerprints of every preexisting application table. The feature has no dependency on another client's database or server.

## How to try it on the VM

1. Open the VM portal and sign in with your existing admin account. Choose **Parent notes** to see the overview and its status/history filters.
2. Use existing test teacher/parent accounts or create fictional accounts through Accounts and the development invitation preview. Complete each account's password setup, then link both to an enrolled test student. Real invitation emails are not necessary for the VM test.
3. As the parent, open the child's portal and choose **Note to the teacher**. Check the displayed date, send a short reminder, and check Scheduled and its submission time. Sending a Friday/weekend note should display Monday.
4. On the displayed delivery day, the assigned teacher sees the note above their students. Choose **Mark reviewed**. It leaves To review, remains under Reviewed notes, and the parent sees reviewer/time on their next refresh/open. Unreviewed older notes stay outstanding.
5. For two assigned teachers, confirm both initially see the same message and one acknowledgement clears both outstanding lists on refresh. Another linked parent must not see the sender's message.
6. Send another note and cancel it with confirmation. Confirm its cancelled history remains and it leaves outstanding queues. Admin can inspect scheduled, due and historical records without acknowledging on a teacher's behalf.

The overnight wait is intentional. Browser verification uses clearly fictional historical messages prepared by a private, guarded test helper in a transaction; no normal UI/API can backdate incoming messages or bypass the release date. There is no runtime clock override.

## VM release and preservation

VM release **`parent-notes-20261022-150807`** is deployed and verified. Only its API/web were recreated, using the existing runtime layers. The ninth migration was applied after an isolated PostgreSQL backup restore matched all 14 preexisting application tables. All original row fingerprints, accounts/passwords, links, settings/keys, Compose/nginx files, database container/volume and host services match the baseline. All **79 browser assets** and the API assembly match the tested artifacts. Security checks passed 11 deep links, nine unauthorised private endpoints, revalidation/error/redirect responses and the expected HTTP-only header policy.

Actual VM desktop/390px checks verified native form submission, scheduled-vs-due filtering, overdue carry-forward, explicit teacher acknowledgement, parent reviewer/time, cancellation and read-only admin history. The installed app's old-to-new update retained the signed-in session. All guarded fictional accounts/student/messages were removed afterwards, the message write trigger remains enabled, and the original application-table fingerprints still match. No real email was sent or existing password changed. Private evidence and rollback images remain under `.local/vm/deployments/parent-notes-20261022-150807/` in the project and on the VM.

The initial isolated restore readiness check stopped before any migration because it observed PostgreSQL's temporary initialization server. The previous VM app was restored, original fingerprints were rechecked, and readiness was corrected to TCP before the successful retry. Production uses the corrected readiness check.

![VM teacher view using fictional test records](portal-designs/parent-to-teacher-notes/vm/teacher-desktop.png)

## Production release

The user subsequently authorised deployment to Erebor after passing tests. Release **`20261022-201039`** is verified with the exact VM-tested application artifacts, additive ninth migration, full-row backup/restore, off-server encrypted recovery copy, all original data/settings/keys preserved and all 13 GOTR containers/shared services unchanged. HTTPS checks passed 11 deep links, nine private endpoints and 79 assets; six previous-production PWA upgrade tests also pass. No production fixture, email, password reset or host nginx/runtime change occurred. See [the production and recovery record](production-parent-notes-20261022.md).

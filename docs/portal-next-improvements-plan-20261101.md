# Portal improvements — 1 November 2026

Status: **implemented/tested locally and on the VM; separately authorised production deployment completed on 2 November 2026**. See [the production preservation/recovery record](production-next-improvements-20261102.md). Notifications remain in Preview with real delivery disabled. The defaults below were accepted for this implementation; [local/VM testing](portal-next-improvements-testing-20261101.md) remains available.

Implemented build order: **teacher draft autosave → admin Today overview → optional parent notifications → integrated acceptance testing**. Keep the existing Angular/.NET/PostgreSQL stack. These features do not require a new message broker, database service or host/runtime upgrade for the school's scale.

## Current-code findings

- `PortalTeacher.input/changeCare` retain unsaved changes through `PortalNoteMemory`, deliberately in memory only. Manual Save draft persists them. A closed/reloaded tab can lose unsaved changes.
- `PortalTeacherService.SaveAsync` writes directly to `daily_updates`, setting its status to draft/shared. `portal_check_daily_update()` advances versions and, before first publication, publication epochs; shared writes also capture submission snapshots. Reusing that write on an autosave timer would disturb pending reviews/approvals. A separate working copy is required.
- Parent APIs already enforce active enrolment, family links, current-year access, exact approved snapshots and server release time. Parent screens refresh on foreground/release boundaries. The current PWA does not send update alerts; SMTP is already available for account emails.
- Admin opens Daily notes by default, with existing approval counts. Photos, parent messages and accounts have separate screens. Parent messages already provide due/outstanding counts; admin's message overview is read-only and teachers acknowledge messages.

## Phase 1 — server-backed draft autosave

### Teacher experience

After approximately two seconds without a new text/care edit, save the current working copy to the school server while online. Show **Saving…**, **Saved at HH:mm**, or **Not saved — check connection** based on the latest acknowledged content. Keep Save draft as an explicit Save now action, and keep **Submit for admin review** as an explicit confirmation.

Autosave covers teacher text and the entire care checklist. It must not invent observations, require all sections to be filled, submit anything, approve anything or change release times. Reopening the same student/day restores the server-saved working copy. A clearly labelled discard action requires confirmation and affects only that working copy.

Preserve in-tab recovery/error handling for unsaved offline edits. Do not introduce browser localStorage, IndexedDB or private service-worker caching. A phone closing before its changes reach the server can still lose those unacknowledged changes; the UI must accurately show that they were not saved. This phase does not promise offline persistence.

### Storage and workflow

Add a `daily_update_working_copies` table with one shared copy per student/school date, matching the current shared-teacher model. Store a UUID, student/date, the existing validated note/care field structure, the base daily-note version (nullable for a first note), a separate working-copy version, and creator/last-editor/server timestamps. The latest copy is retained until submission or deliberate discard; autosaves do not create an indefinite keystroke-history archive.

Initial drafts and corrections use this store. Existing `daily_updates`, submission snapshots and review history retain their publication meaning. A correction draft can coexist with a pending or approved submission. Opening/editing/autosaving it does not withdraw that submission or modify a parent's released snapshot.

On explicit submission, lock/revalidate the working copy, current daily-note version, active assigned teacher and enrolled student. Atomically transfer the selected content into the normal submission path and consume the working copy. Existing exact-version approval, pre-publication approval invalidation, retention of already released versions during correction review, 16:00 SAST release, late submission and backdating rules still apply to the deliberate submission.

Use separate working-copy and submitted-note concurrency tokens. Assigned teachers share one copy; another teacher/tab changing it produces a compare/refresh conflict instead of silent overwrite. No automatic text/checklist merge. A submission made against an outdated base note must be checked against the latest submitted version.

Client writes are serialized/coalesced: an older save response must not replace newer typing or falsely mark it saved. Use an idempotent save request identifier, retain its acknowledged result for safe retry, and stop automatic retries on conflicts or revoked access. Explicit submission waits for/flushes the latest edit; a late autosave cannot recreate an old draft after submission. Autosave only follows genuine edits and must not keep an idle session alive.

Reflect initial working drafts in teacher worklists/admin outstanding summaries. Keep a correction-in-progress indicator separate from the submitted note's approval/release status. Display original published authorship separately from current draft editor.

Migration must preserve every existing note/review value. Copy current unsubmitted draft content into working storage without fabricating submissions or changing historical rows. Support older cached clients explicitly: they must not overwrite a newer working copy or cancel approvals. If an old request cannot safely express the required concurrency tokens, return a clear conflict/update-required response. Application rollback must preserve newly saved working copies and disable legacy writes that would bypass their protection; prefer fixing forward rather than running an old writer against the new draft workflow.

### Acceptance checks

Test first drafts, checkboxes, incomplete-but-valid drafts, save/reopen, rapid typing during an in-flight save, duplicate/retried requests, response loss, offline/session expiry and renewed login. Test two teachers/tabs, stale base submissions, admin review during correction editing and a late response after submission. Compare parent-visible and submitted snapshots before/after autosaves; they must remain unchanged. Existing reviewed content, passwords, links and retention rules remain intact.

## Phase 2 — Today at school admin overview

Add `/portal/admin/today` as the admin landing page, with a new Today navigation item. Existing screens and direct links remain available. Reuse the existing cream/green/gold components and add a compact phone layout.

Initial cards:

| Card | Meaning and action |
| --- | --- |
| Daily updates awaiting approval | Current submitted versions needing admin review; opens the filtered Daily notes screen. |
| Photo posts awaiting review | Current, unexpired pending posts; opens the photo review queue. |
| Parent notes awaiting teacher acknowledgement | Due, active-student notes that remain unreviewed; opens the admin's existing read-only view. |
| Parents awaiting account setup | Active Parent accounts that have not completed setup; opens the filtered account list. Pending setup does not imply email delivery failed. |

Also show today's existing teacher-outstanding/approved/released totals and the current weekly reminder, reusing existing services. Keep daily-note status separate from an unsubmitted correction draft and from whether a parent read the note. Do not invent attendance or treat every missing note as overdue on weekends/absences without a school-calendar policy.

Use one admin-only read API that aggregates counts across the full eligible data sets, not just the first page of a list. Apply existing role/readiness/enrolment rules and server South African time. Counts and drill-down filters must agree. Clicking a card does not perform approvals, resend invitations or acknowledge a teacher's messages. No new overview data table is needed.

Refresh on entry, return to foreground and manual Refresh; optional low-frequency polling runs only while visible/online and must not renew an idle session. Show Checked at HH:mm and a loading/unavailable state for failures rather than misleading zero counts. Do not cache private overview data offline.

Acceptance checks cover active/inactive/pending accounts, enrolled/former students, new working copies, multiple teachers/parents, exact approval states, due/future/reviewed messages, expired/withdrawn photos, pagination, failed/slow requests, 16:00/date changes, phone layouts and role denials. Counts must not imply parent read receipts.

## Phase 3 — optional parent update notifications

### Proposed first-version experience and defaults

- Add an **Update alerts** preferences screen to the parent portal. Notifications default off; parents choose whether to enable phone push and/or optional email fallback. Browser permission is requested only after their explicit button press. An email fallback is not enabled just because push permission was refused.
- Start with newly available daily notes and photos. Weekly reminders, teacher-message acknowledgements, chat and read receipts are not added to the initial notification scope.
- Proposed frequency: at most one school-day availability alert per parent account, grouping their linked children and eligible content. This is per parent account, not one message sent to only one member of a family. After 16:00 send when there is actually an approved accessible update; if first approval is later, send then. A late approval may trigger the day's first alert, but repeated edits do not repeatedly alert a parent already notified that day. Later content remains visible in the app. This accepted frequency is implemented in the worker.
- Use a generic message such as **New updates from Knowledge Vine are ready**. Include no child name, note/care text, photo thumbnail, signed photo URL or password/setup token in email/lock-screen payloads. Opening it uses the existing portal/login and performs normal access checks.
- Notification dispatch is not evidence that a parent received or read the update. Device settings/connectivity/provider delivery can prevent display.

Angular's service worker provides push/click support through [SwPush](https://angular.dev/ecosystem/service-workers/push-notifications). On supported iPhones, Web Push requires a Home Screen web app and a permission request following user interaction; see [WebKit's implementation guidance](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/). Use capability detection and clear installation guidance. Keep actual iPhone/Android tests separate from desktop emulation.

### Persistence and dispatch

Proposed additional tables:

| Table | Purpose / main data |
| --- | --- |
| `parent_notification_preferences` | Parent user ID, opted-in push/email choices, server change time. |
| `push_subscriptions` | Owner, unique endpoint, subscription public/auth keys, VAPID key identifier and creation/revocation timestamps. Treat endpoint/key material as private. |
| `notification_outbox` | Parent, publication school date, notification kind, unique grouping key, not-before time, state, retry/lease/expiry metadata. Queue intent survives restart. |
| `notification_deliveries` | Outbox item/channel/device target, attempt status/times and sanitized failure information; supports partial device success without resending to every successful target. |

These four tables plus the working-copy table are implemented and applied locally/on the VM. Subscriptions store an encrypted payload and unique endpoint hash rather than a plaintext endpoint; preferences include opt-in time/version, and the outbox has per-parent/day uniqueness and persistent lease/attempt metadata. The overview is read-only.

A small worker in the existing API checks newly releasable content and claims due jobs using PostgreSQL locks/leases. Use database uniqueness for logical duplicates and per-target tracking for retries/multiple devices; do not rely on an in-memory timer or promise exactly-once external SMTP/push delivery. Bound retries, record ambiguous provider acceptance honestly, and remove expired push subscriptions. Perform network sends outside long DB transactions.

Use the existing release/access logic as the authority: approved version, release time reached, active parent/account/student, current family link, current-year daily-note scope, photo audience/consent/expiry and actual available media. Revalidate immediately before dispatch; suppress withdrawn, inaccessible, expired or stale content. Base the notification day on actual availability in South African time, not a backdated update's displayed school date. Queue discovery must handle approvals after 16:00 and events becoming due across restarts.

Email fallback uses the existing TLS SMTP transport and is sent only when opted in and a usable push target is unavailable/definitively failed. Do not send a second email simply because a parent has not opened a push alert. Separate accepted-by-provider status from confirmed display/read status, which is not available here.

Support device ownership changes safely: a browser endpoint cannot belong to multiple accounts at once; explicit logout on a shared device revokes that account's device registration. Proposed behaviour is that an inactivity timeout still locks private portal access, while an explicitly opted-in personal device can continue receiving generic alerts until disabled. Deactivation/access removal suppresses queued jobs. Provide a way to disable all of an account's devices. These defaults are implemented; the settings screen explains personal-device and logout behaviour.

Protect subscription/preferences APIs with authentication, parent checks, antiforgery and ownership checks. Validate subscription endpoints and outbound destinations to prevent arbitrary server-side requests. Protect VAPID private keys/configuration, keep VM/production keys separate, and include required new key material in the scoped encrypted backup/recovery procedures. Never log payloads, endpoint credentials or key material. Update the Privacy Notice/preferences copy to accurately describe optional browser push providers and subscription data; do not assume all notification infrastructure is in South Africa.

Include independent feature switches for queue generation and sending, a preview/fake transport, and explicit test-recipient/device restrictions. Initial production activation processes only deliberately enabled new events from the activation boundary; it must not notify all parents about historical notes/photos after deployment. No real parent emails/push messages are sent during development. Test messages to real devices/addresses require the user's specific go-ahead.

### Acceptance checks

Use a controllable server clock for before/at/after 16:00, late approval, backdating, multiple children/parents, repeated edits, expired photos, withdrawals, revocation and year/week changes. Test worker restarts/concurrent workers, partial device failures, rate limits, SMTP/push errors/uncertain acceptance, opt-out, logout/device reassignment, no replay of old content, no private payloads and no access via notification URLs without login. Confirm same-day batching/frequency and browser permission/fallback behaviour on actual iPhone and Android devices over HTTPS.

## Verification and rollout

1. Implement locally in the above order, with additive PostgreSQL migrations, restricted runtime permissions, no production data/credentials and no unrelated dependency/runtime changes. Update focused tests then run the relevant full frontend/backend suites, production build and model/migration checks.
2. Demonstrate teacher draft/reopen/concurrency and the admin cards locally. Test notifications with fake/preview delivery first; preserve existing 30-minute inactivity sessions, family boundaries, approval/16:00 rules, current-year note access and weekly photo cleanup.
3. Deploy to the testing VM only after its separate explicit go-ahead. Take scoped backup/restore evidence, preserve its existing accounts/passwords/data and use test-only notification keys/allowlisted recipients. Real-device push testing needs a phone-reachable HTTPS origin; `127.0.0.1:8803` alone cannot provide it to separate phones.
4. After school acceptance and a separate Erebor deployment authorisation, refresh the actual live baseline and take fresh verified scoped backups, including new private notification keys. Review narrow migrations and rollback/write compatibility before the cutover. Deploy only KnowledgeVine; preserve GOTR's containers/database/ports and shared services. Do not make host, SSH, firewall or runtime upgrades as part of these features.
5. First production deployment keeps real notification sending disabled. Verify normal portal operation, draft/review safety, migration/data preservation, HTTPS/PWA/privacy boundaries and an explicitly authorised restricted phone/email test. Enable parent opt-in/sending deliberately after device/privacy-copy acceptance; no bulk historical alerts. Keep targeted feature-disable/fix-forward recovery available without reverting live databases or losing drafts.

All three phases are implemented locally, on the testing VM and in the separately authorised production release. Actual phone delivery/privacy-copy acceptance and real notification activation still require separate go-aheads. Future deployments require fresh authorisation.

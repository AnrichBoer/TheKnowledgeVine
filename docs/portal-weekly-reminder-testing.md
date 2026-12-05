# Weekly reminders — implementation and testing, 20 October 2026

The user first authorized local implementation, then approved production deployment after review. Erebor now runs **`20261020-064646`**; see [the production/recovery record](production-weekly-reminder-20261020.md). Existing live records and GOTR/shared services were preserved. The VM was not accessed or changed and retains its earlier four-improvement version.

## Try it locally

The local API runs at `127.0.0.1:5222`, with Angular on port `4200`.

1. Open [the local admin dashboard](http://localhost:4200/portal/admin/daily-notes) and use the existing local admin account. **Reminder of the week** appears above the daily-note totals. The reminder always belongs to the current real school week, independently of the note table's selected school date.
2. Use **Add weekly reminder** or **Edit reminder**. Enter a title (maximum 120 characters) and a message (maximum 1,000). The parent preview updates as you type. Publish makes it available immediately, including before 16:00. Save changes updates the existing reminder.
3. Open [the local parent preview](http://127.0.0.1:4200/portal/parent). The existing fictional Jamie Preview account is already signed in for review; its private login details remain in `.local/daily-care-20261019/preview-login.txt`. The separate localhost/127.0.0.1 origins allow admin and parent browser sessions side by side. This account also has the Teacher role, so its additional navigation is fixture-specific.
4. The card appears once above **Your child**, even for a parent awaiting a child link. It shows the title, complete message, week range, original **Posted** time and Sunday cutoff. Editing adds a separate **Updated** time while preserving Posted. Refresh updates also checks the reminder. Foreground views check again every minute and on returning to the tab; these reads do not renew the idle session.
5. **Remove reminder** opens an inline confirmation. Confirming hides the parent card; cancelling keeps it. Refresh the parent view to see removal immediately. The admin sees Removed and can **Edit and republish** during the same week. Republish uses the same retained record and original Posted timestamp.
6. The reminder disappears automatically at the end of Sunday, **23:59 SAST** in the interface (the following Monday 00:00 is the exclusive server boundary). It does not carry into the next week. Exact boundaries, including New Year and incorrect device clocks, are covered by automated tests; do not change the laptop/database clock to simulate expiry.

An example **Sun hats & water bottles** reminder is retained in the local database for review. It was published, edited, removed and republished through the real admin screen. No additional school accounts or child records were seeded for this feature; the existing fictional daily-care preview was reused. This example has not been sent by email or published to either server.

## Behaviour and safeguards

- Only ready, active admins can write; authenticated Parents can read the active current-week reminder without needing a child link. Teacher-only and anonymous accounts cannot read it. All endpoints use the existing session/role checks, private no-store responses, same-origin API routing and CSRF protection on writes.
- One database record per Monday-starting week. Expired/removed history stays stored; there is no parent history endpoint or automatic deletion. The current admin view shows only this week. The title/message remain plain text, including line breaks.
- Server/database clocks determine the week and original timestamps. Parent responses contain only the current active week, not archived/removed content or admin account identifiers. The client expires a rendered reminder using server time plus monotonic elapsed time and clears parent content when hidden, offline or signed out.
- The editor sends its original week/version; outdated saves, duplicate first publications and stale removals return 409 without overwriting newer work. Removal uses the version captured when the confirmation was opened. An expired editor keeps its draft available to copy and blocks next-week publication.
- Unsaved edits stay only in tab memory. Navigation/reload/PWA updates are protected while edits or a write are pending. Failed writes keep the form; signing out or switching accounts clears it. They are not offline-queued or stored in browser storage. Cancelling discards the draft and reloads the current reminder.
- New publications have immediate visibility. The separate daily-note 16:00 release, parent enrollment/year boundaries, existing credentials and 30-minute inactivity timeout are unchanged.

## Database and deployment

Migration **`20261020051201_WeeklyParentReminder`** is applied to `knowledgevine_local` and, after separate authorization, production `knowledgevine_live`. It is not applied to the VM. It adds `weekly_reminders` with UUID, unique `week_start`, title/message, original/latest admin IDs, posted/updated/removed timestamps and an optimistic version. Foreign keys retain the referenced accounts. Constraints enforce nonempty bounded text, Monday weeks and valid audit ordering.

The new immutable resource `weekly_reminders_v1.sql` adds one trigger/function that validates the admin/current week, stamps server time/version and prevents changing the original author/time/week. The migration starts with the KnowledgeVine target guard and its reverse refuses to discard any stored reminder history. Local runtime grants were applied only inside the local KnowledgeVine database. The final local/production schema is **6 migrations, 13 public tables, 17 functions and 7 triggers**. The exported guarded schema is updated; no released migration/resource was rewritten.

Original local account, student, assignment, parent-link and note rows and authentication keys match the pre-change fingerprints. Private evidence is under `.local/weekly-reminder-20261020/`. The subsequent authorized production deployment preserved all original live rows/keys/configuration and verified the new schema/read-only services. Future VM/production deployments still require separate authorization, reviewed migrations, appropriate runtime grants and the normal scoped preservation/recovery checks.

## Validation

- **166 backend tests** pass, none skipped. Coverage includes immediate visibility to a parent with no child links, exact Sunday/Monday and year boundaries, retained history, removal/republish, original posted time, API host restart, optimistic conflicts, role/session/CSRF checks and direct database publisher/content/audit/week constraints. HTTP fixtures use isolated temporary tables and test-only clocks; database fixtures roll back.
- **146 frontend tests** and **5 production-worker checks** pass. Coverage includes plain-text rendering, SAST metadata, draft preservation on conflict, stale-response/account/role/offline handling, outage retry, removal-version capture, CSRF setup, no-child/no-reminder states and exact on-screen expiry with a wrong device clock. Production build and model/migration consistency checks pass.
- Real local-browser checks verified publishing, editing, posted/updated timestamps, removal confirmation, the card disappearing on parent refresh, republishing with the original timestamp, and admin/parent layouts at desktop and 390px. Both phone layouts have no horizontal overflow. Temporary viewport overrides were reset. This is browser breakpoint testing, not actual iPhone/Android installation testing.

![Local admin reminder editor](portal-designs/weekly-reminder/local/admin-editor.png)

![Local parent dashboard](portal-designs/weekly-reminder/local/parent-desktop.png)

[Published admin dashboard](portal-designs/weekly-reminder/local/admin-published.png) · [Admin phone editor](portal-designs/weekly-reminder/local/admin-phone.png) · [Parent phone layout](portal-designs/weekly-reminder/local/parent-phone.png)

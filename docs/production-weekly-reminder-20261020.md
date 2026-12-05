# Production weekly reminder — 20 October 2026

Release **`20261020-064646`** was deployed to Erebor and verified at **08:52 SAST**, after the user's explicit production authorization. The VM was not accessed or changed.

Live portal: <https://www.knowledgevinemontessori.co.za/portal/login>.

## Included behaviour

The admin's **Daily notes** dashboard now includes **Reminder of the week** above the daily-note totals. Add a title/message, review the parent preview and publish. Parents see one school-wide card above their child selector, including parents awaiting a child link. Publication is immediate and independent of the daily-note 16:00 release rule.

The reminder shows the original Posted time; edits add Updated time. It belongs to the current Monday–Sunday week in Africa/Johannesburg and expires at the end of Sunday (the following Monday 00:00 is the exclusive boundary). It does not carry forward. Admins can edit, remove with confirmation and republish within the same week; stored history and the original timestamp remain. Conflicting versions or stale weeks cannot overwrite newer work.

No sample reminder or local/VM records were published to production. The new production reminder table was empty at verification. There are no email/push messages, attachments, replies or read receipts. See [the feature/testing guide](portal-weekly-reminder-testing.md).

## Scoped deployment and preservation

Only **knowledge-api** and **knowledge-web** were stopped/recreated. API/web remain bound to **127.0.0.1:8082/8083**. Both images/build paths and the frontend mounts are pinned to the new immutable release. Root `.env` retains its original selector; explicit service pins take precedence.

The dedicated **knowledge-db** PostgreSQL 18.6 container, unpublished port, volume and Docker network are unchanged. Private DB/SMTP credentials, raw environment files, production origin and persisted authentication keys match their original fingerprints. Existing .NET **10.0.13** and nginx **1.31.6** runtimes were retained. No host package/runtime upgrade, nginx edit/reload or shared-service restart was needed.

During the quiet window, every row in all **11 existing application tables** was fingerprinted before migration and compared before accepting traffic. All matched exactly, including passwords/security stamps, teacher/parent mappings, note versions, care observations, release times and audit fields. At that checkpoint there were **5 accounts, 2 students, 2 teacher links, 2 parent links and 2 notes**; normal staff testing can change these counts afterwards. No bootstrap, credential change or test email was run.

Only migration **`20261020051201_WeeklyParentReminder`** was applied, as one transaction through the separate migration role. It adds the guarded weekly table, indexes and server-clock/audit trigger; it does not rewrite existing application rows. Restricted runtime grants were applied to the new table/function. The resulting schema has **6 migrations, 13 public tables, 17 functions and 7 triggers**.

All **seven GOTR active/fallback/stopped containers** retain their IDs, images, states, start/restart details, ports, networks, mounts and runtime-configuration hashes. Protected GOTR/shared nginx/PostgreSQL files and shared nginx/Docker/host-PostgreSQL service identities are unchanged. GOTR HTTPS returned 200 before and after deployment. No host PostgreSQL or GOTR database was queried or changed.

## Verification

- Local feature validation: **166 backend tests**, **146 frontend tests** and **5 production-worker checks** passed. Fresh production API/probe publishes, Angular build and reviewed forward/reverse migration scripts succeeded.
- A read-only transaction through the new production API assembly checked the current admin/parent reminder windows and empty reminder state, admin overview, both teachers' worklists/editors, and the parent's linked children/released notes. No school data was created or edited for this check.
- All **74 frontend files** match release hashes through loopback HTTP and public HTTPS. Eight deep links per origin, unauthenticated private endpoints (including both reminder routes), no-store responses, Secure antiforgery cookies, manifest MIME, worker scope/revalidation and diagnostic 404s pass.
- The production sign-in screen renders in the real browser. An authenticated interactive reminder publication was not performed on production; the complete publish/edit/remove/republish workflow was verified locally. Existing installed apps may need **Update app** or close/reopen to load the new interface.
- API/web are running with zero restarts. Other containers, protected configuration, keys and shared services match the saved baseline.

![Live portal sign-in](portal-designs/production-20261020/live-sign-in.png)

## Recovery

- Verified pre-upgrade database/key/configuration backup: `/root/KnowledgeVine/.local/production/backups/20261020-065051/`.
- The backup was restored in an isolated temporary PostgreSQL container with no network or published ports. Counts and recoverable key/configuration hashes matched; its temporary container and anonymous volume were removed.
- Authenticated encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261020-064646.enc`. Archive checksums and encryption/decryption round-trip passed using the existing private recovery key.
- Saved Compose/environment, row fingerprints and deployment evidence: `/root/KnowledgeVine/.local/production/releases/20261020-064646/`, with private local copies under the repository's ignored `.local/production/releases/20261020-064646/`.
- Previous release **`20261019-104724`** images/assets are retained. No prune or global cleanup occurred.

Any rollback needs a fresh quiet-window backup and review of subsequent staff work. Do not restore a pre-upgrade dump over new records. The reverse migration refuses to discard any reminder history; prefer fixing forward once reminders are in use. Reviewed scripts remain in the immutable release and are not automatic startup tasks. Never remove/recreate the database volume. Manual backup instructions remain in [the operator guide](../deploy/production/README.md).

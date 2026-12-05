# Production portal update — 19 October 2026

Release **`20261019-104724`** was deployed to Erebor and verified at **12:54 SAST**, following the user's explicit production authorization. The testing VM was not accessed or changed.

Live portal: <https://www.knowledgevinemontessori.co.za/portal/login>.

## Included changes

- Independent password visibility controls on the setup/reset password fields.
- Multiple active, setup-complete teachers per student, sharing one update per student/date with version-conflict protection.
- New submissions available to parents at **16:00 SAST on submission day**, including backdated notes. After 16:00 submissions are immediately available; corrections preserve the original release time. Previously released notes stay visible.
- Admin daily-note overview showing Not started, Draft, Awaiting 16:00 and Released to parents, with counts, date, search and status filters. These statuses describe availability, not whether a parent has read a note.
- The school's paper daily communication form: Potty / nappy observations, changes/visits and notes; Breakfast, Snack and Lunch; Mood and Other; Nap and optional times; plus the separate Teacher's notes area. The parent sees the complete released report. Previous written-only notes retain their content without invented care observations.

The earlier public website/photo/current-history-list improvements are retained. No fixture accounts or preview records were copied from local development or the VM. No bootstrap, password reset or SMTP message was run.

## Deployment and data preservation

Only **`knowledge-api`** and **`knowledge-web`** were stopped/recreated. Both now use the immutable release above. Their existing **.NET 10.0.13** and **nginx 1.31.6** runtimes were retained; no host runtime or package upgrade occurred.

The root Compose file pins both image/build paths to the new release. The root `.env` is unchanged and still contains the original release selector; explicit current service pins take precedence. API/web remain **127.0.0.1:8082/8083**. PostgreSQL 18.6, its container identity, unpublished port, database `knowledgevine_live`, volume and Docker network remain unchanged. Existing private credentials, raw SMTP environment, HTTPS origin and persistent authentication keys match the pre-deployment fingerprints. No host nginx edit or reload was required.

While API/web were stopped, a fresh database/key/configuration backup was restored and checked in an isolated PostgreSQL container with no network or published ports. Its temporary container/anonymous volume was removed. All original user/role/Identity records, student records, parent links and note text/versions/authorship/audit fields were fingerprinted before migration and compared again before accepting traffic. All matched, including the existing accounts' password hashes/security stamps. Both original teacher assignments match the new bridge table exactly. At that checkpoint the database held **5 accounts, 2 students, 2 parent links and 2 notes**; subsequent staff testing may change these counts normally.

Migrations **`20261019080654_SharedTeachersAndDailyRelease`** and **`20261019085712_DailyCommunicationDetails`** were applied together in one transaction using the separate KnowledgeVine migration role. The final schema has **5 migrations, 12 public tables, 16 functions and 6 triggers**. Existing shared notes received `release_at = shared_at`; their original content/audit fields were unchanged. New care fields have empty defaults. The restricted runtime role received access to the new bridge/functions without changes to its credentials or server privileges.

## Verification

- Local validation: **156 backend**, **130 frontend**, **5 production-worker** tests pass; fresh production API publish and Angular build succeed.
- A production read-only transaction checked the actual upgraded schema through the new API assembly: admin overview for both students, both teachers' worklists/editors including existing notes, and the ready parent's two linked children and two released notes. No live school records were created, edited or deleted for testing.
- All **73 frontend files** match release hashes through loopback HTTP and public HTTPS. Eight deep links per origin resolve to the new index. Private API routes return 401/no-store without authentication. Secure antiforgery cookies, worker scope `/portal/`, manifest MIME, revalidation headers and production diagnostic/unpublished-guide 404s pass.
- The production sign-in page opens in the real browser. Its **Update app** prompt was exercised successfully: the app reloads and the sign-in screen renders without the pending-update banner. An authenticated interactive admin/teacher/parent browser test was not performed in this deployment; staff can resume using their current credentials. Existing installed apps may need the update prompt or a close/reopen to pick up the new interface.
- API/web are running with zero restarts. The API can briefly lag nginx readiness during startup; the verification now explicitly waits for its unauthenticated session endpoint before checking private routes.

All **seven GOTR active/fallback/stopped containers** retain their IDs, images, states, start/restart details, ports, networks, mounts and runtime-configuration hashes. Protected GOTR/shared nginx/PostgreSQL files and nginx/Docker/host PostgreSQL service identities are unchanged. GOTR HTTPS returned 200 before and after deployment. No host PostgreSQL or GOTR database was queried, and no GOTR resource was changed.

![Production sign-in page after deployment](portal-designs/production-20261019/live-sign-in.png)

## Recovery and rollback

- Verified pre-upgrade backup: `/root/KnowledgeVine/.local/production/backups/20261019-105253/`.
- Authenticated encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261019-104724.enc`; checksums and decryption round-trip pass. Keep the existing separate private recovery key safe.
- Saved Compose/environment and private deployment/row-preservation evidence: `/root/KnowledgeVine/.local/production/releases/20261019-104724/`, with local copies in the repository's ignored `.local/production/releases/20261019-104724/`.
- Previous API `knowledgevine-api:20261015-114126` and web `knowledgevine-web:20261017-174427` images/assets remain available. No global cleanup/prune was run.

This release changes the schema. **Do not restore the old Compose file alone or restore a pre-upgrade dump over new staff work.** Any rollback requires a new authorized quiet window and fresh backup. Review current data first: the reverse migrations refuse to discard recorded care details, multiple teacher links or pending-release notes. Prefer fixing forward after the team has started using the new features. Reviewed up/down scripts are retained in the immutable release; neither is an automatic startup task. Never recreate or remove the database volume.

Manual backup instructions remain in [the operator guide](../deploy/production/README.md). Recurring backups/retention and real iPhone/Android installation screenshots/final guide publication remain separate work. The existing staff PDF describes the earlier text-note workflow and needs updating for the checklist before wider staff onboarding.

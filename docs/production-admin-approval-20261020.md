# Production admin approval — 20 October 2026

Release **`20261020-113815`** was deployed to Erebor and verified at **13:44 SAST**, following the user's explicit approval to deploy and stop KnowledgeVine while staff might be testing. The VM was not accessed.

Live portal: <https://www.knowledgevinemontessori.co.za/portal/login>.

## Behaviour now live

Teachers save drafts or **Submit for review**. Admin **Daily notes → Review update** shows the complete checklist, teacher's notes, submission time/version and review history. Admins approve the exact submission or request changes with private feedback. Teachers correct and resubmit.

Parents see a new update only after approval and the original submission-day **16:00 SAST** deadline. Late approval publishes immediately; 16:00 never approves automatically. Any saved change before first publication invalidates approval. After publication, parents keep the last approved snapshot while a correction is drafted or reviewed; an approved correction becomes available immediately, retaining the original first-publication time. Parent access restrictions remain unchanged. Review feedback and reviewer identities stay private to staff. Old cached teacher clients also submit for review and cannot bypass approval.

The weekly reminder remains independent and immediate. No new email/push delivery or read receipts were introduced. Existing installed apps may need **Update app** or close/reopen to show the new controls.

## Preservation and migration

Only **knowledge-api** and **knowledge-web** were stopped/recreated. Ports remain **127.0.0.1:8082/8083**, with images/build paths and frontend mounts pinned to this immutable release. The dedicated PostgreSQL 18.6 container, volume and external KnowledgeVine network are unchanged; its database has no published port. Existing .NET **10.0.13** and nginx **1.31.6** base images were retained. No host runtime/package upgrade or nginx edit/reload was performed.

The quiet-window snapshot contained **5 accounts, 2 students, 2 teacher links, 2 parent links, 3 notes and 1 weekly reminder**. Every original row in all **12 application tables** matched its pre-migration fingerprint, excluding only the newly added generated `publication_epoch` column from the comparison. All existing note text, care fields, timestamps, versions, passwords/security stamps, links and reminder content were preserved exactly. Private DB/SMTP environment files, production origin and persisted authentication keys retained their fingerprints. No local/VM data, bootstrap, credentials or test email were used.

Only **`20261020073848_AdminDailyUpdateReview`** was applied in one transaction through the restricted migration role, followed by runtime grants for the new table/functions. The schema now has **7 migrations, 14 public tables, 19 functions and 9 triggers**. The migration created **2 legacy snapshots** for already released notes, **0 pending snapshots** and left **1 working draft** as a draft. Snapshot content, care, author/editor/version metadata and release times were checked against the original rows. No admin approval/reviewer/time was invented. Unreleased submissions, if present, would have entered the review queue.

All **seven GOTR containers** (active, fallback and stopped) retained their identities, images, states, start/restart details, ports, networks, mounts and configuration fingerprints. The eighth unchanged container is KnowledgeVine's dedicated database. Protected GOTR/shared nginx/PostgreSQL files and shared nginx/Docker/host-PostgreSQL service identities match the baseline. GOTR HTTPS returned **200** before and after deployment. No host PostgreSQL or GOTR database was queried or changed.

## Verification

- Local feature checks passed: **177 backend tests, 156 frontend tests and 5 production-worker checks**. Fresh Linux x64 API/probe publishes, Angular production build and reviewed forward/reverse SQL generation succeeded. The probe and deployed API assemblies have identical hashes.
- Before migration, the fresh backup was restored in a temporary PostgreSQL container with no network or published ports. Every row in all 12 application tables, core schema/account counts and recoverable key/configuration hashes matched. The temporary container and its anonymous volume were removed.
- After migration, a read-only transaction through the new production assembly checked all **3 admin review reports**, the admin overview, both teachers' assigned-student lists/editors, the parent's two linked children and two released feed entries, and both current-week reminder projections. It did not submit, approve, return or edit school data.
- All **75 frontend files** match release hashes through loopback HTTP and public HTTPS. Nine deep links per origin, private API authentication/no-store responses including the new review detail route, Secure antiforgery cookies, service-worker scope/revalidation, manifest MIME and diagnostic 404s pass.
- The public production sign-in page renders in the real browser. Interactive production review/approval was not performed because there was no authenticated production browser session; the complete workflow was exercised locally. Actual iPhone/Android installation testing remains separate.
- API/web are running with zero restarts. Other containers, protected files, keys and shared services match the saved baseline.

![Verified live portal](portal-designs/production-admin-approval-20261020/live-sign-in.png)

## Recovery

Verified pre-upgrade backup: `/root/KnowledgeVine/.local/production/backups/20261020-114258/`. Authenticated encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261020-113815.enc`; archive hashes and encryption/decryption round-trip passed with the existing private recovery key.

Saved Compose/environment, fingerprints, restore/migration checks and deployment evidence are in `/root/KnowledgeVine/.local/production/releases/20261020-113815/`, with private local copies under the ignored `.local/production/releases/20261020-113815/`. Previous release **`20261020-064646`** images/assets remain available. No global cleanup/prune occurred.

Do not roll back by simply starting the old API against the new schema. The reverse migration refuses to discard newly submitted or reviewed history. Before any recovery, obtain a fresh quiet-window backup and review subsequent staff work; prefer fixing forward once the new workflow is in use. Never restore the older dump over new staff work or remove the database volume. See [the operator guide](../deploy/production/README.md) and [feature/testing guide](portal-admin-approval-testing.md).

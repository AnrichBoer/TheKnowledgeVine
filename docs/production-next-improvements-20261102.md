# Production portal improvements — 2 November 2026

**Release `20261101-220523` is live on Erebor.** The release identifier uses UTC; the school date is **2 November 2026 SAST**. The scheduled job fired at **00:05:02 SAST**, the independent UTC clock was confirmed at **00:05:23**, and the first SSH inspection ran at **00:05:40**. No production work started early.

The API/schema remains on this release. A separately authorized [frontend-only follow-up](production-frontend-20261102.md) at 15:36 SAST removed the Open Day promotion and replaced the lower homepage photo; web is now `20261102-131859`. It did not recreate the API/database or change these portal features/settings.

The KnowledgeVine quiet/cutover window was **00:18:34.526–00:20:45.581 SAST**, **131.1 seconds**. It followed fresh production inspection and candidate-image validation. Application/HTTPS verification completed at **00:20:52 SAST**; final security, encrypted recovery and preservation checks followed. Only KnowledgeVine API/web were stopped/recreated.

## Behaviour and delivery limits

- Teacher text/care observations save to a separate server working copy after an editing pause. Explicit submission, exact-version admin review, parent visibility and 16:00 SAST release rules remain intact. Independent versions/idempotent requests and retained consumed-draft generation markers protect concurrent/delayed writes. Saved drafts survive reopening; unacknowledged offline edits still require the open tab.
- Admin now lands on **Today at school**, with filtered daily-review/photo-review/parent-note/pending-parent links, note progress and the existing weekly reminder.
- Parent **Update alerts** preferences and durable queue/delivery metadata are installed in **Preview** mode. **Real alert sending is disabled.** No test email or push message was sent. Existing account invitation/reset SMTP behavior is unchanged. Actual phone delivery, the notification privacy addendum and real-delivery activation remain separate decisions.

The [implementation/testing guide](portal-next-improvements-testing-20261101.md), [accepted feature plan](portal-next-improvements-plan-20261101.md) and [scheduled production plan](production-next-improvements-20261102-plan.md) provide details. Current accepted privacy/terms text, document hashes and existing consent evidence are unchanged.

## Frozen candidate and narrow deployment

The approved VM-tested package was frozen locally before the scheduled run. Manifest SHA-256: `c9c754e134b78bffd8b26d0dc3240e8970d9be8d36eba7f8be186fa476acaf6c`. API assembly SHA-256: `7044a5976f589a1513031e028718d2b5cdd2db36de7ac93907ae058ebbade772`. All **83 frontend files** match the tested build. API appsettings contain only logging/AllowedHosts. No VM/laptop accounts, database, credentials, private keys or fixtures were deployed, and unrelated working-tree changes were not included.

Both images retain the exact currently deployed patched API/native-photo and nginx image bytes as their bases. The builder treated a raw `sha256:` image ID as a registry name during staging; no services were stopped by that failed preparation attempt. Unique local base tags were then assigned and checked against the original immutable IDs before successful builds. Running .NET/ASP.NET Core remains **10.0.14**, and nginx remains the existing **1.31.6** runtime. Public files/directories were set to 644/755 before cutover, avoiding the VM's protected-archive permission issue.

Only API/web image/build/bind paths changed in Compose. Private notification settings were appended while preserving the entire original raw environment byte prefix and all existing SMTP values. Production mode, non-root API user, restart policies, loopback **8082/8083**, private network/database volume, key/photo mount, feature configuration, security restrictions and school/shared proxy configuration are retained. No host/runtime update, reboot, SSH/firewall change, shared-service restart/reload, global Docker operation, GOTR change or host-PostgreSQL query occurred.

## Backup, rehearsal and preservation

Fresh pre-release backup: `/root/KnowledgeVine/.local/production/backups/20261101-221840`. The dedicated `knowledgevine_live` dump and keys/private configuration were restored in a temporary PostgreSQL container using the exact deployed DB image, **no network and no published ports**. All **20 existing application tables** matched complete-row fingerprints. Both candidate migrations were rehearsed on that restored clone; the original rows remained identical and the new schema/permissions checks passed. Only the labelled temporary container and its anonymous volume were removed.

Encrypted off-server pre-release recovery: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261101-220523.enc`, SHA-256 `726be94eb725048479c945704a28935c06599f6b1cd11355df1c931eca73a9b9`. Component hashes and authenticated encryption/decryption round trip passed. The separate private recovery key remains outside the archives.

Live writes were limited to the two reviewed additive migrations, in one target-guarded transaction with a bounded lock timeout:

1. `20261101172329_TeacherWorkingCopies`
2. `20261101173823_ParentUpdateNotifications`

There are now **13 migrations, 26 public tables including EF history, 30 functions and 18 triggers**. No seed/bootstrap/full-schema replay ran. Runtime SELECT/INSERT/UPDATE and DELETE restrictions on new working-copy/notification tables were verified; prior audit/consent tables remain append-only. There were no pre-existing unsubmitted drafts to copy on this live baseline; the migration's copy verifier still passed.

All original **21 accounts, 11 students, 21 daily updates, 12 consent records, one name correction** and other existing school records/passwords/roles/family/teacher links matched before reopening and at final preservation checks. Persistent authentication key hashes and private settings are preserved. Fresh read-only probes exercised the admin directory/Today, two ready teachers' worklists and **62 editor views**, 12 ready parents' access/preferences and 14 child links, parent feeds, 21 review/history projections, 22 message views, 17 photo views, current reminder and legal documents. No application host, duplicate worker, authenticated user session, mail sender or write fixture was started by the probe.

Unique VAPID keys were generated on Erebor inside the existing private persistent portal mount, UID 1654, directory 700/file 600. Only notification configuration was added: Preview, sending false, simulated worker/generation enabled and a fresh cutover activation timestamp. No historical notification replay is enabled. Subscriptions remain encrypted using the unchanged persistent Data Protection ring.

Post-release backup: `/root/KnowledgeVine/.local/production/backups/20261101-222253`. It includes the new signing keys/configuration and the complete current database, and its **isolated recovery passed**. Encrypted off-server post-release recovery: `/home/anrich/dev/backups/knowledgevine/portal-post-20261101-220523.enc`, SHA-256 `f49cbefab7e905fc937eb99f072461c8cd211b31bdc4e65602dcf50dca475687`. Hashes and authenticated round trip passed. Both backups exclude indefinite copies of ephemeral private child-photo bytes; normal Sunday-midnight expiry/cleanup remains active and metadata/history stays retained.

## Verification

- Previously accepted **247 backend, 216 frontend and five production PWA tests** remain tied to the frozen bytes; the deployment did not rebuild application source.
- API/each frontend hash matched through direct loopback and public HTTPS. Fifteen portal/public deep links per origin passed; new Today and parent-alert routes are included.
- Private APIs return 401/no-store; Secure antiforgery cookies, hidden development health/Swagger, `/portal/` PWA scope, manifest/worker MIME/update caching and existing consent hashes passed.
- Independent enforced security verifier: **14 deep links, 13 private unauthorised endpoints, 83 assets**, error/redirect/304 headers and existing HSTS `max-age=300` passed.
- Production environment, Preview/sending-disabled settings, owner-only production signing keys and zero API error-level startup entries were checked.
- **All four GOTR container IDs/images/start/restart state, mounts, ports, networks and runtime-configuration hashes match the initial baseline.** All 24 protected configuration hashes, shared Docker/nginx/host-PostgreSQL service identities and the KnowledgeVine DB container/volume remain unchanged. GOTR HTTPS stayed 200. No GOTR business data was queried or changed.

Private evidence and reviewed operations helpers are at `/root/KnowledgeVine/.local/production/releases/20261101-220523/`, mirrored in the local ignored directory. The immutable application release is `/root/KnowledgeVine/releases/20261101-220523/`. SSH commands completed individually; no persistent interactive SSH session was opened. The completed one-time automation is removed; this is not a recurring deployment.

## Recovery

Keep the prior patched images, original Compose/env and immutable assets retained in the private release's `previous/` and `rollback-images.json`. Never restore an older DB over new staff/parent work, reverse working-copy migrations destructively, discard generations or use an older vulnerable runtime. The scoped application rollback helper refuses automatic old-writer rollback if working-copy generations exist. Prefer a reviewed forward fix after new drafts/submissions exist, preserving release/review snapshots and all new activity. Notification sending remains independently disabled; changing alert switches must not affect ordinary school account emails. The new production notification keys are required recovery material and must never be committed or published.

Current immutable image IDs:

| Image | ID |
| --- | --- |
| `knowledgevine-api:20261101-220523` | `sha256:1abdfd272b195a1bb79c658c644443b1ce998562efd812e2af8ab1a299c7d0cf` |
| `knowledgevine-web:20261101-220523` | `sha256:32966a68a5cd6abea5d4afc9717b84a54f19a4da0f712c7d6c650ca412150f17` |

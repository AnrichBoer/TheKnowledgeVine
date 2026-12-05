# Report cards and Angular 22 — production deployment

Release **`20261123-145322` is live on Erebor**, authorized by the user on **23 November 2026**. [Portal sign-in](https://www.knowledgevinemontessori.co.za/portal/login). Both KnowledgeVine API and frontend now use this release. [Approved deployment scope](production-report-cards-angular22-20261123-plan.md) and [feature/VM verification](portal-report-cards-testing-20261123.md).

The KnowledgeVine-only quiet window was **17:02:11.996–17:03:13.993 SAST**, approximately **62 seconds** (15:02–15:03 UTC). This measures stop-to-reopening, not a separately sampled exact HTTP outage. Application/configuration checks completed at **17:06:42 SAST**; browser and evidence checks followed. Only school API/web were stopped/recreated. GOTR remained available.

## What is live

- **Angular/Material/CDK 22.3.0**, including the tested production worker upgrade from the actual live Angular 20 baseline.
- **Admin → Report cards:** PDF upload, private saved draft, exact student/file preview confirmation and immediate publication. Parents view/download only reports for their currently authorized enrolled children.
- Published PDFs expire **30 days from first publication**; drafts expire within **seven days**. Corrections preserve the original deadline and block replaced URLs. Withdrawal/expiry block new requests immediately; startup/minute cleanup removes bytes and retries failures. Report publication is separate from daily-note 16:00 release.
- New versioned **Privacy Notice `2026-11-23-v1`** explains temporary report delivery. Previous notices/terms and stored acceptance evidence remain unchanged and accessible.

No report authoring, teacher report rights, real alert delivery, account reset, bootstrap, seed or test family/staff record was added. No real email or push was sent. Existing account emails and SMTP configuration are preserved; no live SMTP-delivery test was requested for this release.

## Frozen bytes and configuration

Deployed the exact accepted `.local/production/candidates/report-cards-angular22-20261123/` payload, not a rebuild of later working-tree source: **33 API files, 73 frontend files and the single reviewed additive migration**. Archive SHA-256 `ba48f6c441d31c51064d93c2198dc1586762946dd61daadb1e1db828877ab0c7`; manifest `f3629838571c384538a68a07e37fede325de6b37fdbe08faa55a2411324a4254`; API assembly `37d6e34ad2a996dbbfa2763305bbc36a5d0e3172ca74166efd6c8e9d2f7da399`.

Images were built from verified immutable references to the actual previous production API/web images. **.NET/ASP.NET Core 10.0.14**, **nginx 1.31.6**, existing dependencies/native-photo bytes and runtime configuration are preserved. Seven managed PdfPig assemblies were added; existing application host/assembly/PDB/dependency manifest changed as tested. Published appsettings remain sanitized. No mutable pull, native/host package installation or runtime upgrade occurred.

Root Compose changes are limited to API/web image/build selectors, the public browser bind source and `Portal__Reports__Path=/var/lib/knowledgevine/report-cards`. Raw private env/SMTP values, root `.env`, production mode, non-root UID 1654, loopback **8082/8083**, dedicated unpublished DB, private portal mount, restart/security settings and existing network/proxy restrictions are preserved. The nginx bind still references `releases/20261105-220041/web/nginx.conf`; the existing school TLS include remains in `releases/20261021-173507/`. Retain those releases. No nginx/shared-service reload occurred.

Private report storage is inside the existing portal mount, UID/GID **1654**, directory **700** and PDF files **600**. It is never served statically or copied into public artifacts. Temporary PDFs/weekly photos are excluded from indefinite recovery archives. Minimal metadata/deletion events remain in PostgreSQL.

Applied only **`20261123105511_StudentReportCards`**: **13 → 14 migrations, 26 → 28 tables, 30 → 32 functions, 18 → 20 triggers**. All earlier application rows and function/trigger definitions were preserved. Both new tables were empty at handover. The runtime cannot delete report metadata or update/delete report events. No full-schema replay or destructive migration occurred.

## Recovery and data preservation

Fresh recovery set: **`/root/KnowledgeVine/.local/production/backups/20261123-150215`**. During the quiet window its dedicated `knowledgevine_live` dump was restored with the actual deployed DB image into a labelled container with **no network or published ports**. All **26 original table fingerprints** matched. The additive migration was rehearsed there; original application rows, restricted runtime privileges and read-only application projections passed. The probe shared only that isolated network namespace, started no web host/background jobs and used a mail transport that refuses delivery. Recoverable configuration/authentication/notification keys were hash-verified. Only its own temporary restore container/volume was removed.

Verified encrypted off-server DB/config/key copy: **`/home/anrich/dev/backups/knowledgevine/portal-pre-20261123-145322.enc`**, SHA-256 **`bd6184a14e417a6b9842a475d6b12b4db9d899c97ce34ecf92744d9e2f50ec80`**. Component hashes and authenticated encryption/decryption round trip passed using the existing separate private recovery key. A separately verified encrypted post-release configuration/key supplement, `portal-post-config-20261123-145322.enc`, captures current selectors and the new report setting. Neither contains PDF/weekly-photo bytes. No live recovery restore was performed.

Original fingerprints matched **before reopening and at final verification**: all 23 accounts/passwords/roles, 12 student records (nine enrolled), parent/teacher links, 130 daily notes, 133 revisions, 116 working-copy rows, 13 acceptance records, 11 photo permissions, reminders, parent messages, name-correction evidence, notification data and other original records. Existing key hashes are unchanged. No private media bytes were present at this release's quiet checkpoint; storage/expiry rules are retained.

All **four actual GOTR containers** retain their exact IDs/images/start/restart state, ports, mounts, networks, security/configuration/environment hashes. The school DB container and persistent volume are unchanged. All **29 protected configuration hashes** and shared nginx/Docker/host PostgreSQL service identities match the fresh baseline. GOTR public HTTPS returns **200**. No GOTR business-data/host PostgreSQL query, GOTR deployment/change, host/SSH/firewall/package change, reboot, global Docker operation, prune or volume replacement occurred.

## Verification

- Accepted local/VM results remain tied to the frozen bytes: **279 backend, 242 frontend and eight production-worker checks against each prior baseline**. The 83 files used as the Angular 20 test baseline match the actual previous production files.
- **73 current assets plus 118 retained prior hashed JS/CSS files** match through both loopback nginx and public HTTPS. Public/portal deep links, worker/manifest MIME/revalidation/scope and current entrypoints passed.
- Independent enforced browser-security verification passed **16 deep links, 17 anonymous private 401/no-store boundaries and all 73 asset hashes**, including error/redirect/304 headers and existing HSTS `max-age=300`. Report upload/admin access remains authenticated; Secure antiforgery cookies and hidden development endpoints passed.
- Actual-service queries ran in an explicitly **read-only transaction**, without a web host or jobs: admin directory/Today/reminder/legal/report lists, two teachers and **258 current/historical editor views**, 13 parents' access/Preview alert settings, **173 feed rows**, all **130 review/history projections**, 22 message views and 17 photo views. No real account password or school record was changed for testing.
- Live browser saw the existing Angular **20.3.34** client, displayed **Update app**, then loaded **22.3.0** and `main-RIL4N2TQ.js`. The report-card privacy section/version rendered, the layout fitted its viewport and no console errors were captured. A full-page capture produced a distorted image; direct viewport capture and actual grid/image measurements confirmed correct rendering. No application change was needed.
- Preservation verification initially stopped on reordered web bind entries and Compose's restored `depends_on` annotation. Exact source/target/read-only strings, unchanged parsed dependencies and every other configuration field were checked before allowing only those proven metadata normalizations. No extra server change or rollback was needed.

Live authenticated report upload/download remains for the school's normal use; those writes, exact-file downloads and expiry/deletion were exercised on the isolated VM with fictional records. Physical iPhone/Android PDF viewer/save/share behavior remains a manual device check; no new physical-device result is claimed.

![Verified live portal after the Angular update](portal-designs/report-cards/production-login-verified-20261123.jpg)

## Operations and recovery boundaries

Immutable assets: `/root/KnowledgeVine/releases/20261123-145322/`, including `api/`, `web/`, read-only `probe/` and current generic `operations/database.py` / `operations/maintenance.py`. Private helpers, manifests, backups/rehearsal evidence, previous Compose, configuration comparisons and completion results: `/root/KnowledgeVine/.local/production/releases/20261123-145322/`; sanitized evidence also retained locally in the ignored directory.

Previous patched API/web images are tagged **`knowledgevine-api:pre-20261123-145322`** and **`knowledgevine-web:pre-20261123-145322`**. Previous immutable assets remain unchanged. Completed one-time helpers must not be rerun blindly. No deployment automation was created.

Prefer a forward fix or a reviewed **frontend-only rollback retaining the new report API and cleanup worker**. Keep report metadata, generation protections, expiry deadlines and subsequent user activity. An old API has no report expiry worker and may not support newer clients; a whole-API recovery needs a separate compatible plan. Never restore an older database over later work, reverse the additive migration after reports exist, bypass earlier legacy-write guards or revert to a vulnerable runtime. Restoring metadata does not recreate missing PDFs or extend availability. Keep the school's originals separately.

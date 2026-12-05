# KnowledgeVine testing VM

**Latest application release — 23 November 2026:** `report-cards-20261123` adds private per-student PDF report cards on Angular/Material/CDK 22.3.0. Admins save/preview/confirm/publish; linked parents view/download for 30 days, with automatic expiry/deletion. All **279 backend, 242 frontend and eight PWA tests against each prior baseline** passed. VM schema is **14 migrations, 28 tables, 32 functions and 20 triggers**; only `20261123105511_StudentReportCards` was applied. .NET/ASP.NET 10.0.14, nginx 1.31.7, all original records/settings/keys/media, the database and six other rehearsal containers are preserved. See [usage, screenshots, verification and recovery](../../docs/portal-report-cards-testing-20261123.md). **Erebor was not accessed.** Entries below are historical.

**Report storage/operations:** `Portal__Reports__Path=/var/lib/knowledgevine/report-cards` is inside the existing private persistent portal mount (UID 1654, directory 700, files 600). Never serve this directory statically or include temporary report/photo bytes in long-lived backups. New downloads stop at expiry even if removal is pending; the startup/minute worker retries failed removal and reports status to admins. Saved drafts expire within seven days; corrections retain the original published deadline. Keep the school’s originals separately. Minimal DB metadata/events remain. Restore metadata does not recreate missing PDFs or extend deadlines. Preserve the new API/cleanup worker when considering frontend rollback. Do not rerun completed helpers or apply the full exported schema to this existing database.

**Earlier 23 November release:** `angular22-20261123` upgraded the frontend and, with separate user approval, aligned only the older VM API assembly/PDB to the already-live 6 November build. The report-card release above supersedes its Angular-only candidate; [the earlier upgrade record](../../docs/angular22-upgrade-testing-20261123.md) remains historical evidence.

**Latest application release — 1 November 2026:** `next-improvements-20261101-182416` adds teacher autosave with separate private drafts, admin Today and optional parent update-alert simulation. Existing VM accounts/passwords/data, keys, ports, database and other containers are preserved; runtime stays 10.0.14. Schema is now 13 migrations, 26 public tables, 30 functions, 18 triggers. Real alert delivery is disabled. See [testing and scoped recovery evidence](../../docs/portal-next-improvements-testing-20261101.md). **Erebor was not accessed.** The earlier release entries below are historical.

**28 October runtime/host rehearsal:** KnowledgeVine and GOTR's main/fallback APIs now run **.NET/ASP.NET Core 10.0.14** on this VM. Eighteen reviewed Ubuntu packages were upgraded and both projects recovered automatically after the final reboot. Application binaries/data, keys/credentials and security boundaries are preserved. Only VM runtime/build references changed; the application release below is unchanged. See [the complete rehearsal and recovery record](../../docs/vm-runtime-host-maintenance-20261028.md). **Erebor was not accessed or changed.**

Current release: **`weekly-photos-20261027-185420`**, authorised on 27 October 2026. Weekly individual/group photos, explicit photo permissions, teacher capture/gallery uploads, exact-image admin review, 16:00 release, parent viewer/JPEG download and Sunday expiry/cleanup are deployed with the tenth additive migration and 27 October privacy notice. All 216 backend, 194 frontend and six PWA upgrade tests pass. The isolated database/key/config restore, actual VM upload/review/download and 390px checks passed. All 15 original application-table fingerprints, current passwords, keys/settings, DB container/volume/ports and host services are preserved; temporary fictional fixtures/files were removed. See [implementation and testing](../../docs/portal-weekly-photos-testing.md). **No Erebor access or deployment occurred.** Actual iPhone/Android capture/save testing remains. Earlier entries below are historical.

Previous release: **`parent-notes-20261022-150807`**, authorised on 22 October 2026. Incoming parent notes, next-weekday delivery, shared teacher acknowledgement, cancellation/history and read-only admin oversight were deployed with the ninth additive migration. See [implementation and testing](../../docs/portal-parent-notes-testing.md) and the separately authorised [production release](../../docs/production-parent-notes-20261022.md).

Earlier security release: **`security-20261021-152311`**, authorized and verified on 21 October 2026. Angular is patched to 20.3.34, browser security headers are enforced, and the VM API/schema now match the current daily-care, weekly-reminder and admin-approval features (seven migrations). All original accounts/passwords, student data, links, keys and settings were preserved. See [the security implementation, testing and recovery record](../../docs/portal-security-hardening-20261021.md). The earlier deployment entries below remain historical. SSH: `anrich@127.0.0.1`, port `2222`, alias `ubuntu24testenv`; application root `/home/anrich/KnowledgeVine`. The VM remains an HTTP development preview. Erebor was not accessed for this deployment.

Future changes are developed and verified locally. Deploy to this VM only when the user explicitly gives the go-ahead for that deployment; do not upload/rebuild automatically after each change.

Open [the VM portal login](http://127.0.0.1:8803/portal/login) from the laptop. The original admin is `anrich@knowledgevinemontessori.co.za`; use its current VM portal password, including any change made during reset testing. Deployment preserves later password changes. No password is recorded in this guide. Use `127.0.0.1` for this preview and `localhost:4200` for local development so their browser cookies remain separate.

## Layout and changes from the copied live files

| Component | VM setup |
| --- | --- |
| `knowledge-web` | The existing nginx/Angular container structure, listening on VM port 8083. Relative bind paths replace the copied `/root/KnowledgeVine` paths. |
| `knowledge-api` | Latest framework-dependent Linux x64 publish, running in its own .NET 10 image on port 8082. The host binding is loopback only. |
| `knowledge-db` | Dedicated PostgreSQL 18.6 container on the private KnowledgeVine network, with no published database port. |
| Browser access | VirtualBox's `KnowledgeVineWeb` NAT rule forwards laptop `127.0.0.1:8803` to VM port 8083. Existing SSH and HTTP forwarding rules were preserved. |
| API routing | nginx forwards `/api/` to `knowledge-api:8082`, removing `/api`. The existing `/images/` rule uses the same correct API port. Angular deep links resolve to `index.html`. |
| Persistence | PostgreSQL uses `knowledgevine_knowledgevine-postgres`. API protection keys, private photo files and account-email previews use separate subdirectories of `.local/vm/portal`, mounted at `/var/lib/knowledgevine`. Photo bytes live in `photos/`, outside public assets, and expire at the end of Sunday. |

This retains the copied Docker/nginx layout, with changes required for the new portal. It is an **HTTP development preview**, rather than a complete reproduction of production HTTPS. Production must retain HTTPS/Secure cookies and receive its own database, credentials and keys. The VM's installed host PostgreSQL 16 and host nginx configuration were left untouched. No Erebor/GOTR work was performed.

The API runs as the image's non-root application user (UID 1654). Its private directory and key directory are mode 700. Runtime connection settings live in `.local/vm/api.env`; database administrator settings live in `.local/vm/postgres.env`. Generated database credentials are stored in `.local/vm/database.json`. These files are mode 600 and belong only to this VM; never commit or publish them. No local development credentials or accounts were copied to the VM.

The three database roles/settings mirror local development: a dedicated `knowledgevine_local` database owned by `knowledgevine_migrator`, and restricted runtime login `knowledgevine_app`. The latest release has 20 public tables including EF migration history, 27 functions, 15 triggers and three application roles. The original admin was created through the existing Identity bootstrap; later releases never rerun it or reset its password. Original records match their predeployment row fingerprints after photo fixture cleanup. New photo permissions default disabled and must reflect the school's actual records.

Development normally requires a loopback database. This VM explicitly sets `Portal__LocalDatabaseOnly=false` for its private `db` service. The KnowledgeVine database-name allowlist remains enforced, and local migration/test tools retain their strict loopback guards. `Portal__TrustedProxyAddresses__0` trusts only this stack's nginx address for forwarded scheme/client-IP headers. Fixed IPs belong to this VM's dedicated `172.28.88.0/24` network.

Step 3 uses the copied SMTP settings for portal mail. Compose sets `Portal__Mail__Mode=Smtp` and allows only `anrich@knowledgevinemontessori.co.za`, the approved test recipient. Step 4 adds `Portal__Mail__PreviewInvitations=true` in Development: teacher/parent setup invitations are private previews in the authenticated admin portal, while the completed admin's password-reset mail keeps SMTP. This override is ignored outside Development. `EmailSettings__ContactEnabled=false` keeps contact-form test delivery off. Local development defaults to private previews. See [email delivery settings](../../docs/portal-email-delivery.md) and [step-4 testing](../../docs/portal-step-4-testing.md). Do not add real recipients/send tests without explicit authorization. Npgsql uses `GSS Encryption Mode=Disable` for this password-authenticated private connection; see [Npgsql's guidance](https://www.npgsql.org/doc/security.html#gss-session-encryption-gss-api).

## Operate the existing deployment

On the VM, run commands from `/home/anrich/KnowledgeVine`:

```bash
docker compose ps
python3 scripts/database.py status
docker compose logs --tail 50 api web
docker compose restart api web
```

To rebuild after replacing the published frontend/API files:

```bash
docker compose build api web
docker compose up -d api web
```

The helper `scripts/database.py` is copied from this directory and refuses to run on another hostname. `configure` prepares/preserves the protected VM credentials; `provision` applies the guarded, idempotent schema SQL at `.local/vm/portal-schema.sql` and runtime grants. It runs SQL only inside the verified KnowledgeVine database container, using `postgres` for narrow provisioning and `knowledgevine_local` for application schema work. No host PostgreSQL administrator access is used.

The idempotent admin bootstrap can run in the API container:

```bash
docker compose exec api dotnet KnowledgeVineAPI.dll --bootstrap-admin
```

An existing admin is preserved without another password prompt. On a fresh database, the command asks for the supplied password twice without echoing it. Never put it in command arguments or an environment file.

Do not use `down -v`, delete the database volume/key directory, or run Docker-wide cleanup. Backups and restore work remain deferred until release preparation, as requested.

## Prepare future builds on the laptop

From the repository root:

```bash
dotnet publish KnowledgeVineAPI/KnowledgeVineAPI -c Release -r linux-x64 --self-contained false --artifacts-path /tmp/knowledgevine-vm-build -o .local/vm/build/api
cd knowledevinefront
npm run build
```

Upload the API build into VM `api/publish` and the frontend `dist/knowledevinefront/browser` into VM `webapp/knowledevinefront/browser`. Preserve the VM's appsettings files and private configuration; clear obsolete build assets only inside those two target directories. Do not upload laptop user secrets or protection keys. Deployment Dockerfiles, nginx configuration and Compose source are retained here for review and reuse.

## Verification

- Frontend and same-origin API routes returned HTTP 200; unauthenticated portal API calls returned HTTP 401 with no-store headers.
- Admin login through nginx, refresh and logout were verified in the browser. An admin request to a Teacher view redirects to the permitted Admin view.
- All three containers were recreated without deleting volumes. The database retained the admin and schema, and the existing browser session still worked after refresh, confirming persistent protection keys.
- Repeating admin bootstrap preserved the existing account. The runtime login is neither a superuser nor permitted to create databases/roles.
- nginx configuration validation passed. API runtime: .NET/ASP.NET Core 10.0.13; nginx: 1.31.7; database: PostgreSQL 18.6. The existing `nginx:alpine` tag resolved to the newer patch during the step-5 build; host services were not changed.
- Latest frontend verification: 112 unit tests pass and the fresh production build passes its budgets (444.50 kB initial bundle). Step 8 previously passed 5 production-worker integration checks locally. The current-list, public-branding and About Us updates have no API/schema changes; the VM API/database were preserved.
- The user authorized one reset test email to the admin address. SMTP accepted it over verified TLS; comparing the credential state confirmed no password/security-stamp change. The public role-label edit is now included in the VM frontend build.

Steps 1–7 now run here. [Admin management](../../docs/portal-step-4-testing.md) and [teacher daily updates](../../docs/portal-step-5-testing.md) have been verified in the VM. The step-5 deployment recreated only API/web containers, with no migration or bootstrap. The database container/volume, existing records, authentication keys and appsettings were preserved. VM tests covered draft/share/correction, two-window conflicts, exact text recovery after sign-in, assignment loss during recovery, newly assigned teacher corrections, role/CSRF/date/length checks and 390px layouts. Three disposable accounts, three fictional children and their two notes were removed afterwards, along with temporary test tools/credentials. No real email was sent. The parent feed is now implemented and verified in step 6. The PWA is now deployed in step 7; real-phone installation verification and the installation guide remain step 8; registration and additional-role/admin creation are not public flows.

Step-5 build SHA-256 checks match both the laptop artifacts and deployed files:

| File | SHA-256 |
| --- | --- |
| API `KnowledgeVineAPI.dll` | `0e9fd22e67fcabfc4bf5ee84eec4cbc3948513bfb0bb32b82ef6d3d0e65e58ae` |
| Frontend `index.html` | `f6f5dba16b28b8ed5861696dbca068e09c0501f37be703f9ee55eb0a2e64e541` |

## Step 6 deployment

The authorized step-6 deployment added `20261015065839_ParentFeedAccess`, replacing only the parent-feed SQL helper with current-year/enrollment filtering. API/web images were built in KnowledgeVine staging before the targeted restart; only API/web were recreated. The database container ID is unchanged. Dockerfiles, nginx/Compose configuration, appsettings, private credentials/environment and key files match their predeployment fingerprints.

Parent API/SQL/browser checks passed for linked enrolled children, family isolation, drafts/other years/direct-note IDs, newest-first cursor pages, live corrections, empty siblings, departure/unlink revocation, login/logout and 390px layouts. The three disposable accounts, three children, 27 notes, links and temporary test tools/credentials were removed. Every preexisting application-table row fingerprint matches the baseline exactly; there is one original admin, one existing student and no notes. No real emails, production/GOTR or host service/runtime changes were made. The current schema export remains in `.local/vm/portal-schema.sql`.

| Step-6 deployed file | SHA-256 |
| --- | --- |
| API `KnowledgeVineAPI.dll` | `d1ff573e75fa45495acba07d15026620db52cb35552096aabd3b47c58707c253` |
| Frontend `index.html` | `6aa001c8e809aa380ba5ed1b7a0127eb7e5a330623c7a53198966c4ceda75e6f` |

See [the step-6 testing guide and screenshots](../../docs/portal-step-6-testing.md).

## Step 7 deployment

Added the portal-scoped PWA and installed the latest frontend; changed only web nginx headers for `ngsw-worker.js`, `ngsw.json` and `manifest.webmanifest`. The worker is explicitly restricted to `/portal/`, public assets only; API responses bypass it and remain no-store. Manifest/worker files revalidate instead of freezing an old release.

Only the web service was recreated. API/database container IDs, all existing application rows, migration history, credentials/appsettings and authentication keys match their baseline. No migration, bootstrap, test school records or email was needed. A temporary KnowledgeVine-only container validated the new nginx image/config before deployment and was removed. Staging was removed afterwards.

VM checks verified manifest/worker MIME/scope/revalidation headers, byte-for-byte build matches, portal deep links, private 401/no-store and database readiness. Browser checks verified actual worker registration, phone help/16px inputs/44px controls and an update across two deployments: unfinished work blocked reload, then an explicit safe update succeeded. No native application was installed on the laptop.

The current loopback HTTP preview supports desktop PWA checks. Actual iPhone/Android installation/standalone/session/offline/update verification requires the step-8 HTTPS preview; no TLS or host service setup was changed here. See [step-7 testing and screenshots](../../docs/portal-step-7-testing.md).

| Step-7 deployed file | SHA-256 |
| --- | --- |
| Frontend `index.html` | `0d6d36c618dc6937fc761be7da73bdd5d0d6d0d5df0cf35259494ebf5b759531` |
| `ngsw.json` | `efb28177f399da31ea95a7e9406561cf475edf4a7fade97ee37068468af64472` |
| `ngsw-worker.js` | `b40815897c232c1440eb5ff4c0804933ad8f7809ee1f7fd9a824711e383b441b` |
| `manifest.webmanifest` | `408bfc7c436b56ee780bd18bfb0aec9b8623e2723a9618dee77f81835692609d` |

## Current/historical admin-list deployment — 17 October 2026

Release `current-lists-20261017-112138` installs the latest frontend, including step 8's already-tested PWA navigation fix. Accounts default to Active accounts (including pending invitations); Students default to Enrolled. Inactive / Left school and All filters preserve historical access, while the visible counts follow the selected filters/search. See [the testing checklist](../../docs/portal-current-lists-testing.md).

Built the new web image from the VM's existing KnowledgeVine web image, preserving its nginx runtime, and validated nginx before cutover. Recreated **only `web`**, using `--no-deps --no-build`; no API/database restart, migration or bootstrap was performed. All 59 deployed assets match the laptop build through both VM port 8083 and laptop port 8803. Deep links, database readiness, anonymous API 401/no-store and worker/manifest scope/revalidation checks pass.

The API/database container IDs, every existing application/history-table fingerprint, migrations, authentication keys, appsettings/private credentials, Compose/Docker/nginx configuration and host service identities match the predeployment baseline. Existing passwords and records are preserved. Browser sign-in and default/history list views were verified without creating or changing school records. No email, production/Erebor or GOTR operation occurred.

The previous browser directory remains at `.local/vm/deployments/current-lists-20261017-112138/previous-browser`; its image is tagged `knowledgevine-web:vm-before-current-lists-20261017-112138`. Private before/after verification evidence is in that deployment directory. These are frontend rollback artifacts; the database/key volumes are unchanged.

| Latest deployed file | SHA-256 |
| --- | --- |
| Frontend `index.html` | `0df0b56785280ba959837c97c228333144cc69ccb532eab297ca45472b98ecd9` |
| `ngsw.json` | `7827cc34ba923438ba4c47c75051a06a25f562ff71fc6577cca0e59f53372611` |
| Admin workspace `chunk-FHMOGHWR.js` | `ffc00da10b3d8f8c23f6a13868c642fdbd81d3d25dd9768cca48307827674f04` |


## Public navigation/logo deployment — 17 October 2026

Release `public-branding-20261017-140923` makes the Parent Portal navigation link match the other public links and replaces the popup's standalone old logo with the existing transparent school brand asset. The poster and event details are unchanged. All earlier current/historical list changes remain included.

Built from the existing VM web image without changing its nginx runtime/configuration, validated nginx, then recreated only `web` with no dependencies. All 59 frontend files match through VM port 8083 and laptop port 8803; deep links, database readiness, private 401/no-store and worker/manifest headers pass. API/database container IDs, all eleven table fingerprints, migration history, protection keys, public/private configuration and host service identities match the baseline. No migration, bootstrap, email or production/Erebor/GOTR work occurred.

Browser checks at 1280px/390px verified matching link alignment/spacing, the correct loaded popup logo/aspect ratio, no horizontal overflow, popup controls and the phone-menu link to login. See [the logo review and screenshots](../../docs/portal-brand-logo.md). The previous web image is tagged `knowledgevine-web:vm-before-public-branding-20261017-140923`; old assets and private verification evidence remain under `.local/vm/deployments/public-branding-20261017-140923/`.

| Latest deployed file | SHA-256 |
| --- | --- |
| Frontend `index.html` | `594bfec9ee7a326d7f4f45421c24896cbe5090d60016a74c7963370e0b00f9f5` |
| `ngsw.json` | `3bf03efa6d58d98e440b8a9277d1166f3080a76abebb82f854b1ba1e335ac4b2` |
| `main-U4YGTJEG.js` | `fadf7d88b0c7d615e1a4f60c6893d8316925dda754afe616af5fc089fe252d1a` |


## About Us deployment — 17 October 2026

Release `about-us-20261017-145017` installs the refreshed About Us page with Kaylynn's replacement portrait, a framed/enlargeable diploma excerpt, school approach/environment and visit links. Only the excerpt is public; the source PDF, certificate number/signatures and earlier photo are not in the build. Existing navigation/logo and admin-list improvements remain included.

Built and validated a web image based on the current VM image, then recreated only `web`. All 62 frontend files match through VM port 8083 and laptop port 8803. Six deep links, database readiness, private 401/no-store and worker/manifest headers pass. Browser checks cover the loaded photo/excerpt, accessible dialog/focus/close and contact navigation. See [the review, verification and VM screenshots](../../docs/about-us-refresh.md).

API/database containers, all saved records, migrations, protection keys, private/application configuration, original Docker/Compose/nginx files and host service identities are unchanged. No migration, bootstrap, email, production/Erebor or GOTR operation occurred. Previous assets and private evidence remain under `.local/vm/deployments/about-us-20261017-145017/`; the previous image is tagged `knowledgevine-web:vm-before-about-us-20261017-145017`.

| Deployed file | SHA-256 |
| --- | --- |
| Frontend index.html | `770528ce23c32ea9ec28a891e2baefbc47567a3d52e8ee3f8842f3b06fb677ba` |
| ngsw.json | `f08b56fbbd0569cdf3177533c7aaf470b080151497f36a7dd62bc8115b07d532` |
| Kaylynn portrait | `7c94cff1712717d4adea042e23b12eacbd2af86fab373d4709e650c8bf6c4b99` |
| Diploma excerpt | `1a8c9b112b2bf11752cd8953bc9c24f0c3f2478c71db47ab20bf7c77b480099d` |


## School gallery deployment — 17 October 2026

Release `school-gallery-20261017-152324` replaces the environment image with the user's two newer actual school photos: the world-map room and the learning shelves. They show side by side at desktop width and stack on phones, retaining their full 4:3 composition. The earlier single-photo draft was superseded before upload/deployment.

The production build passes without warnings (444.50 kB initial assets), and desktop/phone browser checks pass. Built from the existing VM web image and recreated only `web`; no dependencies were stopped/recreated. All 64 assets match through VM port 8083 and laptop port 8803, including both exact original JPEGs and correct image MIME types. Six deep links, readiness, private 401/no-store and PWA headers pass. VM browser review confirmed both photos load. See [the gallery review/screenshots](../../docs/about-us-refresh.md).

API/database containers, all saved rows, migrations, keys, application/private settings, original Docker/Compose/nginx files and host service identities match the baseline. No migration, bootstrap, credential change, email, production/Erebor or GOTR operation occurred. Private evidence and previous assets remain at `.local/vm/deployments/school-gallery-20261017-152324/`; the old image is `knowledgevine-web:vm-before-school-gallery-20261017-152324`.

| Deployed file | SHA-256 |
| --- | --- |
| Frontend index.html | `557f80fa669417e6a1d3817449582c05e182f5228af91fefbf15da86ed9eb7d0` |
| ngsw.json | `0de21404db94e570c8b958b8c4a42c02c4b0e9d18431a61a118122c59714e873` |
| Room/world-map photo | `12dc78dfb0935a4c230586d046c05ca2c65ce96f4f37ecd8ef96d550135c96ba` |
| Learning-shelves photo | `e4299722c6548c2a325e72a612d4c1c2cc67a8b22255eeb58c34637eb118042b` |


## Homepage photo deployment — 17 October 2026

Release `home-photos-20261017-173353` includes the four category-matched photos, the edited main banner and the lower banana-preparation photo. Original JPEG bytes are preserved; square frames retain the activity context. Local desktop/phone and deployed VM browser checks pass. See [the photo record and screenshots](../../docs/homepage-photos.md).

Recreated only `web` from the existing nginx image, with unchanged configuration/runtime. All 70 files match through VM port 8083 and laptop port 8803; six deep links, readiness, private-session 401/no-store and worker/manifest checks pass. API/database containers, all eleven table fingerprints, migrations, keys, settings and host services are preserved. No migration, bootstrap, credential change, email, production/Erebor or GOTR operation occurred.

Previous assets and private evidence remain in `.local/vm/deployments/home-photos-20261017-173353/`; the previous image is `knowledgevine-web:vm-before-home-photos-20261017-173353`.

| Deployed file | SHA-256 |
| --- | --- |
| Frontend index.html | `fbfd366344973784ec1a35def5140268db51d42c1e2ecb7b29d5c17e8fc7586a` |
| ngsw.json | `3c26068e17b6eb592744f82fe316feecfb79f998d9b58ca850040ac06990a070` |
| Edited homepage banner | `769707cadbbef4bfd6be38f2a4bfaaa4770e29ef2f897b3cb3255248eef905a6` |
| Practical-life photo | `10c9ae701470c3c4f25e7acb0ab5d60ad28ef1d9068d71d622222c683445db9d` |


## Four portal improvements — 19 October 2026

Release `improvements-20261019-103017` updates API and frontend with multiple teachers, 16:00 SAST parent availability, the admin daily-note overview and setup/reset password eye controls. See [the testing guide and screenshots](../../docs/portal-four-improvements-testing.md).

Applied migration `20261019080654_SharedTeachersAndDailyRelease` only inside the dedicated VM PostgreSQL container/database. Existing assignments were copied to `student_teachers`; already-shared notes retain visibility and original content/version/audit metadata. There are now four migrations, twelve tables including history, sixteen functions and six triggers. The database container/volume was never recreated. Runtime permissions include the new bridge table and helpers.

Recreated only API and web from their current images, preserving .NET 10.0.13/nginx 1.31.7, existing environment values, ports, mounts, settings and protection keys. The first cutover rolled back automatically after detecting unreadable copied settings; the corrected API image assigns copied files to its existing UID 1654. Original rows and schema restoration were verified before the successful retry. Compose/environment comparisons normalize array ordering and verify actual values; root Compose, Dockerfiles and nginx configuration are unchanged.

All 72 assets match through the VM and laptop forward, nine deep links and readiness/private/PWA checks pass. API, database-helper and desktop/390px browser checks cover the new behavior. Five disposable accounts, four students and three notes were removed. Final application-row fingerprints, original teacher mappings, account/password records, keys, private/application configuration, database container and host service identities match the predeployment baseline. No bootstrap, real SMTP delivery, original password change, VM-clock change or production/Erebor/GOTR operation occurred.

Private recovery/verification material and previous API/browser directories remain in `.local/vm/deployments/improvements-20261019-103017/`; old images have the tags `knowledgevine-api:vm-before-improvements-20261019-103017` and `knowledgevine-web:vm-before-improvements-20261019-103017`. Do not rerun the completed one-time deployment/fixture scripts. The reverse migration refuses rollback when multiple assignments or unreleased notes would lose information or become visible early; evaluate later writes before rollback. The existing root image tags point to the verified build, so plain `compose up` retains it. The active host settings retain their original file modes/content, keeping the existing root Dockerfile's normal rebuild compatible. New packaging must preserve those modes or explicitly assign copied settings to the API user, and must use the target environment's own settings.


## Parent terms and privacy notice — 21 October 2026

Release `parent-privacy-20261021-162807` adds the completed school privacy notice and parent-only initial setup agreement. Public review pages: `http://127.0.0.1:8803/portal/privacy` and `/portal/terms`; portal footer links also open the documents without losing unsaved work. Existing accounts, teacher-only setup and normal password resets retain their behaviour. [The testing/deployment guide](../../docs/portal-privacy-testing.md) explains how to use a fresh fictional parent invitation to review the checkbox.

Migration `20261021161606_ParentPortalAgreement` creates only the new acceptance-evidence table and protection trigger/function. The VM now has eight migrations. API/web were recreated from their previous runtime layers; original records, settings/keys, database container/volume, ports, Compose/nginx configuration and host services were preserved. An isolated backup restore, all 77 browser assets, API/document hashes, phone-width browser checks and security headers pass. No real email was sent and the unused preview account was removed. Private recovery material and completed one-time scripts are in `.local/vm/deployments/parent-privacy-20261021-162807/`; do not replay them. Erebor was not accessed.

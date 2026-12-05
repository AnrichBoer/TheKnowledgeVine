# KnowledgeVine production operations

**Current API and frontend — 23 November 2026:** release **`20261123-145322`** deploys private student report cards together with **Angular 22.3.0**. Only school API/web were recreated; the dedicated DB, all four GOTR containers, private configuration/keys and shared services are preserved. Quiet window **17:02:11.996–17:03:13.993 SAST**, approximately 62 seconds. See [deployment, verified recovery, hashes and boundaries](../../docs/production-report-cards-angular22-20261123.md).

Schema is now **14 migrations, 28 public tables, 32 functions and 20 triggers**. Only `20261123105511_StudentReportCards` was added. Original application rows/schema definitions, passwords/roles/links, notes/drafts/reviews, consent/permissions/messages/reminders and other evidence match before reopening and at final verification. Runtime remains .NET/ASP.NET **10.0.14**, nginx **1.31.6**. Notifications remain **Preview, real sending disabled**; ordinary account email settings are unchanged. No real email/push or live test record was created.

**Private report storage:** `Portal__Reports__Path=/var/lib/knowledgevine/report-cards`, inside the existing private portal mount (UID/GID 1654, directory 700, PDFs 600). Admins preview/confirm/publish; parents view/download their enrolled linked child's report for 30 days from first publication. Drafts expire within seven days; corrections retain the original deadline. Expiry/withdrawal blocks access immediately, with startup/minute deletion/retries. Exclude temporary report/photo bytes from indefinite backups. Keep school originals separately; restoring metadata must not recreate missing files or extend deadlines. Prefer forward fixes/frontend rollback while retaining the report API/cleanup worker.

The latest release retains all earlier public-page, student-permission, autosave/review/message/photo improvements. Historical [21 November Contact](../../docs/production-contact-refresh-20261121.md) and [6 November API](../../docs/production-student-photo-permissions-20261106.md) records describe previous releases. The nginx configuration bind still points to `releases/20261105-220041/web/nginx.conf`, and the school TLS header include still points to `releases/20261021-173507/`; retain both. No shared proxy reload or host/SSH/package change occurred. The school API upload limit remains 16 MiB.

## Boundaries

Run server commands from **`/root/KnowledgeVine`** with Compose project **`knowledgevine`**. Preserve the external `knowledgevine_knowledge-network` network and dedicated database volume. Keep ports **127.0.0.1:8082** API and **127.0.0.1:8083** web; PostgreSQL has no published port. No hard CPU/RAM limits were selected.

Never run global Compose down/cleanup/prune operations, restart Docker or host PostgreSQL, query host/client databases, or alter GOTR containers, images, networks, files or volumes. The only reviewed outside-project write is the school nginx virtual host. Validate nginx and use a graceful reload, checking GOTR afterwards. Do not change shared/global or GOTR nginx configuration.

## Layout and release preparation

- Active compose: `/root/KnowledgeVine/docker-compose.yml`; root `.env` retains the original `20261015-114126` selector. Explicit API/web image/build/browser selectors use `20261123-145322`; the nginx configuration bind remains `20261105-220041/web/nginx.conf`. Retain the old nginx/TLS include releases and prior compatibility assets.
- Current immutable application release: `/root/KnowledgeVine/releases/20261123-145322/`, with `api/`, `web/`, a read-only probe and generic `operations/database.py` / `operations/maintenance.py`. Only the reviewed report migration was applied; never replay the full schema or bootstrap. Previous images/assets remain available. The database container, ports, private raw configuration, SMTP and keys are unchanged. Photo/report storage is inside the existing private persistent portal mount.
- Private photo bytes live in `/root/KnowledgeVine/.local/production/portal/photos` (UID 1654, mode 700), outside public assets and release artifacts. PostgreSQL contains metadata/audience/review/cleanup evidence only. Access expires at Monday 00:00 South African time; startup/minute cleanup deletes files and retries failures. Do not expose this path through static nginx or include ephemeral image bytes in indefinite backup archives.
- Protected `.local/production/`: generated PostgreSQL credentials, raw Compose env files, persistent portal keys, backup sets and release evidence. Never print or commit these files. Compose `env_file` **raw** format preserves existing SMTP special characters.
- `database.py configure/provision` are guarded initial provisioning tools, not an automatic application-startup migration path. Keep app and migration accounts separate; review future migrations and back up first. Do not rerun configure casually: it reads the preserved old school SMTP source.
- Initial admin was created with `docker compose ... run --rm --no-deps -T api --bootstrap-admin`, supplying the password through protected stdin. The image already has its dotnet entrypoint. Do not put passwords in arguments/logs or bootstrap on every startup. Existing admin/password changes must be preserved.
- Production API uses framework-dependent .NET/ASP.NET Core **10.0.14**, patched during the authorized October maintenance and retained from the actual previous immutable production image. The 23 November release adds managed PDF validation/application code, preserving the existing dependencies/native photo/runtime configuration. Existing nginx **1.31.6** is unchanged. No mutable image pull/runtime/host upgrade occurred. See the latest production record for exact image/artifact IDs. Never use a vulnerable runtime for recovery.

For another release, first get the user's deployment authorization, refresh the inventory/backup, build/test locally, sanitize published appsettings, stage and verify complete artifacts, and review the actual school proxy diff. The first-release cutover helper is baseline-specific and should not be reused blindly. Never overwrite active browser assets piecemeal. Keep rollback images/assets and DB/key material.

## Routine inspection

On Erebor:

```bash
cd /root/KnowledgeVine
docker compose -p knowledgevine ps
python3 -B releases/20261123-145322/operations/database.py status
```

Avoid raw `docker inspect`, environment dumps or Compose `config` output in shared logs: those may expose secrets. The read-only `scripts/inspect.py` emits a sanitized inventory, including protected configuration hashes and GOTR metadata, without querying any database.

## Manual backup and isolated restore verification

```bash
cd /root/KnowledgeVine
python3 -B releases/20261123-145322/operations/maintenance.py backup
```

This prints the new private backup directory and checksums. It backs up only `knowledgevine_live` via **`docker exec knowledge-db pg_dump`**, plus persistent authentication keys/private configuration/release compose/environment/school proxy. It never connects to host PostgreSQL. Keep a quiet verification window so record counts do not change during the restore comparison.

Use the exact new directory printed by that command:

```bash
python3 -B releases/20261123-145322/operations/maintenance.py restore-check /root/KnowledgeVine/.local/production/backups/YYYYMMDD-HHMMSS
```

The placeholder must be replaced with a real KnowledgeVine backup directory. The generic operations helper uses the currently deployed DB image ID without pulling a mutable tag. The immutable release's stage/scripts helper is specific to the original cutover rehearsal; do not rerun its candidate migration on a later backup. The generic helper verifies hashes, restores to a temporary PostgreSQL container with **no network or published ports**, checks schema/account counts and recoverable keys/config, and removes only its own temporary container/anonymous volume. This is verification, not a live restore command.

Copy successful recovery sets off-server through SSH and encrypt them using the separate private local recovery key before placing them in `/home/anrich/dev/backups/knowledgevine`. The first-release encrypted copies use Python cryptography Fernet; decrypt with the saved key to recover the tar.gz containing the dump, configuration/key archive, checksums and restore result. Keep that key safe and separate from copies of the archive. A lost key cannot decrypt the backup. No recurring scheduler, retention cleanup or encryption upload service is configured.

## Scoped application rollback

For the current combined release, read [report-card recovery boundaries](../../docs/production-report-cards-angular22-20261123.md#operations-and-recovery-boundaries). Prefer a forward fix or a reviewed frontend-only rollback keeping the compatible new report API and cleanup worker. Preserve temporary document deadlines and all new activity; an old API has no report cleanup worker. Never reverse the additive report migration after reports exist or restore an older database over later work. The completed private deployment helpers are baseline-specific and must not be rerun blindly.

Previous [Contact web-only recovery](../../docs/production-contact-refresh-20261121.md#operations-and-rollback) and [6 November client compatibility](../../docs/production-student-photo-permissions-20261106.md#operations-and-recovery) records are historical. Any fallback must still accept newer student-photo permission requests; preserve the working-copy protections below.

The earlier schema release added private working drafts and optional alert persistence. Read [its additional recovery boundaries](../../docs/production-next-improvements-20261102.md#recovery) before any rollback across that release. Its scoped helper refuses an automatic old-writer rollback after any working-copy generation exists. Preserve generations, submitted/released snapshots and new user activity. Never bypass legacy-write guards, run destructive schema Down or restore an older database over subsequent staff/parent work. Preview/sending switches remain independent of ordinary account email delivery.

The prior [name-correction release instructions](../../docs/production-name-corrections-20261101.md) and earlier material below are historical; their older helpers and schema rollback assumptions must not be applied blindly to this release.

The [17 October frontend rollback](../../docs/production-frontend-20261017.md) and first-release instructions below are historical, not commands for undoing the current schema release.

For this first release, the prior app assets were never overwritten. Recovery files are in:

`/root/KnowledgeVine/.local/production/releases/20261015-114126/previous/`

1. Check GOTR and the current KnowledgeVine state. Preserve any new KnowledgeVine DB/key/config data with a backup before rollback.
2. Restore the saved `docker-compose.yml` to the project root. Restore the saved root environment file if present; for this release `root-env-was-absent` records that the old root `.env` did not exist. Preserve the current release env privately before removing that release selector.
3. Confirm the original default API/web image tags still match the saved `knowledgevine-*:pre-20261015-114126` image IDs. Use those preserved images if a later build has moved a default tag.
4. Recreate **only `api` and `web`** with `docker compose -p knowledgevine up -d --no-deps --no-build api web`. Do not use `down`, `--remove-orphans` or volume removal. Leave the separate new PostgreSQL container/volume and keys intact.
5. Restore `previous/school-nginx.conf` to the school vhost only; validate `nginx -t`, then `systemctl reload nginx`. Check both school and GOTR HTTPS sites and compare GOTR container/service identities.

The `cutover.py` helper applied this scoped rollback automatically on its initial mount-order comparison stop, before the successful release. A portal/schema rollback needs a separately reviewed recovery plan; do not restore over live student data casually.

## Release completion checks

Verify school routes and live build hashes, login/logout and private API 401/no-store boundaries, Secure HTTPS cookies, persisted DB/keys and API-restart session persistence. Check manifest/worker content type, `/portal/` scope and update headers. Confirm loopback app ports/unpublished database and actual resource use. Compare GOTR container IDs/images/state/start/restarts/mounts/ports/networks/configuration hashes and shared service identities. Keep the user's actual phone tests separate from desktop browser verification.

The final guide URL is deliberately unpublished until real phone screenshots/testing are complete. Keep `Portal:Mail:InstallationGuideUrl` unset until the PDF is verified. Future VM deployments still require the user's explicit go-ahead.


Current notification signing material is in `.local/production/portal/notification-keys/` inside the existing private persistent mount (UID 1654; directory 700/file 600). Operations backups include it while excluding ephemeral photo bytes. The latest fresh recovery set is `.local/production/backups/20261105-220947`, isolated-restore verified with an encrypted off-server copy recorded in the current release document. Earlier pre/post-schema backups remain retained. Real delivery and an updated accepted privacy notice require separate approval; do not switch Preview to Live as routine maintenance.

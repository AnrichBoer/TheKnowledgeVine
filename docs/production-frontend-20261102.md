# Production frontend release — 2 November 2026

Frontend **`20261102-131859`** is live on Erebor following the user's explicit deployment request. The cutover started at **15:36:51 SAST** and the deployment plus loopback/public verification finished at **15:36:55 SAST** (4.5 seconds). Only `knowledge-web` was recreated. This is the combined cutover/check interval; a separate exact HTTP outage duration was not measured.

Live homepage: <https://www.knowledgevinemontessori.co.za/home>.

## Included changes

- Removed the expired Open Day banner, popup startup/import and event-specific contact heading/prefill. Old `/contact?enquiry=open-day` links display the normal contact form. The retired campaign is absent from the current entrypoint bundles; historical source/artwork remains available.
- Replaced the lower Why Knowledge Vine photograph with the supplied classroom photo of a child exploring a book about the planets. Original 1200×1600 JPEG bytes are preserved as `assets/images/home-discovery.jpg`, with descriptive alt text and top-aligned square framing. SHA-256: `51e304db3dd0fa98eb72ef65600d9aaba90a94149c35d9d2b492683842f36258`.

The API and database/schema remain on **`20261101-220523`**. Teacher autosave, Today, parent-alert Preview/sending-disabled settings, current accounts/passwords and all other portal behavior are unchanged. No VM deployment or Samsung/Android installation change was included.

## Deployment and preservation

The new immutable frontend is `/root/KnowledgeVine/releases/20261102-131859/web/`. Image `knowledgevine-web:20261102-131859` is `sha256:ff0edc5c715cb3f04df77b468ce3efc4a397a1f2aaa883ca10d6ce53b5cbb8dd`. It uses the previously running web image as its base, preserving the nginx binary and copied nginx configuration. Public files/directories are 644/755. Only web image/build and browser/nginx bind-source paths changed in root Compose; parsed API/database and other web settings are identical. Root `.env`, loopback ports 8082/8083, web proxy address and unpublished database are preserved.

Fresh before/after checks show:

- API and database container IDs/images/start/restart state, runtime configuration, networks, ports and mounts are unchanged. API binary, private configuration and authentication/notification key hashes match. No database connection, query, migration, bootstrap, seed or restore was performed by this deployment.
- All **four GOTR containers** match their complete sanitized baseline metadata. All **24 protected configuration hashes** and nginx, Docker and host PostgreSQL service identities match. GOTR HTTPS returns 200. No GOTR database query, container change or shared-service restart/reload occurred.
- No host package/runtime update, reboot, SSH/firewall change, global Docker cleanup, account/password change or real email/push was performed. Weekly private photo storage was neither copied nor modified.

The first tool upload was interrupted before staging/cutover. SSH recovered without configuration changes; both sites and container identities were checked before the successful resumed upload. Live assets were never overwritten piecemeal.

## Verification

- The **10 focused application/contact tests**, production frontend build and original-to-built-photo hash check pass.
- **Six PWA tests**, including upgrade from the actual prior production build, pass. Unsaved-edit reload protection and private-response bypass remain intact.
- All **85 current files**, plus **37 prior hashed JavaScript/CSS compatibility files** for already-open sessions, match through both server loopback and public HTTPS. Nine deep links per origin, private 401/no-store responses, Secure antiforgery cookie, JPEG MIME, worker scope `/portal/` and worker/manifest revalidation checks pass.
- Independent enforced security verifier passes **14 deep links, 13 private unauthorized endpoints and 85 current assets**, including error/redirect/304 headers and existing HSTS `max-age=300`.
- Live browser review confirms the homepage has no event banner/dialog, the supplied photograph loads with the intended crop, public/portal navigation remains available and the retired contact enquiry URL opens an empty normal form. No authenticated staff/parent records or contact messages were submitted.

![Updated live lower homepage](portal-designs/homepage/production-discovery-photo-20261102.png)

## Frontend recovery

Retained prior web image: `knowledgevine-web:pre-20261102-131859`, ID `sha256:32966a68a5cd6abea5d4afc9717b84a54f19a4da0f712c7d6c650ca412150f17`. Original browser assets remain untouched at `/root/KnowledgeVine/releases/20261101-220523/web/browser`. Root Compose and nginx configuration were saved privately before cutover. Private evidence/helper/recovery files are at `/root/KnowledgeVine/.local/production/releases/20261102-131859/`, with owner-only off-server copies under the local repository's ignored directory of the same release ID.

For an authorized rollback of this frontend release, first verify no subsequent release has changed Compose, restore **this release's** `previous/docker-compose.yml` to `/root/KnowledgeVine/docker-compose.yml`, then run from that project root:

```bash
docker compose -p knowledgevine up -d --no-deps --no-build --force-recreate web
```

Verify both sites and preservation evidence afterwards. Do not recreate the API/database, restore keys/database, reverse schema migrations or use an earlier schema-release rollback helper for this frontend-only rollback. The guarded helper also verifies the expected current Compose bytes before restoring them.

No new database backup was needed or taken for this zero-database change. The most recent encrypted, isolated-restore-verified application/database/key recovery sets remain those recorded in [the API/schema release](production-next-improvements-20261102.md). Existing maintenance backups read the actual root Compose file and therefore preserve the split API/web release layout.

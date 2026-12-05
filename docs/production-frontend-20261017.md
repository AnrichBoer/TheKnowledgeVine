# Production frontend release — 17 October 2026

Release **`20261017-174427`** was deployed to Erebor at **19:47 SAST** after the user's explicit authorization. It installs the frontend reviewed on the testing VM in `home-photos-20261017-173353`.

Live website: <https://www.knowledgevinemontessori.co.za/home>.

## Included changes

- Current/history admin lists: Active accounts and Enrolled students by default, with Inactive / Left school and All history filters.
- Parent Portal navigation styled consistently with the other public links; updated Open Day popup logo.
- Refreshed About Us page introducing Kaylynn, her replacement portrait, accessible authentic diploma-excerpt preview and the two newer school photos.
- All six homepage photos: edited main banner, four category-matched cards and the lower practical-life photograph.

The installation guide remains unpublished pending actual-phone checks; no email setting was enabled or changed.

## Deployment and preservation

Only **`knowledge-web`** was recreated. Its new image is `knowledgevine-web:20261017-174427`, built from the previously running production image with the same nginx runtime and configuration. It mounts the immutable new browser directory and copied, unchanged nginx configuration under `/root/KnowledgeVine/releases/20261017-174427/web/`.

The root Compose file changes only the web image/build and bind-source paths. Parsed API/database configuration is identical. The root `.env` remains unchanged, selecting original API release `20261015-114126`; the web entry is explicitly pinned to its newer release. API/web stay on **127.0.0.1:8082/8083**, and PostgreSQL remains unpublished. No shared nginx edit/reload, host package/runtime update, daemon restart, migration, admin bootstrap, password change or email occurred. The testing VM was not accessed or changed.

Before/after and post-browser comparisons confirm:

- API/database containers, all eleven application/history-table fingerprints, migration history, authentication keys, protected credentials/settings and API binaries are unchanged.
- All nine other existing containers are unchanged, including all seven GOTR active/fallback/stopped containers: IDs, images, state, start/restart details, ports, networks, mounts and runtime configuration.
- Protected GOTR/shared nginx/PostgreSQL configuration files and host nginx, Docker and PostgreSQL process identities are unchanged. No host PostgreSQL or GOTR database connection/query occurred.
- Both KnowledgeVine and GOTR return HTTP 200 over verified HTTPS.

## Validation

All **112 frontend tests** and **5 production-worker checks** pass. The production build is byte-for-byte identical to the reviewed VM artifact; its initial bundle is **444.50 kB**.

All **70 files** match through both server loopback HTTP and public HTTPS. Six deep links per origin resolve to the correct index; private session requests return 401/no-store. Verified Secure antiforgery cookies, worker scope `/portal/`, worker/manifest MIME and revalidation headers, and production-only 404s for development diagnostics and the unpublished guide.

Live browser checks covered all homepage photos, matching navigation, the popup logo, Kaylynn's portrait/diploma dialog, Escape-to-close, both school photos, phone navigation and the portal sign-in page. Desktop/390px layouts load correctly without horizontal overflow. No school records were created or edited, no production sign-in/reset was submitted and no real-phone installation result is claimed.

![Live homepage](website-designs/production-20261017/home-desktop.jpg)

## Backup and rollback

Before cutover, the KnowledgeVine-only database/key/config backup at `/root/KnowledgeVine/.local/production/backups/20261017-174630` passed a network-isolated PostgreSQL restore check. Its temporary container/volume was removed. An authenticated encrypted off-server copy is saved at `/home/anrich/dev/backups/knowledgevine/portal-before-frontend-20261017-174427.enc`; decryption round-trip and checksums pass. Keep the existing separate private recovery key safe.

The prior image is retained as `knowledgevine-web:pre-20261017-174427`. The prior assets remain untouched in `/root/KnowledgeVine/releases/20261015-114126/web/browser`. Saved Compose/environment and private baseline, result and preservation evidence are under `/root/KnowledgeVine/.local/production/releases/20261017-174427/`, with local verification copies under the repository's ignored `.local/production/releases/20261017-174427/`.

For a deliberately authorized frontend rollback, restore only that release's `previous/docker-compose.yml` to `/root/KnowledgeVine/docker-compose.yml`, then run `docker compose -p knowledgevine up -d --no-deps --no-build --force-recreate web` from the project root. The unchanged root environment selects the preserved original API/web release. Verify both public sites and preservation fingerprints afterwards; do not restore the database/keys or recreate API/database for this frontend rollback.

The current backup helper is at `releases/20261017-174427/scripts/maintenance.py`. It archives the actual root Compose file, allowing API and frontend releases to differ. The helper was checked with the successful backup/restore exercise. Recurring backup scheduling/retention remains a separate pending operational decision.

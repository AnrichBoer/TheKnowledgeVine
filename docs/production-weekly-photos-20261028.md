# Production weekly photos — 28 October 2026

Release **`20261028-042720`** is deployed and verified on Erebor. Automated cutover verification completed at **06:35 SAST**, followed by independent public HTTPS/security and actual-browser checks. The user explicitly authorised this deployment after the [local/VM photo build](portal-weekly-photos-testing.md). This follows [production release `20261022-201039`](production-parent-notes-20261022.md).

## Behaviour now live

Teachers have **Photos** beside Daily updates: take a photo using the phone's native file picker or choose gallery images, select one student's family or an explicit school-wide group audience, identify visible assigned children, add an optional caption and submit up to five still images. JPEG/PNG/WebP/HEIC are processed into oriented, metadata-stripped JPEG downloads and thumbnails. Incoming originals are discarded after successful conversion.

Admin records the school's verified **family/group photo permissions** under Photos, including their evidence/source. Permissions start disabled/unknown. Existing portal setup/privacy acknowledgement is not treated as photo consent, and no permissions were fabricated for existing children. Public marketing permission remains separate. Admin must review every actual photo, caption and audience before approving; private change requests and withdrawal are available. The exact approved content is immutable.

Parents see separate child and classroom galleries with a full-size viewer and per-image JPEG download. Approval and **submission-day 16:00 South African time** are both required. Photos expire at **the end of Sunday**, enforced as exclusive next-Monday 00:00 Africa/Johannesburg; they do not roll into the following week. Viewing and new downloads fail at the boundary independently of cleanup. Startup/minute cleanup removes expired/removed/withdrawn files, thumbnails and abandoned drafts with retries. Already downloaded copies cannot be recalled.

Photos do not delay daily-report approval/release, alter permanent written-note history or send emails/push notifications. Group recipient students are snapshotted at approval, and requests still require current parent links, enrolment and applicable permission. See [limits, privacy and test instructions](portal-weekly-photos-testing.md).

The immutable notice is now **`privacy-2026-10-27-v1`**, including section 16 on weekly photographs. Earlier legal resources and acceptance evidence remain unchanged. Existing parents were not assigned invented new acceptances.

## Database, files and runtime preservation

Only migration **`20261027183138_WeeklyPortalPhotos`** was applied, in one transaction, to the dedicated **`knowledgevine_live`** database through its migration role. It adds four tables (`photo_posts`, `photo_assets`, `photo_permissions`, `photo_events`), five functions and four protection triggers. The resulting schema has **ten migrations, 20 public tables, 27 functions and 15 triggers**. All four new tables were empty before reopening. Photo audit is append-only; runtime deletion/update restrictions were verified alongside existing parent-note and acceptance protections.

All rows in the **15 preexisting application tables** matched quiet-window fingerprints after migration and before reopening. Existing seven accounts, three students, four parent links, two teacher assignments, nine daily updates, nine review revisions, two reminder records, one legal acceptance and four parent messages were preserved, including current password/security metadata. The first post-opening comparison also matched exactly. No development/VM records or fictional photo fixtures were copied.

Photo bytes are outside PostgreSQL and public website assets. Production uses **`/root/KnowledgeVine/.local/production/portal/photos`**, visible only inside the API as **`/var/lib/knowledgevine/photos`** through its existing persistent portal mount. `Portal__Photos__Path` was explicitly added to the API's Compose environment. The new folder belongs to UID 1654 with mode 700. No new public file route or database port was introduced. Database/key/config backups deliberately exclude these ephemeral photo bytes; do not add indefinite copies of originals/thumbnails to future backup jobs.

Only **`knowledge-api`** and **`knowledge-web`** were stopped/recreated. Ports remain **127.0.0.1:8082/8083**, with the dedicated PostgreSQL 18.6 container ID, volume and external school network unchanged. API persistence mounts, private env files/root `.env`, SMTP and protection keys are preserved. The single new API environment setting is the private photo path; other environment values match. Existing **.NET 10.0.13** and **nginx 1.31.6** image layers were inherited without pulls or host/runtime upgrades.

## School proxy and other-client protection

The only host nginx file change was adding `client_max_body_size 16m;` inside **the school's existing `/api/` location** in `/etc/nginx/sites-available/knowledgevinemontessori.co.za`. The new web container also has that scoped API limit. No global/client nginx configuration changed. Existing school security headers and camera restrictions remain enforced; native file capture does not add a live embedded camera stream.

`nginx -t` passed before and after the school-only edit. A graceful reload preserved the nginx master process and recorded shared service identities. The vhost still uses the unchanged security-header include from `/root/KnowledgeVine/releases/20261021-173507/web/school-https-security-headers.conf`; retain that prior release.

All **13 GOTR containers**, including running, fallback/rollback and stopped instances, retained IDs, images, states, starts, restart counts, mounts, ports, networks and configuration hashes. Protected client/nginx/host PostgreSQL file hashes match, and shared Docker/nginx/PostgreSQL service identities are unchanged. GOTR HTTPS returned **200** before and after deployment. No host PostgreSQL or GOTR database connection/query, client-file write, Docker restart, global cleanup or prune occurred.

## Verification

- The deployed application files match the **exact VM-tested API/browser artifacts**. The build passed **216 backend tests**, **194 frontend tests** and VM real-browser individual/group upload/review/download/390px checks. No application changes were introduced during production preparation.
- **Six current-production-to-new PWA upgrade checks** passed before cutover. Private media remains excluded from worker caches, and the application worker retains `/portal/` scope.
- A network-isolated, credential-free decoder preflight successfully converted the primary still of a multi-image HEIC sample using Erebor's inherited runtime. The initial test failed before any outage/migration because its read-only container lacked writable temporary storage. Supplying private writable temporary storage, matching the application worker's arrangement, passed without changing application/runtime versions. Active services stayed unchanged throughout staging.
- The new assembly was exercised against the actual dedicated school database in a **read-only transaction** using the runtime role: one active teacher's worklist/two students, eleven current/historical editors, two active parents' three child links/six released feed rows, nine admin review details, weekly reminder/legal documents, nine parent-message views and five photo-role views. No production note, review, permission, photo or account was created/changed by the probe.
- Deployment verification passed **13 deep links and all 80 frontend files per origin** through loopback HTTP and public HTTPS, plus private 401/no-store responses, Secure antiforgery cookies, worker/manifest scope/MIME/revalidation, both legal resources and API assembly hash.
- Independent HTTPS security verification passed **14 deep links, 13 private unauthorised endpoints and 80 assets**, including redirect/error/304 headers and HTTPS-only HSTS `max-age=300`.
- A generic, non-personal **2 MiB unauthenticated POST** reached the photo endpoint's 401/no-store boundary through the public school proxy. This verifies that the old 1 MiB proxy ceiling no longer blocks larger requests without creating a school record or granting anonymous upload access.
- Actual public browser: the clean sign-in page rendered, the 27 October privacy notice included weekly-photo processing/expiry, the new admin photo route redirected an anonymous visitor to login, and no browser warnings/errors were recorded. No live password reset, sign-in attempt, school-data write, photo permission or legal acceptance was fabricated for browser verification.
- API/web are running with zero restarts, the dedicated database is preserved, and the temporary isolated restore container/volume was removed. VM services were not accessed/changed by this deployment.

**Actual iPhone/Android testing remains:** native camera/gallery choices, real HEIC/orientation samples and download/save behaviour in Safari/Chrome/installed apps. The public HTTPS portal now provides a reachable address for these user tests; desktop width/decoder checks cannot establish phone OS behaviour.

## Start testing

1. Open [the live portal](https://www.knowledgevinemontessori.co.za/portal/login). Accept the installed app's Update app prompt or close/reopen it after saving unfinished work.
2. As admin, open **Photos → Student photo-sharing permissions** and record the school's actual permission for the relevant student. Unknown permissions remain off; no new blanket consent is inferred.
3. As the assigned teacher, upload an appropriate individual photo, confirm the identified child/audience and submit it. Review and approve as admin, then check that the linked parent sees it after 16:00 and can download it.
4. Test group sharing separately, identifying every visible child and verifying their group permission. Check the displayed Sunday deadline, phone camera/gallery and save behaviour. Avoid changing the server clock or bypassing review for a test.

## Recovery evidence

Fresh pre-migration recovery set: **`/root/KnowledgeVine/.local/production/backups/20261028-043336/`**. PostgreSQL dump and key/private-config/Compose/school-proxy archive passed checksum verification and a network-isolated restore matching all 15 original application tables. The temporary restore container and anonymous volume were removed. Photo bytes are not in this archive.

Authenticated encrypted off-server copy: **`/home/anrich/dev/backups/knowledgevine/portal-pre-20261028-042720.enc`**. Archive members/checksums, isolated restore evidence and encryption/decryption round-trip passed using the existing separately kept recovery key. An initial copy attempt overlapped restore completion and stopped before creating an encrypted file; the completed restore was then copied and verified successfully. Backups remain manual.

Private inventory, quiet-window fingerprints, migration/read-only probe, backup/restore, Compose/proxy and final preservation evidence lives under **`/root/KnowledgeVine/.local/production/releases/20261028-042720/`**, with ignored local copies. Immutable application/schema/operations files are under **`/root/KnowledgeVine/releases/20261028-042720/`**. Current Compose pins API/web to that release and keeps the database unchanged. Prior `20261022-201039` images/assets and the saved previous Compose/school proxy remain available.

Prefer a reviewed fix forward after school activity resumes. The scoped helper can restore previous API/web Compose/images and only the previous school proxy, retaining the additive database and keys. Review any new photo/notice/permission history before rollback; old images do not run the new photo cleanup worker. **Never restore the pre-upgrade dump over subsequent school activity**, remove the database volume, reverse the migration once photo/permission history exists or alter shared/client services. The reverse migration explicitly refuses to discard photo/permission history. Keep the private photo store inaccessible and apply cleanup/recovery rules if reverting application versions.

![Verified live sign-in page after the photo deployment](portal-designs/weekly-photos/production/live-login.png)

# Contact page refresh — local build and deployment preparation

Prepared **21 November 2026**. The user initially approved local implementation and deployment preparation. They subsequently authorized Erebor deployment and one real enquiry test. **Completed:** frontend `20261121-103420` is live; see [actual rollout, permission recovery, preservation and email-test result](production-contact-refresh-20261121.md). The plan below records the original preparation scope; do not execute it again automatically.

## Included behavior

The public `/contact` page now follows Home/About: warm cream, forest green, gold details and Cormorant headings. It uses the existing school classroom photograph in an arched frame, a visit introduction, clear telephone/email/address links, Google Maps directions and a simpler enquiry card. The shared header/footer, Home, About and portal remain unchanged.

The four existing required enquiry fields and limits remain: name 100 characters, contact number 7–30, email 254 and message 4,000. The original `EmailService` endpoint/payload, trim behavior, duplicate-submit protection, confirmed-success reset and failure-preserves-draft behavior remain. Visible labels, associated validation errors, first-invalid-field focus, autocomplete, busy/read-only state and a live feedback region support keyboard/phone use. The visit link stays on `/contact` and focuses the form. Retired Open Day query links still open the normal form without prefilled event copy.

Only `contactus.html`, `contactus.scss`, `contactus.ts` and `contactus.spec.ts` changed in application source during this task. Dependencies, API, schema, configuration, legal/consent copy and notification behavior did not change. The classroom image already exists in production and its bytes are unchanged.

## Local verification

- **220 frontend tests pass**, including nine contact tests with a mocked email sender: validation, duplicate prevention, true/false API compatibility, success reset and failure/retry draft preservation. No real email/enquiry was sent.
- Production Angular build passes within the existing budgets, without warnings. The redesigned route no longer imports Material form modules; other routes retain their existing dependencies.
- **Six production PWA checks pass**, including upgrade from the locally retained last deployed frontend `20261105-220041`. Worker code, scope, manifest and private-response handling remain unchanged.
- Browser review at 1280, 768, 390 and 320 px found no horizontal overflow. Photo loading, phone form text sizing, anchor focus, four invalid-form errors and existing contact links were checked. No browser console errors/warnings were observed. This is desktop responsive testing, not a physical-device delivery test.
- [Desktop screenshot](website-designs/contact-refresh/local-desktop-20261121.jpg), [phone screenshot](website-designs/contact-refresh/local-mobile-20261121.jpg), [approved concept](website-designs/contact-refresh/approved-concept-20261121.png).

Local preview: <http://localhost:4200/contact>. The frontend dev server is running. The API was not started for this design task; live SMTP delivery was not tested.

## Frozen candidate

Candidate: `.local/production/candidates/contact-refresh-20261121/` (ignored/private).

- `web/browser/`: **83 built public files**; directories 755/files 644. These are the bytes to deploy, not a later working-tree rebuild.
- `web.tar.gz`: public browser files only, with normalized public permissions. Source, test logs, operation records, configuration, API binaries, databases, credentials, keys and private photos are excluded from this archive.
- `source/` and `verification/`: private source snapshots, task-only patch, complete source hashes, scope comparison, build/test/PWA logs and responsive-review evidence.
- `manifest.json`, `SHA256SUMS` and `verify.py`: immutable per-file hashes and an offline integrity/archive-scope check. Re-run `python3 <candidate>/verify.py` before later staging; verify the manifest hash below against this record as well.

The repository had unrelated existing modifications before this task. Do not commit/reset them, rebuild from later edits or package unrelated source/API changes. Package/lock hashes match the prior frozen production candidate. All stable public filenames other than `index.html` and `ngsw.json` match the last retained production build; JavaScript chunk filenames change with the new route/module graph.

## Deployment steps after authorization

1. Read current applicable instructions and [production operations](../deploy/production/README.md). Freshly inspect the actual active school Compose/web bind paths and immutable image, plus sanitized API/database/GOTR/shared-service metadata and protected configuration hashes. `20261105-220041` is only the last documented baseline; stop and reconcile newer changes rather than assuming it is still active. Do not query either school's or GOTR's business database for this frontend-only change.
2. Verify the frozen candidate and archive, upload into a new inactive KnowledgeVine release, and verify all hashes again. Keep source/logs/manifest/operations outside the public document root. Preserve the actual current web nginx binary and config using an immutable current base image; do not pull a new mutable image or install packages.
3. Preserve the current school Compose, frontend files and web image for rollback. Keep currently served prior hashed JS/CSS available for existing browser/PWA sessions without replacing the candidate's entrypoints, workers or current assets. Inventory current compatibility assets rather than assuming the historical count.
4. Prepare a parsed Compose comparison: only school **web image/build/browser bind-source paths** may change. Preserve existing nginx config/proxy behavior, API/database definitions, ports, networks, mounts, runtime restrictions, restart policies, environment and feature switches. API remains running; no database backup/restore, migration, seed or bootstrap is needed for this zero-database change. Existing recovery sets remain untouched.
5. Verify nginx syntax, public permissions and staged hashes before cutover. Recreate **only KnowledgeVine web**, using the fresh actual project configuration with `--no-deps --no-build`. No Compose down, global cleanup, volume operation, host update/reboot, SSH/firewall change or shared nginx reload/restart. Never recreate school API/database, GOTR or any other client/service.
6. Through nginx loopback and public HTTPS, check `/contact`, its classroom photo, all current assets and prior compatible hashed chunks; confirm Home/About/portal routes still load, the Open Day promotion stays removed, worker/manifest scope/MIME/revalidation/security headers remain, and private endpoints still deny anonymous access with no-store. Check retired `/contact?enquiry=open-day`, the visit fragment, validation and contact links. Send no real enquiry, email or push as a deployment test.
7. Compare API/database identities, private settings/key hashes, GOTR container/configuration identities and shared-service identities to the fresh baseline. Check both public sites. Record actual time, cutover/check interval, hashes and verification in a separate completed-deployment record and update operations only after success.

## Recovery

Use a forward fix or restore only the saved prior web selector/bind paths and recreate **web only**. Verify actual current Compose before rollback; do not restore an old whole-stack Compose blindly if it could roll the API backwards. Keep both old/new hashed frontend assets available for already-open clients. Preserve the current API, database, accounts, working drafts, photo permission evidence, private photos, authentication/notification keys and all subsequent user activity. Do not reverse schema, restore an older database, restart GOTR/shared services or use baseline-specific historical helpers without review.

### Frozen integrity references

- Manifest SHA-256: `2202dc6acced6f39f351ebf3e4b4a0d746ca02e43d57570d3936beae5bd98156`.
- Public archive SHA-256: `5c8ecf4fa83b9594db69ecd5ab6eb31c00ee1c451a903c1b67c81ef049b9a7bc`.
- Offline verifier passed for all **105 candidate files**, the **83 public files** and every archive entry/hash/permission. Rebuilds or later source edits require a new named candidate and new references; do not overwrite this one.

# Student report cards — implementation and VM verification

**Subsequent production release:** the user separately approved Erebor deployment, completed on 23 November 2026 as `20261123-145322`. See [production verification and recovery](production-report-cards-angular22-20261123.md). The local/VM status and pending-approval references below describe the earlier preparation stage.


Completed **23 November 2026**. [VM sign-in](http://127.0.0.1:8803/portal/login). Release `report-cards-20261123` includes the report-card feature and the already tested Angular **22.3.0** upgrade. **Erebor was not accessed or changed.** This follows the [approved design](portal-report-cards-proposal-20261123.md); production awaits separate approval.

## Using the feature

1. Sign in as admin and open **Report cards**. Select an enrolled student, report year and term, enter the title, choose a PDF and select **Save draft**.
2. Open **PDF preview** or download the saved file. Check every page and the displayed student, tick the confirmation and select **Publish report**. Publication is immediate; the daily-note 16:00 rule remains unchanged.
3. The linked parent opens **Report cards** from navigation or the daily-dashboard shortcut, selects their child, then views or downloads the PDF. Its exact South African download deadline is shown.
4. Use **Replace** for a correction. The old PDF stays available until the new checked file is published. Publication blocks the old URL and queues those bytes for deletion. The original deadline is retained. **Withdraw** immediately blocks further access; its confirmation explains that saved personal copies cannot be recalled.

PDFs are limited to **10 MiB and 50 pages**. Published reports expire **30 days from first publication**; saved drafts expire after at most **seven days**, or sooner when correcting a report near its deadline. Expiry is not a Sunday cutoff and is not shortened by the daily-note calendar-year filter. School originals and parents’ saved copies are outside portal cleanup. No email or push alert was added.

## Storage, access and cleanup

- Private bytes live at `Portal:Reports:Path`, configured on the VM as `/var/lib/knowledgevine/report-cards` inside the existing portal mount. Its directory is UID/GID 1654, mode 700; generated UUID subdirectories are 700 and PDFs are 600. No PDF, extracted text or thumbnail is stored in PostgreSQL or public assets. No thumbnails are generated.
- Two additive tables, `student_report_cards` and append-only `student_report_card_events`, hold immutable file/student/period metadata, versions, publication/correction/expiry and minimal deletion evidence. A partial unique index permits one published report per student/year/term. Report rows cannot be deleted by the runtime role, and audit events cannot be updated/deleted. Existing tables/functions/triggers are unchanged.
- Every list, view, download and range request rechecks active account/role, enrollment, current family link, status, deadline and file presence. Teachers receive no report-card rights. Deactivation, departure, unlinking, withdrawal and replacement block further access. IDs are not authorization.
- Files use safe inline/attachment PDF responses, `private, no-store`, `nosniff`, no-referrer and a restricted sandbox policy. The service worker has no private data cache. No private PDF is replayed when offline or expired.
- Managed **PdfPig 0.1.16** validates structure, every page, decoded/indirect objects and file bounds in a separate validator-only process, with a 20-second timeout, 256 MiB managed-heap limit and single concurrent validator. Invalid/encrypted PDFs, forms, scripts, automatic/remote actions and embedded payloads are rejected. This is conservative PDF validation, **not an antivirus guarantee**. There is no external scanning service or host/native package installation.
- Upload IDs support safe retries; student/file identities and versions are fixed for a draft. Publication verifies the confirmed student/hash/version. Original bytes are retained, not silently rewritten. A 512 MiB/200-undeleted-file ceiling bounds this temporary store.
- The startup/minute worker blocks access independently of deletion, removes expired/withdrawn files, retries failures and reports pending/error status to admins. Interrupted orphan upload directories have a bounded cleanup path. Success is recorded only after actual removal. Only the dedicated UUID directories are eligible; symlinks/unexpected entries fail closed.
- Privacy Notice **2026-11-23-v1**, section 17, describes temporary report delivery and personal/school copies. Every previous notice and consent record remains unchanged and retrievable. Existing users are not silently assigned new acceptance evidence.

## Checks completed

| Check | Result |
| --- | --- |
| Backend regression suite | **279 passed**, no failures/skips |
| Frontend regression suite | **242 passed** |
| Production build | Passed without warnings; **485.75 kB** initial, existing 500 kB warning budget unchanged |
| Production service-worker tests | **8 passed against each baseline**: frozen live Angular 20 Contact build and prior VM Angular 22 build |
| Dependency advisory checks | npm and NuGet/transitive checks reported no known vulnerabilities when checked |
| Isolated VM HTTP workflows | **23 assertions passed**, plus startup-expiry/file-deletion and final web security checks |
| Final normal VM web security | **16 deep links, 17 anonymous private 401/no-store boundaries, all 73 current asset hashes**, MIME/scope/cache and error/redirect/304 headers passed |

Backend checks cover malformed/active/escaped/encrypted PDFs, roles/CSRF, exact-student confirmation, idempotency, stale reviews, replacements/deadline preservation, wrong family, unlinking/departure, cross-year availability, ranged downloads, missing files, actual deletion/retry and restricted DB privileges. Original local application-table fingerprints match the pre-change snapshot; only the expected migration-history append occurred.

The isolated VM stack used an **internal network with outbound access blocked**, schema-only empty database, fictional accounts/students/PDFs, separate credentials/keys and no real mail/push. It ran the actual staged API/native/runtime and nginx images. Browser testing exercised upload, saved draft, native PDF preview, exact confirmation/publication, parent view, child switching, withdrawal/cancel/focus and sign-out. A parent download was saved and matched the uploaded PDF’s SHA-256. The parent list excluded the other family’s student. Actual startup catch-up removed an expired fictional PDF and recorded deletion. No original school record was used for those flows.

Browser layouts were checked at 390, 768 and 1280 px without measured horizontal overflow; checked final flows had no console errors. A new-screen sign-out guard bug was found, fixed and regression-tested before deployment. The PWA rollback harness now waits for manifest completion before opening the rollback client, covering both same-worker content changes and Angular-major worker changes. Private PDF cache checks remain enforced.

Physical iPhone/Android save/share and phone-native PDF viewer behavior remain manual device checks. Desktop native preview and actual PDF download were verified; desktop size emulation is not a substitute for those device checks. HTTPS/Secure-cookie behavior remains covered by existing tests; the HTTP VM correctly omits HSTS. No production HTTP/server probe or real account-email test was made.

Screenshots use fictional records: [admin desktop](portal-designs/report-cards/vm-admin-desktop-20261123.jpg), [parent](portal-designs/report-cards/vm-parent-20261123.jpg), [parent phone size](portal-designs/report-cards/vm-parent-phone-20261123.jpg).

## VM deployment and preservation

Stopped/recreated **only KnowledgeVine API and web**. Stop-to-verified window was approximately **13 seconds**, **13:47:39–13:47:52 SAST**. The database container and six GOTR rehearsal containers were untouched. No host/SSH/package/runtime/proxy change, shared-service restart, bootstrap, seed or VM-clock change occurred.

Fresh private DB/config/key backups were taken. Both the initial consistent exported snapshot and the final quiet dump were restored into an isolated, unpublished, **networkless** container using the actual deployed PostgreSQL image. All **26 original table fingerprints** restored exactly. The reviewed additive migration was rehearsed there; all 25 original application tables remained unchanged. Keys/configuration were recoverable. Only its own labelled restore resources were removed.

Applied only **`20261123105511_StudentReportCards`**, moving the VM from **13 migrations / 26 tables / 30 functions / 18 triggers** to **14 / 28 / 32 / 20**. Both new tables were empty at handover. All original application rows, existing function/trigger definitions, accounts/passwords/roles/links, notes/drafts/reviews, consent/name evidence, photo metadata/private files, reminders/messages/notification data and keys were preserved. The existing raw VM environment was retained with only the report-path setting appended. SMTP, Preview switches, ports, networks, mounts, user and restart/security settings were preserved.

Images retain **.NET/ASP.NET Core 10.0.14**, the native-photo library hash and **nginx 1.31.7** from the actual previous immutable VM images; no mutable pull or runtime upgrade occurred. Complete container configuration comparison allows only the proven Docker-generated hostname and empty DNS `null`/`[]` representation differences. All seven other container identities/configurations and host service identities match the baseline. All 73 new public files and 62 retained prior hashed JS/CSS assets match through nginx. The new build and report-card notice also rendered through laptop port 8803.

Private recovery, previous assets/images and verification evidence are under VM `.local/vm/deployments/report-cards-20261123/`. The verified quiet dump/config/key set was also copied privately to laptop `.local/report-cards-20261123/vm/quiet-recovery/` and hashes rechecked. **Neither backup contains private weekly-photo or report PDF bytes.** Post-release configuration is archived separately. No indefinite media copies were introduced.

All three temporary QA containers, their DB volume/network, private fixtures/keys and credentials were removed. The QA SSH forward and laptop fixture credentials/cookies were removed. No fake reports/students/users were inserted into the normal VM database.

## Combined candidate and recovery boundaries

Frozen candidate: `.local/production/candidates/report-cards-angular22-20261123/`. It contains **33 sanitized API files, 73 frontend files and the single narrow migration**, plus private manifests/verification/source hashes. No database, credentials, private keys, fixtures or private media is included. Public appsettings contain logging/AllowedHosts only. The earlier Angular-only candidate is superseded for the intended combined release.

| Artifact | SHA-256 |
| --- | --- |
| Combined artifact archive | `ba48f6c441d31c51064d93c2198dc1586762946dd61daadb1e1db828877ab0c7` |
| File manifest | `f3629838571c384538a68a07e37fede325de6b37fdbe08faa55a2411324a4254` |
| API assembly | `37d6e34ad2a996dbbfa2763305bbc36a5d0e3172ca74166efd6c8e9d2f7da399` |
| Frontend index | `9a9802b3db8350dad6096d586ab47606bab39987d43009bbe1e187607b86249f` |
| Worker manifest | `abaeae43775f21fc049cc85499a26b704e3be33e2f3bd694e64990993ba5b786` |

For later production authorization, freshly inspect actual Erebor state, preserve its own patched API/native-photo/nginx bases and configuration, verify scoped DB/config/key recovery, configure its own private persistent report path and apply only the missing reviewed migration. Preserve real-alert Preview/off settings, old hashed chunks, current media and all client work. No GOTR, host/package/SSH or shared-service changes are needed. Never copy VM keys/credentials/databases or rerun bootstrap/full schema.

VM rollback references: `knowledgevine-api:vm-before-report-cards-20261123`, `knowledgevine-web:vm-before-report-cards-20261123`, `previous-api-publish/` and `previous-browser/` in the private release directory. Prefer a forward fix or frontend-only rollback keeping the new report API/cleanup running. Preserve report rows and original deadlines/new work. **Never restore an older database over later activity, reverse the migration after reports exist, bypass earlier generation guards or revert to a vulnerable runtime.** Before a whole-API rollback, separately resolve ongoing report access and expiry cleanup; an older API has no report worker. Completed one-time helpers must not be rerun blindly.

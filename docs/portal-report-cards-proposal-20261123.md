# Private student report cards — approved design, 23 November 2026

Status: **approved, implemented locally and deployed to the VM on 23 November 2026** after the user said “That sounds perfect, please go ahead.” The defaults below were adopted for this first version. See [actual implementation, tests, VM preservation and recovery](portal-report-cards-testing-20261123.md). **Erebor was not accessed; production deployment still requires separate approval.** The combined report-card/Angular 22 candidate supersedes the earlier Angular-only candidate.

Designs: [admin](portal-designs/report-cards/admin-concept-20261123.png), [parent desktop/phone](portal-designs/report-cards/parent-concept-20261123.png). [Generation prompts and references](portal-designs/report-cards/design-prompts-20261123.md). Fictional students/documents only; these are mockups, not functioning screens.

## Approved first-version behavior

- Admins upload one PDF for one selected enrolled student, supply a report title/term/year, preview it and deliberately publish. Draft uploads are private to administrators. No report authoring/grading system is needed.
- PDF-only, **10 MiB maximum per file**, with an actionable error for unsupported or excessive uploads. The school retains its original report outside this temporary delivery feature.
- Publishing makes that exact PDF available immediately to the student's currently authorized linked parents. Reports use their own publication action, separate from the existing daily-note/photo 16:00 release. Teachers do not acquire new upload/read rights through this feature.
- Interpret one month as **30 days from successful first publication**, rather than a shared calendar cutoff. Store an exact expiry instant; show its South African date/time to admin and parent. A late upload still receives the full window. Cross-year reports remain available for their own window; the daily-note current-year filter is not reused for report cards.
- Parent navigation gains Report cards; the daily dashboard also provides a small available-report shortcut. Each child has its own list/card with title, student, published date, View report, Download PDF and clear download deadline. Use the phone/browser PDF viewer with a download fallback; provide no public document URL.
- Existing account/role/family/enrollment restrictions apply at every list/preview/download request. Unlinking/deactivating a parent or ending enrollment immediately ends access even before expiry. Access by another linked parent is only within that child's authorized family.
- Use one published report per student/term/year, with a new, explicitly confirmed replacement flow. Uploading or editing a title must not silently replace a published file. Stale admin actions must fail safely. Replacing a report blocks old file URLs and preserves the original expiry; changing the academic period creates a distinct report. An administrator can withdraw an incorrect report immediately.
- Unpublished abandoned drafts/temporary processing files also need bounded retention: use seven days for saved drafts, shorter cleanup for incomplete uploads. Show the draft deadline in the actual admin interface. Replaced/withdrawn file bytes should be removed promptly; never keep PDF versions in an indefinite report archive.

The approved first-version defaults are 30 days from first publication, seven-day drafts, PDF-only, 10 MiB/50 pages, and corrections that retain the original deadline.

## PostgreSQL and private storage

Keep PDF bytes in a dedicated private persistent directory inside the existing school portal mount, for example `/var/lib/knowledgevine/report-cards`. PostgreSQL stores generated file keys and metadata; it does not store PDFs, thumbnails or extracted report text. Do not reuse the image decoder or photo/week-specific tables for PDFs.

Implemented additive tables:

| Table | Columns / purpose |
| --- | --- |
| `student_report_cards` | `id`, `student_id`, `title`, `academic_year`, `term`, `status`, `original_filename` (sanitized display only), `byte_size`, `sha256`, `page_count`, `uploaded_by_user_id`, `action_by_user_id`, `published_by_user_id`, `uploaded_at`, `published_at`, `first_published_at`, `expires_at`, `replaces_report_id`, `withdrawn_at`, `deleted_at`, `cleanup_last_attempt_at`, `cleanup_error`, `version`. One row per immutable uploaded document. The storage key is derived from its UUID and the type is always PDF; no arbitrary URL/path/type column is accepted. |
| `student_report_card_events` | `id`, `report_card_id`, `actor_user_id` (nullable for cleanup), `kind`, `occurred_at`, minimal version/file-identity metadata. Record upload/publication/replacement/withdrawal/deletion outcomes without PDF bytes, document text or long-lived previews. |

The replacement draft references its predecessor. Publishing atomically verifies the predecessor/version and makes the new row current while withdrawing the previous row and queuing its file for removal. A database constraint permits only one currently published report per student/term/year. Preserve the predecessor's first-publication/expiry boundary for a correction. Never overwrite published bytes in place: every old and new file retains its own cleanup record, and failed publication leaves the old report available. Historical rows retain only minimal metadata after deletion.

Reuse existing users, students and family links, plus the established CSRF, role/session/concurrency and no-store protections. Add narrowly scoped model/migration/runtime permissions; no bootstrap, permission backfill or replay of existing schema. The exact uploaded version/student association must be the one previewed and confirmed for publication.

## File safety, expiry and recovery

Validate allowlisted extension, MIME, actual PDF signature/structure and size; an extension check alone is insufficient. Reject invalid, encrypted/password-protected or active-content/embedded-payload PDFs the application cannot safely validate. Use maintained local PDF validation/inspection in a resource/time-limited process; scan/sanitize locally as appropriate before publication. Do not send children's reports to public scanning/preview services. Generate storage names, prevent path traversal/symlink traversal and keep PDF files outside public static content with no executable permissions. The implementation uses managed PdfPig 0.1.16 in a bounded validator-only process, verified on the current VM runtime; no new native or host packages are required. See [OWASP file-upload guidance](https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html) and [ASP.NET Core upload guidance](https://learn.microsoft.com/en-us/aspnet/core/mvc/models/file-uploads?view=aspnetcore-10.0).

Authenticated inline preview/download routes must recheck current authorization, publication, file identity and expiry, including PDF range requests. Set safe content type/disposition, no-store/nosniff and an appropriate restricted PDF preview policy. Keep files outside service-worker caches; no offline private report archive. Do not rely on unguessable IDs or UI route guards as authorization.

Block new view/download requests immediately at `expires_at`, even if cleanup is delayed. A small worker can reuse the existing startup/minute cleanup pattern while operating only on this dedicated generated-key directory. Delete PDFs, temporary files and any generated previews; record completion only after removal, retry failures and show unresolved cleanup to admins. Startup catches up after downtime. Use idempotent publication/deletion, missing-file handling, bounded work and file/DB compensation so failed uploads do not accumulate or publish broken cards.

Exclude temporary report/preview bytes from long-lived backup/release archives, just as private weekly photos are excluded. Minimal DB audit metadata can remain under the school's retention criteria. Restoring metadata never bypasses the original expiry or recreates missing files as available. If any short-lived document recovery copies are added later, they must expire with the original. Parent-saved copies and school originals are outside portal deletion and cannot be recalled. Update the versioned Privacy Notice/help to describe report delivery and retention, preserving all earlier accepted text/hashes/evidence rather than rewriting historical acceptance.

## Build, test and combined release order

1. Confirm the proposed workflow/defaults through user review; finalize narrow metadata/file-ledger migration and private-file/API contracts.
2. Build backend upload/validation/staging, preview/publication/access, replacement/withdrawal and cleanup; add focused boundary/concurrency/expiry tests with fictional PDFs and an injected clock.
3. Add admin Report cards and parent list/view/download/deadline plus dashboard shortcut in the current Angular 22 frontend, preserving the rest of the portal.
4. Test malformed/oversized/hostile PDF cases, wrong role/family/child, departed child/deactivated account, before/at/after expiry, month/year boundaries, interrupted upload/download, replacement races, cleanup failure/retry/restart, missing files and backup/restore exclusions. Check actual file removal and reclaimed storage, not only hidden cards.
5. Run existing backend/frontend/PWA regressions and the **combined** build on the VM with disposable isolated records. Check PDF viewing/download in desktop and real iPhone/Android where available; report any device tests still pending. Preserve all original VM accounts/passwords/data/settings/keys.
6. Freeze a **new combined candidate** containing Angular 22, report feature API/frontend, reviewed additive migration and file-storage configuration. The already-frozen Angular-only candidate must not be treated as the finished feature package. Recheck worker upgrade/rollback against the actual live Angular 20 baseline and API compatibility.
7. After separate production authorization, inspect Erebor afresh, retain scoped recovery and apply only the reviewed school migration/configuration/API/web cutover. Preserve current accounts/data/media/keys/settings, real-alert Preview settings and old hashed assets. Do not touch GOTR, host packages, SSH or shared services. Any new PDF-processing runtime must be tested/staged without losing the current patched .NET/native-photo runtime. Do not restore an old database over later activity or reverse additive migrations to roll back a UI issue.

Steps 1–6 are complete; step 7 awaits separate production authorization. The user's goal is one reviewed combined production release, not an Angular-only production deployment in the meantime. Nothing is scheduled by this document.

# Production parent-to-teacher notes — 22 October 2026

Release **`20261022-201039`** is deployed and verified on Erebor. Final automated production verification completed at **22:16 SAST**. The user explicitly authorised production deployment after passing tests. This follows the [21 October security/privacy release](production-security-privacy-20261021.md).

## Behaviour now live

Parents can choose **Note to the teacher** for their selected enrolled child, send up to 500 characters, and see Scheduled, Awaiting review, Reviewed or Cancelled history. The displayed target is the **next weekday in Africa/Johannesburg**; Friday/weekend submissions are for Monday. Public/school holidays are not automatically excluded. This dashboard workflow sends no email, push or WhatsApp notification.

Assigned teachers see due/overdue notes above their student worklist. **Mark reviewed** records the first teacher and time, clears the shared outstanding item for every assigned teacher, and appears in the sending parent's portal after refresh/open or the visible-page status refresh. Reviewed acknowledges the message; it does not certify completion of a requested task. Unreviewed messages carry forward. Admin has a read-only **Parent notes** overview with status/history filters.

Parents see their own messages, including when another parent shares the same child. Access is rechecked against active accounts, current assignments and enrolment. Sent text and audit fields are immutable; a sender may cancel an unreviewed message with confirmation. Duplicate-safe retries and version/locking rules protect against repeat sends and conflicting decisions. See [implementation, security and testing](portal-parent-notes-testing.md).

The privacy notice is now immutable version **`privacy-2026-10-22-v1`**, describing parent-authored messages and acknowledgement metadata. The previous notice remains available and existing acceptance evidence is unchanged; no retrospective acceptance was fabricated. The teacher-report admin-review and 16:00 release rules are unchanged.

## Database and release preservation

Only migration **`20261022120856_ParentTeacherMessages`** was applied to the dedicated **`knowledgevine_live`** database through the school migration role, in one transaction. It adds `parent_notes`, indexes/constraints, two functions, a write-protection trigger and restricted runtime permissions. Runtime DELETE is forbidden. The database now has **nine migrations, 16 public tables, 22 functions and 11 triggers**. The new table was empty at cutover; no local/VM sample accounts, children or messages were copied.

All rows in the **14 preexisting application tables**, including account/password/security metadata, student/parent/teacher links, daily-care notes, review snapshots, reminders and agreement evidence, matched the quiet-window fingerprints after migration and before reopening. The final collected comparison after reopening also matched. Production had five accounts, two students and five daily reports; these existing records were preserved.

The exact newly published application assembly was exercised in a **read-only transaction** using the runtime database role: two active teachers' worklists, seven current/historical editors, the active parent's two children/four released notes, five admin report details, the weekly reminder, legal documents and ten parent-message views. No production record was submitted, reviewed, cancelled, approved or changed by that probe. No credentials were reset and no invitation/reset email was sent.

Only **`knowledge-api`** and **`knowledge-web`** were stopped/recreated. Their ports remain **127.0.0.1:8082/8083**. The dedicated PostgreSQL 18.6 container ID, volume and external school network are unchanged, and PostgreSQL has no published port. Production env/configuration, root `.env`, SMTP and authentication-key fingerprints match. API/web images/build paths and read-only web binds are pinned to this release. Existing **.NET 10.0.13** and **nginx 1.31.6** layers were inherited without pulling/upgrading host runtimes.

All **13 GOTR containers** in the fresh inventory, including active/fallback/rollback/stopped instances, retained their IDs, images, states, starts, restart counts, mounts, ports, networks and configuration hashes. Protected client/nginx/host PostgreSQL configuration hashes and all shared service identities match. No host PostgreSQL or GOTR database connection/query was made. GOTR HTTPS returned **200** before and after cutover.

**No host nginx file was edited or reloaded.** The school vhost continues to include the unchanged reviewed header file from `/root/KnowledgeVine/releases/20261021-173507/web/school-https-security-headers.conf`; retain that prior release. No Docker or host PostgreSQL restart occurred.

## Verification

- **201 backend tests**, **181 frontend tests**, five production-worker/privacy checks and the production builds passed before deployment. Local/VM real-browser desktop and 390px send/review/history/cancellation checks passed; guarded fictional fixtures were removed and original rows reverified afterwards.
- **Six previous-production-to-current PWA checks** passed, including actual worker upgrade and opening the current shell. VM app update retained the authenticated session. Actual iPhone/Android installation/standalone checks remain separate user device testing.
- All **79 browser files** match the tested build through loopback HTTP and public HTTPS; the API assembly matches the VM-tested artifact. The deployment verifier passed ten deep links per origin, private 401/no-store boundaries, Secure antiforgery cookies and worker/manifest scope/MIME/revalidation.
- The independent HTTPS security verifier passed **11 deep links, nine private 401 endpoints and 79 assets**, plus error/redirect/304 headers. Expected headers occur once; HSTS remains `max-age=300` on HTTPS only.
- Actual public browser: clean login rendered, the notice displayed version 22 October and parent-message handling, the new admin route redirected an anonymous visitor to login, and no browser console errors were recorded. No production sign-in, school-data write or fabricated legal acceptance was performed for the browser check.
- API/web are running with zero restarts. No temporary restore container or volume remains.

![Verified live sign-in page](portal-designs/parent-to-teacher-notes/production/live-login.png)

## Testing tomorrow

1. Sign in as admin and open **Parent notes**. The page is read-only; acknowledgement belongs to assigned teachers.
2. As a linked parent, send a short note and check the explicit delivery date and Scheduled status. A note sent Thursday 22 October is due Friday 23 October; one sent on Friday is due Monday 26 October.
3. On the target day, sign in as an assigned teacher, find the message above the student list, and choose **Mark reviewed**. Check the parent's Reviewed status and teacher/time after refresh. Check Reviewed history on the teacher dashboard.
4. Optionally send and cancel another unreviewed note with confirmation. Its retained cancellation appears in history.

Save unfinished work before accepting an installed app's **Update app** prompt or closing/reopening it. Do not backdate messages or alter the server clock for this test. Existing daily-report review/publication should continue normally.

## Recovery evidence

Fresh pre-migration backup: `/root/KnowledgeVine/.local/production/backups/20261022-201513/`. Its dump and recoverable key/config archive passed hash verification and isolated PostgreSQL restore with **no network or published port**, matching all 14 preexisting application tables. The helper now discovers every application table in the dedicated school database so later restore checks include `parent_notes` too. The temporary verification container/anonymous volume were removed.

Authenticated encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261022-201039.enc`. Archive checksums and encryption/decryption round-trip passed using the existing separately kept private recovery key. Backup scheduling/retention remain manual.

Private baseline/row, backup/restore, migration/read-only probe, Compose and final preservation evidence is retained under `/root/KnowledgeVine/.local/production/releases/20261022-201039/`, with ignored local copies. Current immutable app/schema/operations files are under `/root/KnowledgeVine/releases/20261022-201039/`. Do not replay this completed, baseline-specific deployment helper. Prior `20261021-173507` images/assets and saved Compose remain available.

Prefer a reviewed fix forward after school activity resumes. A scoped application rollback can restore only the saved API/web Compose/images while retaining the additive table and all current rows/keys; it needs review of any new messages and notice/acceptance versions first. **Do not restore the pre-upgrade dump over subsequent school activity**, remove the database volume, reverse the migration once message history exists, or alter shared/client services. The reverse migration explicitly refuses to discard parent-message history. Host nginx must retain the unchanged prior security include.

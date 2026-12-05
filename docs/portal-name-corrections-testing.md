# Parent and student name corrections — 1 November 2026

Implemented and verified locally, then deployed to Erebor on 1 November 2026 following explicit user approval. See [the production deployment/recovery record](production-name-corrections-20261101.md). No VM deployment was performed for this feature. Email changes remain outside this first version.

## Admin workflow

- Accounts → **Manage parent** → **Edit details**. Correct the first name/surname and select **Save changes**, or **Cancel** to discard the draft. The login email is displayed without an editing control. Parent names can also be corrected while setup is pending or an account is inactive.
- Students → **Edit student** → **Edit details**. The name editor is separate from **Access and enrolment**. Saving names keeps parent links, teacher assignments and enrolment unchanged. **Save access and enrolment** handles those separate controls. New-student creation retains its existing name fields.
- While editing names, other mutation controls are disabled. Unsaved selections made before opening the editor are preserved when the name is saved. Blank/overlong names are rejected. Errors retain the correction so it can be reviewed; a stale record requires refreshing before another save.
- Success updates the displayed name and concurrency version immediately. Existing passwords, security stamps, account readiness, roles, login emails and setup links are retained. No invitation/reset email is sent for a correction. Teacher-only and administrator accounts are outside the parent-name editor.

## API and database

Two administrator-only, antiforgery-protected, no-store endpoints accept names and an existing-record concurrency token only:

| Endpoint | Concurrency token |
| --- | --- |
| `PUT /api/portal/admin/accounts/{id}/details` | Existing account `version` |
| `PUT /api/portal/admin/students/{id}/details` | Existing `expectedUpdatedAt` |

The API derives the actor ID from the authenticated session. Extra role/access/email fields cannot change those properties. Row locks and expected versions reject stale saves with HTTP 409. Account updates retain Identity's security stamp, so name corrections do not invalidate passwords or setup links. Name corrections and their history commit atomically; an audit failure rolls back the correction.

Migration `20261101075038_AdminNameCorrections` adds **profile_changes**, with a UUID, actor ID, exactly one parent-account/student target, previous and new first/surname fields and database-generated change time. It creates an append-only validation trigger/function and restrictive foreign keys. The runtime has SELECT/INSERT permission, with UPDATE/DELETE revoked. Existing student saves also record real name changes for compatibility with older browser bundles. Unchanged trimmed names create no history entry. Existing notes, reviews, consent evidence and other records are not rewritten.

During initial local verification, only `knowledgevine_local` on `127.0.0.1:5432` was migrated. The separately authorised production deployment subsequently applied the narrow migration to `knowledgevine_live`, after a fresh backup/isolated restore rehearsal. The local schema now has **11 migrations, 21 public tables including EF history, 28 functions and 16 triggers**. Runtime grants and the guarded exported schema SQL were updated. The VM has not been updated for this feature. Production backup, migration and preservation evidence are recorded in the linked deployment record; future deployments still require their own authorisation and checks. Never copy local preview fixtures or credentials into either environment.

## Verification

- Full PostgreSQL-backed backend suite: **227 passed**, zero skipped. HTTP fixtures use session-local temporary tables; direct runtime-role fixtures roll back their transactions.
- Full frontend suite: **204 passed**. After the final copy/label refinements, the **27 admin workspace tests** were rerun successfully and the production frontend build passed.
- Model/migration consistency check: no pending model changes. Updated API compilation and guarded SQL export pass.
- Coverage includes unauthenticated/parent/teacher denials, antiforgery enforcement, invalid/missing input, stale versions, forged extra properties, retained inactive accounts/students, no-op saves, atomic audit failure, append-only privileges, unchanged passwords/security stamps/emails/roles/links, still-valid setup invitations, and preservation of submitted notes/revisions.
- Actual local-browser checks passed for parent edit/validation/save feedback and student edit/cancel. Names/links on the existing fictional Jamie/Avery preview records remain unchanged; the browser save used the original parent name. Field focus, disabled access controls and the narrow layout were checked. The browser's default approximately 502px viewport had no horizontal overflow. No console warnings/errors were observed. This is not an actual iPhone/Android device test.
- Local preview runs on `http://localhost:4200/portal/login` with API `127.0.0.1:5222`. Preview invitation mode is enabled and contact email disabled for this run.

![Parent name editor](portal-designs/name-corrections/local/parent-name-editor.jpg)

![Student name editor](portal-designs/name-corrections/local/student-name-editor.jpg)

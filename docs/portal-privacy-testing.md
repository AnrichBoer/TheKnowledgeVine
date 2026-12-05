# Parent setup, terms and privacy notice

21 October 2026. Implemented locally and deployed to the testing VM as release `parent-privacy-20261021-162807`. The user subsequently authorised production deployment; the same application is now live as Erebor release `20261021-173507`. See [the production record](production-security-privacy-20261021.md).

## School-confirmed details

- Operator and Information Officer: **Anrich Boer**.
- Information Officer contact: **anrich@knowledgevinemontessori.co.za**; school telephone **061 304 1993**.
- School address: **2 Geelvink Street, Atlasville, Boksburg, Gauteng, South Africa**.
- Effective date and last updated: **21 October 2026**.
- Production hosting: **Afrihost, South Africa**. Backups on the production server and encrypted copies on a school-controlled computer in South Africa; no separate cloud backup/support provider was identified by the user.
- Retention uses the user's approved purpose-based criteria rather than invented fixed periods. Current-year parent visibility and immediate withdrawal of access to a departed child's notes remain unchanged. No scheduled record/account/log deletion was introduced.

The supplied notice is retained substantially as written, with every bracket completed. Two factual clarifications were added: the current portal has no photograph/video uploads or dedicated medical-record fields, and the public/portal application loads display fonts from Google Fonts, which receives browser connection information. Existing school account emails are identified separately from hosting/backups; recipient email providers may handle messages outside South Africa.

## Documents and versions

- `KnowledgeVineAPI/KnowledgeVineAPI/Legal/privacy-2026-10-21-v1.md` contains the completed notice.
- `KnowledgeVineAPI/KnowledgeVineAPI/Legal/parent-terms-2026-10-21-v1.md` contains the proposed terms now included in the authorised VM implementation.
- Anonymous public document endpoints serve the exact versioned Markdown and SHA-256 from embedded resources. These responses remain `no-store`. No child/account information is exposed by the document endpoints.
- `/portal/privacy` and `/portal/terms` provide full readable pages. Persistent legal links throughout the portal open accessible dialogs without navigating away from unsaved work.
- Initial parent setup opens the exact document IDs returned by the validated invitation context. Both document views preserve password fields, the acceptance state and the setup token in the current component's memory. No password/token is placed in document links, history, logs or persistent browser storage.

## Acceptance behaviour

The checkbox appears only on initial setup for an account with a Parent role, including an account with additional roles. It starts unticked. Teacher-only/admin setup is not made to accept parent terms. Invalid or unavailable invitation context cannot enable setup.

The checkbox states: **I agree to the Parent Portal Terms of Use and acknowledge that I have read the Privacy Notice.** Reading a document does not tick it. The API independently requires an explicit checked value and both current document IDs; missing/unchecked/outdated values are rejected without consuming the invitation. A version conflict reloads the context and clears acceptance while retaining the typed passwords.

Password activation, email confirmation and acceptance evidence commit in the same transaction. Failure to save evidence rolls back activation. A successful setup still redirects to sign-in, without automatically logging in. Routine resets and existing ready accounts do not require a fabricated or repeated acceptance. A separate existing-account acknowledgement rollout is not part of this change.

New PostgreSQL table `portal_agreements` stores the user ID, exact terms/privacy text, their immutable IDs and SHA-256 values, and a database-recorded UTC acceptance time. The same entry evidences terms agreement and notice acknowledgement; it is **not** labelled parental processing consent. There is no raw-IP collection for acceptance. Runtime permissions and a trigger block ordinary updates/deletes. A migration rollback refuses to discard existing evidence; authorised retention would need a separately reviewed owner-level process.

This feature does not retrospectively authorise earlier processing, establish legal guardianship, replace school identity/authority checks or provide public-photo/marketing permission. The school still needs an appropriate lawful basis and notice at the relevant time in its enrolment/onboarding process.

## How to review on the VM

1. Read the completed notice at **http://127.0.0.1:8803/portal/privacy** and the terms at **http://127.0.0.1:8803/portal/terms**. Both also appear in the footer on the sign-in page and inside the portal.
2. To test initial setup, sign into the VM as admin, add a fictional parent account and use its development invitation preview. Do not use a password-reset link for an already active parent to test this checkbox; resets intentionally keep their existing behaviour.
3. Confirm the new parent's setup page starts unticked and cannot submit yet. Open each document, close it with the button or Escape and verify typed passwords remain. On a phone-width screen, the notice should scroll inside the dialog with a visible Close button.
4. Tick the box and set a valid password. Sign in with the fictional parent to verify normal access. Deactivate the test parent when finished; its acceptance evidence should remain as history.
5. Confirm a teacher-only initial invitation and a normal password reset do not display parent-only agreement. Existing accounts should still sign in with their current passwords.

No real invitation, reset or test email is needed for this review; the VM's existing development invitation-preview and SMTP recipient restrictions remain in force.

## Verification

- 185 backend tests passed, including direct API bypass, document versions, weak passwords, replay, exact text/hash/time, ordinary write protection and failure-induced transaction rollback.
- 162 frontend tests passed. After the final document-reader heading adjustment, all 8 focused password/legal tests passed again.
- Six production-worker checks pass against the previous VM browser build, including a deployment with an unchanged worker binary and a changed application manifest. The existing upgrade test was corrected to distinguish these from actual worker-binary replacements.
- Local production-build browser checks pass at desktop, 390px and 320px: initially unchecked/disabled, exact readable documents, keyboard closing, preserved passwords, no automatic acceptance, API enforcement, public notice, reset behaviour and zero JavaScript errors. The production build passes without budget warnings.
- Fictional HTTP/database test accounts use temporary PostgreSQL tables. The browser-only fixture remains pending and is removed after verification; no real email is sent.

## Review sources

- [POPIA](https://www.justice.gov.za/legislation/acts/2013-004.pdf), especially sections 14, 18, 26–35 and 72.
- [Information Regulator complaint information](https://inforegulator.org.za/complaints/), checked 21 October 2026.

## VM deployment

Release **`parent-privacy-20261021-162807`** is deployed and verified. The VM now has migration `20261021161606_ParentPortalAgreement` (eight migrations total). Only KnowledgeVine API/web were stopped/recreated; the database container/volume, environment, settings, authentication keys, nginx/Compose configuration and host services were preserved. Runtime layers were inherited from the current images, with no OS/.NET/nginx upgrade.

A quiet KnowledgeVine backup passed an isolated PostgreSQL restore check against all **13 preexisting application tables**. After migration, browser checks and deletion of the unused pending preview account, every original row fingerprint matches the baseline. The acceptance table is empty until an actual parent completes the new setup. No existing parent has fabricated acceptance history.

All **77 browser assets**, the API binary and document SHA-256 values match the release. The deployed desktop/390px/320px browser checks pass all 17 assertions with zero JavaScript errors. The current security verifier passes ten deep links, six private 401/no-store checks and the existing error/redirect/304 policies; HSTS is correctly absent on the VM's HTTP preview. The temporary local and VM pending accounts were removed without activation or email, and original fingerprints were checked again.

Private recovery/evidence is under `/home/anrich/KnowledgeVine/.local/vm/deployments/parent-privacy-20261021-162807/` on the VM, with the matching ignored local release directory. Existing rollback images are tagged `knowledgevine-api:vm-before-parent-privacy-20261021-162807` and `knowledgevine-web:vm-before-parent-privacy-20261021-162807`. Do not replay the completed one-time deployment/preview scripts or restore an old dump over later school activity. Once acceptances exist, migration reversal deliberately refuses to erase them; prefer a reviewed fix forward.

No production/Erebor connection, GOTR operation, bootstrap, existing password change, system-service restart or real email occurred. This statement describes the VM deployment. The separately authorised production rollout is recorded in the production record above; future deployments still require their own authorisation.

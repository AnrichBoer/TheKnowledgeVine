# Production security, terms and privacy update — 21 October 2026

Release **`20261021-173507`** is deployed to Erebor. Cutover, migration, HTTPS/header and preservation checks completed at **19:42 SAST**; real-browser and installed-app upgrade checks followed. The user explicitly authorised production deployment of the VM-tested security and parent terms/privacy work. This release did not access or deploy to the testing VM.

Review the live [Privacy Notice](https://www.knowledgevinemontessori.co.za/portal/privacy), [Parent Portal Terms](https://www.knowledgevinemontessori.co.za/portal/terms) and [sign-in page](https://www.knowledgevinemontessori.co.za/portal/login).

## Now live

- Angular **20.3.34** and the completed browser-security update. The production dependency audit was refreshed before cutover and reported zero vulnerabilities; the previously documented development-only tooling advisory is not part of the deployed runtime.
- Enforced CSP, anti-framing, nosniff, no-referrer, restricted browser permissions and HTTPS-only **five-minute HSTS**, without subdomains/preload. Inline CSS remains the deliberate Angular styling exception; inline JavaScript, HTML event-handler attributes, eval and foreign script/API origins are not allowed.
- Completed school privacy notice with the user's confirmed operator/Information Officer, contact, hosting/backups and purpose-based retention criteria; parent portal terms and persistent legal-document links. No automatic account/record/log deletion process was introduced.
- Unticked agreement on **initial Parent account setup**, enforced independently by the API. The server records the exact document text, IDs, hashes and UTC time atomically with activation. This is terms acceptance and notice acknowledgement, not blanket child-data consent or photo/marketing permission.
- Existing accounts, current passwords and routine resets retain their behaviour. Teacher-only setup is not made to accept parent terms. An existing-parent acknowledgement rollout was not introduced.

The build is the exact application artifact verified on the VM; production configuration was separately sanitised and the live SMTP/database/key settings were preserved. No local/VM school rows, test account, bootstrap or invitation/reset email was copied or executed in production.

## Database and preservation

Only migration **`20261021161606_ParentPortalAgreement`** was applied, in one transaction through the dedicated KnowledgeVine migration role. It adds `portal_agreements`, an append-only protection function/trigger and restricted runtime grants. It does not alter preexisting school tables. The database now has **eight migrations, 15 public tables, 20 functions and 10 triggers**. No acceptance history was fabricated.

All original rows in **13 application tables**, including users/passwords/security stamps, student and teacher/parent links, daily care fields, notes, exact-version reviews and the weekly reminder, matched the quiet-window fingerprints immediately after migration and before reopening. The final collected live-activity comparison also matched exactly across all 13 tables. A read-only transaction using the newly published production assembly checked two active teachers' worklists/editors, the active parent's two linked children and three released entries, four admin note reports and the current reminder. No school record was submitted, approved, corrected or otherwise changed by the probe.

Only **knowledge-api** and **knowledge-web** were stopped/recreated. The dedicated PostgreSQL **18.6** container ID, volume and external KnowledgeVine network remain unchanged; its port remains unpublished. API/web ports remain **127.0.0.1:8082/8083**. Images/build paths and read-only browser/config mounts are pinned to this immutable release; the existing root `.env` is unchanged. Existing **.NET 10.0.13** and **nginx 1.31.6** runtime layers were inherited, with no host package/runtime upgrade. Raw SMTP environment, production origin, private credentials and persistent authentication keys retained their fingerprints.

All **seven GOTR containers** (active, fallback and stopped), their IDs/images/states/start/restart metadata, ports, networks, mounts and configuration hashes match the fresh predeployment baseline. Protected GOTR/shared nginx and host PostgreSQL files match. Docker, host PostgreSQL and nginx service master identities remained unchanged. No host PostgreSQL or GOTR database was connected to or queried. GOTR HTTPS returned **200** before and after deployment.

## School nginx change

The only outside-project write is the existing school TLS vhost at `/etc/nginx/sites-available/knowledgevinemontessori.co.za`. Its sole content change is an include of this release's `web/school-https-security-headers.conf`; existing domain routes, certificate paths and proxy ports are unchanged.

This include covers both `/` and the host's direct `/api/` proxy, suppressing upstream duplicate security headers before adding the reviewed values. The actual vhost has no child `add_header` directives that would defeat inheritance. The complete candidate host configuration passed an isolated syntax test before installation. The installed configuration passed `nginx -t`, then a **graceful reload** preserved the nginx master/service identity. No Docker, host PostgreSQL or shared nginx restart occurred; GOTR configuration was not edited.

## Verification

- VM/local checks already passed: 185 backend tests, 162 frontend tests, final focused legal/password tests, responsive setup checks, API rejection of missing/unchecked/outdated agreement and atomic rollback on evidence failure. Production uses their exact application binary/assets.
- All **77 browser files** match through both loopback HTTP and public HTTPS. API and probe assembly hashes match the release and the running API.
- Public HTTPS security checks passed ten deep links, six private 401/no-store endpoints, CSRF, manifest/worker scope/MIME/revalidation, error and redirect responses and 304 headers. The existing separate deployment verifier checked nine deep links and seven private endpoints per origin. All expected security headers appear once and HSTS is `max-age=300` on HTTPS only.
- The real public browser passed **15 assertions**: completed notice, secure HTTPS, readable 390px dialog, keyboard closing, sign-in and terms, Home/About/Contact, no unexpected CSP/JavaScript errors, plus deliberate in-memory probes proving that inline scripts, HTML event handlers and a disallowed data connection are blocked and reported. These probes did not write server files, change school data or contact an external destination.
- Six production-worker tests passed against the **previous production build**, including real old-to-new Angular worker replacement and opening the current application shell. Actual iPhone/Android installation/standalone testing remains the user's separate device check.
- API/web are running with zero restarts. No production test accounts, real emails, password changes, retrospective acceptances or temporary restore containers/volumes remain from this work.

![Verified live privacy notice on a phone-width screen](portal-designs/production-security-privacy-20261021/live-mobile-privacy.png)

## Review and recovery

For the checkbox, use a **fresh parent invitation**. An existing parent's normal reset link intentionally does not show it. Open the documents, return to the password fields, tick the box and complete setup. Existing installed apps may need **Update app** or a safe close/reopen; save unfinished work before accepting an update.

Fresh pre-upgrade backup: `/root/KnowledgeVine/.local/production/backups/20261021-174145/`. It was restored in a separate PostgreSQL container with no network or published port, with full-row matches across all 13 preexisting application tables and recoverable key/configuration hashes. Its temporary container and anonymous volume were removed.

Authenticated encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261021-173507.enc`; archive hashes and encryption/decryption round-trip passed with the existing separate private recovery key. Keep that key safe. Backup scheduling and cleanup remain manual.

The previous release **`20261020-113815`** and its images/assets are preserved. Saved Compose/environment/school-vhost files and private before/after, restore, migration, read-only probe, header/browser and off-server-backup evidence are in `/root/KnowledgeVine/.local/production/releases/20261021-173507/`, with matching ignored local evidence. Current immutable code/assets/configuration are in `/root/KnowledgeVine/releases/20261021-173507/`. Do not replay the completed baseline-specific deployment helper.

Prefer a reviewed fix forward after staff/parents resume. The reverse migration refuses to discard acceptance evidence once any exists. Do not restore this pre-upgrade dump over later activity or remove the database volume. Any application/proxy rollback must account for the accepted-document history and should use the saved scoped files/images, followed by both school and GOTR checks; do not use global cleanup or service restarts.

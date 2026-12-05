# Browser security update — 21 October 2026

**Implemented locally and deployed to the testing VM** as `security-20261021-152311`, under the user's explicit authorization. Review at <http://127.0.0.1:8803/portal/login> using the current VM admin credentials. **Production update:** The user subsequently authorised deployment and this security work is now live on Erebor in release `20261021-173507`, together with parent terms/privacy. See [the production verification/recovery record](production-security-privacy-20261021.md). The remaining VM deployment paragraphs describe their original point in time. Admin two-factor authentication is outside this work.

## Dependency changes

Updated Angular's application/compiler/router/forms/service-worker packages together from **20.3.17 to 20.3.34**, with CLI/build **20.3.40** and compatible compiler-cli **20.3.34**. Material/CDK remain **20.2.14**. Versions are pinned and the lockfile is regenerated; a clean `npm ci` succeeds without forcing or ignoring peer dependencies.

Reviewed same-major tooling overrides select **Vite 7.3.7** and **MCP SDK 1.32.1**, resolving their transitive advisories without an Angular major-version upgrade. These are development tools, not server services. No Node, .NET, Docker, nginx or host package/runtime upgrade was installed on the VM.

`npm audit --omit=dev` reports **zero vulnerabilities**. The full audit retains **six affected development-only packages**, all from the unpatched **braces 3.0.3** stack-exhaustion advisory, GHSA-vfj7-8cjw-p6xm, through Karma/chokidar and dependent test/build packages. The registry's latest braces release is still 3.0.3 at this review. No portal request/input reaches those test-runner glob-pattern inputs; the tools are not deployed, and verification runs without watch mode. This is a retained development-tool risk, not a clean full-audit claim. A maintained fix or replacement test-runner migration remains future work; blindly downgrading Karma as the audit suggests is not an appropriate production fix.

## Browser protections

The canonical policy is [security-policy.json](../deploy/web/security-policy.json). [The generator](../scripts/build_web_security_config.py) produces standalone VM/production web nginx configurations and a **prepared, not installed**, school HTTPS-vhost include. `--check` detects configuration drift.

- CSP allows scripts, API connections, workers, manifests, images and base/form URLs from the site's own origin; data images are allowed. Scripts do not allow inline code, event-handler attributes, eval or external origins.
- `object-src`, `frame-src` and `frame-ancestors` are `none`. `X-Frame-Options: DENY` covers older framing protection.
- External styling is limited to the existing Google Fonts CSS origin, with font files from `fonts.gstatic.com`. There is no embedded map/third-party JavaScript to authorize; existing outbound directions/contact links continue working.
- **Inline CSS remains an explicit exception** for Angular component/Material runtime styling. It does not permit inline JavaScript. Per-request nonces were avoided because the installed PWA caches a static index document. Critical-CSS inlining is disabled so the generated index uses a normal stylesheet link without an inline `onload` handler. The build contains no inline scripts or event handlers.
- `nosniff`, `no-referrer`, and a Permissions Policy disabling unused camera/microphone/geolocation permissions are included. nginx version disclosure is suppressed.
- HTTPS starts with **`Strict-Transport-Security: max-age=300`**, without subdomains or preload. HTTP deliberately sends no HSTS. The current VM is an HTTP development preview; no HTTPS/domain/certificate setup was added there.
- Security headers use `always` and are repeated in locations that set cache headers, avoiding nginx's header-inheritance trap. API upstream framing/referrer headers are normalized so login-token responses do not produce conflicting duplicates. Private no-store, worker revalidation/scope and manifest MIME behaviour are preserved.

Angular's [security guidance](https://angular.dev/best-practices/security) and nginx's [header inheritance documentation](https://nginx.org/en/docs/http/ngx_http_headers_module.html) informed the implementation.

## Verification

- **177 backend tests, 156 frontend tests and five production-worker checks passed.** A separate **six-check upgrade run** also passed against the saved previous browser build, replacing the Angular 20.3.17 worker, announcing the new app version without forced navigation, activating the patched worker and opening the new application shell. Private responses remain outside its caches; failed writes are not queued or replayed.
- In real-browser fixtures, report-only and enforced policies each passed **eight checks** covering inline scripts, event handlers, eval, foreign script/connection attempts, necessary styling, anti-framing and violation reporting. Synthetic probes contain no school data and were not included in the deployment.
- Real local teacher sign-in, the complete daily-care editor, parent reminder/released-note rendering and logout passed under the enforced policy, without edits/submissions/emails. Application console errors/warnings were empty.
- [The HTTP checker](../scripts/check_web_security.py) verifies all **75 build files**, ten deep links, six unauthorized private endpoints, the CSRF endpoint, errors, redirects and conditional 304 responses. These passed for report-only HTTP, enforced HTTP and an isolated HTTPS fixture using an explicitly trusted test certificate. HSTS was present only on HTTPS. No browser certificate warning was bypassed.
- The same checks passed through the laptop's forwarded VM address. nginx syntax passed before cutover. The original browser tab advertised an update and then protected filled login fields from reload; that form was preserved. A fresh VM tab loaded **main-NFJTVGW2.js**, matching the new build, with no console warnings/errors. Admin sign-in then succeeded with the browser’s existing VM credentials, and the authenticated Daily notes/reminder overview rendered without console warnings/errors. No school content was edited. That signed-in review tab remains open.

![Verified VM admin dashboard](portal-designs/security-hardening-20261021/vm-admin.png)

![Enforced policy verification](portal-designs/security-hardening-20261021/csp-enforced.png)

## VM alignment and data preservation

Inspection found the VM still on migration 4, behind the current application. To avoid deploying a new frontend against incompatible endpoints, its API and schema were aligned with the already released daily-care, weekly-reminder and admin-approval features. This VM-only prerequisite was explained before cutover.

Only the VM's **knowledge-api** and **knowledge-web** containers were stopped/recreated. The dedicated PostgreSQL container, volume, ports, network and host services were preserved. Existing .NET **10.0.13** and nginx **1.31.7** runtime layers were reused; no host service restart or host nginx/PostgreSQL change occurred.

All original values in **11 application tables** matched quiet-window fingerprints, including the **one existing account and one existing student**, passwords/security stamps, enrollment state, links and note/audit fields. Added care/publication columns were excluded from the original-column projection; no existing field was omitted. The schema now has **7 migrations, 14 public tables, 19 functions and 9 triggers**. There were no existing notes to snapshot and no school fixtures were added. A read-only service probe verified the new schema and the existing empty overview/teacher/parent/reminder state.

The first cutover stopped safely at backup creation because the VM key directory is owned by the API user and not readable by the SSH user. No migration ran; the previous services and unchanged rows/schema were verified and restored. The corrected reader uses an isolated, read-only, network-disabled container to back up keys and compares recovered hashes, without loosening permissions. The successful quiet-window database dump was restored in a separate PostgreSQL container with no network/published port; every original application table matched. All temporary restore containers/anonymous volumes were removed.

Private settings, SMTP restrictions/previews, persisted keys, current passwords and original data are preserved. No bootstrap, invitation, password reset, test email, real family data copy, production connection or GOTR operation occurred. Post-browser verification confirmed the preserved data/configuration/keys/database/service identities, three running VM containers and zero restarts.

Recovery images, previous API/frontend/configuration, guarded forward/reverse scripts and verified backup/evidence are retained in `/home/anrich/KnowledgeVine/.local/vm/deployments/security-20261021-152311/`, with private local evidence in the matching ignored `.local/vm/deployments/` directory. Do not restore an older dump over subsequent work or remove the database volume. The reverse approval migration refuses to discard new submissions/reviews; prefer fixing forward after testing resumes.

## VM review and historical production plan

Sign in on the VM, check the admin pages and normal portal workflow, and use a fresh launch or **Update app** when safe. Existing teacher/parent creation still uses private VM invitation previews; admin reset mail retains its earlier recipient restriction. No password reset is needed to test this release.

The following was the production plan before the later authorisation and completed `20261021-173507` rollout; see the production record for the actual result. At that point Erebor already had schema 7 and the current API, so its security rollout is expected to require the new frontend plus the narrowly scoped school HTTPS-vhost headers, with no migration or API restart. Its `/api/` route bypasses the web container: the prepared TLS include must cover both upstream paths and be repeated where nginx inheritance requires it. Inspect the current vhost, back up, validate nginx, check both domains/ports and GOTR preservation, then perform a graceful reload and verify real HTTPS responses. Start HSTS short and increase only after successful HTTPS/device verification. Actual iPhone/Android installation checks and the final parent installation guide remain separate.

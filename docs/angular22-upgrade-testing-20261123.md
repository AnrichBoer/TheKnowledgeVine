# Angular 22 upgrade — implementation and VM verification

**Subsequent production release:** the user separately approved Erebor deployment, completed on 23 November 2026 as `20261123-145322`. See [production verification and recovery](production-report-cards-angular22-20261123.md). The local/VM status and pending-approval references below describe the earlier preparation stage.


Completed **23 November 2026**. [VM portal login](http://127.0.0.1:8803/portal/login). **Erebor was not accessed or changed.** The user authorized local implementation and VM testing following the [upgrade plan](angular-upgrade-plan-20261122.md), then explicitly approved aligning the older VM API with the already-live 6 November assembly/PDB. Production deployment requires separate authorization.

**Later that day:** the [report-card release](portal-report-cards-testing-20261123.md) superseded this Angular-only VM release/candidate. It retains Angular 22.3.0 and the patched runtimes, adds the report API/storage and one reviewed migration, and has its own expanded regression/VM/recovery evidence. Use its combined candidate for a later authorized production release; the baseline/results below describe the earlier upgrade stage.

## Implementation and automated checks

The complete dirty frontend was copied into a private isolated workspace before official **20 → 21 → 22** migrations. Original source hashes protected unrelated work. Only the 45 reviewed upgrade files were copied back; no reset, commit or push was performed in the normal repository.

| Component | Final result |
| --- | --- |
| Angular framework/compiler/router/forms/service worker | 22.3.0 |
| Angular CLI/build/Material/CDK | 22.3.0 |
| TypeScript | ~6.0.3 |
| Node used | 24.21.0; frontend `.nvmrc` added |
| Supported Node engines | ^22.22.3 or ^24.15.0 or ^26.0.0 |
| RxJS / tests | Existing ~7.8.0 and Karma/Jasmine retained |
| Deployment | Static nginx files; no server Node installation |

Official migrations explicitly select `ChangeDetectionStrategy.Eager` to preserve the previous default, add `withXhr()` to preserve HTTP transport, and wrap three optional-navigation template expressions with the generated compatibility helper. Strict template checking remains enabled: temporary schematic suppressions of optional/nullish diagnostics were removed, and the strict build passes without them. Existing design, consent text/hashes, API contracts, sessions and notification Preview behavior were preserved.

The old Vite override was replaced by the builder's compatible Vite 8.3.8. Angular 22 no longer requires the previously overridden MCP SDK. Normal compatible `npm audit fix` resolved remaining transitive development/test advisories, without forced major fixes. A clean lockfile install also succeeded in the main frontend directory. Original backend/deployment source hashes match the pre-upgrade snapshot.

| Checkpoint | Frontend tests | Production build | Real-worker PWA checks |
| --- | --- | --- | --- |
| Fresh Angular 20 baseline | 220 passed | Passed | 6 passed |
| Angular 21 checkpoint | 220 passed | Passed | 6 passed |
| Final Angular 22 clean install | 220 passed | Passed, no warnings | 7 passed |

Final initial bundle: **471.03 kB**, within the existing 500 kB warning budget. Final `npm audit`: **zero reported vulnerabilities**, including development dependencies, at the time checked. This is an advisory result, not a guarantee of no security defects.

The seven PWA checks use emitted production workers and the exact frozen 21 November production Contact build. They cover portal scope/public-shell caching, private API bypass, offline behavior without private reads/queued writes, offline portal deep links, version-ready notification without navigating an active client, **Angular 20 → 22** worker/application replacement and **22 → 20 rollback** with private responses still uncached. The rollback regression and bidirectional harness support were added for this major-worker change.

## Isolated VM application testing

Staged images were tested first on a temporary **internal Docker network** with no outbound access, an empty schema-only QA database, separate credentials/keys and fictional users/students/photos. No original school rows were copied. Mail was Preview, contact delivery off, and notification sending/generation/worker disabled.

**35 API workflow assertions passed**: role/family denial, CSRF, working-copy reload/stale-write protection, student creation photo permissions, exact-version approval, submission-day 16:00 withholding including backdated notes, correction/history/previous-parent-snapshot protection, reminders, next-school-day messages/acknowledgement, private JPEG processing/download/expiry and permission revocation/restoration. Released historical examples were seeded only in that disposable database for parent viewing before 16:00; the VM clock and original school records were unchanged.

Actual staged browser checks covered:

- Home, About/diploma dialog, Contact layout/empty validation and mobile menu.
- Admin Today/attention drill-down, student photo evidence controls, accounts/editable-name fields and exact submitted care/note review. Approval remained **Approved · awaiting 16:00**.
- Teacher care selections/note autosave, reload persistence and submission.
- Parent report/care, reminder/posting time, reviewed message and composition dialog, child selection, private photo viewer and an actual JPEG download.
- Alert preference persistence in Preview, privacy dialog, incomplete password-link handling, and session continuity through a QA-only API restart.
- Layouts at 390, 768 and 1280 px; no measured phone/tablet horizontal overflow or failed checked images. No captured console warnings/errors in checked flows.

The nginx security verifier passed **14 deep links, 13 private anonymous 401/no-store boundaries, all 72 asset hashes, worker/manifest MIME/cache/scope, and error/redirect/304 headers** on both the isolated stack and final normal preview. HSTS is correctly absent on the HTTP VM. Production HTTPS was not changed or probed on Erebor.

All three labelled QA containers, isolated volume/network, synthetic private files/keys and fixture credentials were removed. The SSH tunnel and disposable laptop cookies were removed. No real email/push was sent. Physical iPhone/Android installation, camera/HEIC capture and device save/share remain **manual device checks**. No end-to-end new password entry or actual SMTP delivery was attempted; existing form/auth regression tests passed.

Screenshots use fictional isolated records: [parent desktop](portal-designs/angular22/parent-desktop.jpg), [parent phone](portal-designs/angular22/parent-phone.jpg), [admin Today](portal-designs/angular22/admin-today-desktop.jpg), [admin review](portal-designs/angular22/admin-review-desktop.jpg), [Contact tablet](portal-designs/angular22/contact-tablet.jpg). [Final normal VM sign-in](portal-designs/angular22/vm-login.jpg).

## Main VM deployment and preservation

Release **`angular22-20261123`**. The VM API lacked the already-live student-creation photo contract. The approved alignment changed only `KnowledgeVineAPI.dll` and `.pdb`; dependencies/native-photo files and VM appsettings were retained. No database migration was needed.

| Item | Result |
| --- | --- |
| Successful cutover/verification | **23 Nov 10:18:27–10:18:35 SAST**, 7.76 s command elapsed; not a separately measured outage |
| API DLL SHA-256 | `a3d8dce0caff2689e471f7f3868687390244c7d6ccc7771c7ef61edaaee12568` |
| .NET / ASP.NET Core | Both 10.0.14, unchanged |
| nginx | 1.31.7, original binary preserved |
| Schema | 13 migrations / 26 tables / 30 functions / 18 triggers; unchanged |
| Existing data | Complete fingerprints of all 26 original tables unchanged |
| Passwords/links/drafts/reviews/consent/permissions/history | Preserved by complete table comparisons |
| Settings/Compose/Dockerfiles/proxy/keys | Original protected hashes preserved |
| DB, six other rehearsal containers, host services | Original identities/state/config preserved |
| Public files | 72 current files plus 37 prior hashed JS/CSS assets verified through nginx |

The first attempt, **10:16:12–10:16:22 SAST**, rolled back automatically on a strict HostConfig hash mismatch. Docker/Compose represented empty `Dns`, `DnsOptions`, `DnsSearch` defaults as `null` rather than `[]`. Substituting just those empty values reproduced the **entire original HostConfig hashes** for both containers. The retry permits only this proven equivalence while retaining all other comparisons. Rollback restored original API bytes, data/settings/keys and never restored or changed the database. The retry passed.

Only school API/web were recreated. No migration/bootstrap, host/package/SSH/firewall/shared-service change or GOTR operation occurred. All nine original container names remain and no QA container remains. The user's current VM password is unchanged.

The normal browser initially used its existing Angular 20 worker/cache, then displayed **A new version is ready**. The update guard blocked reload over an autofilled/dirty login form. With no saved work in progress, a deliberate reload opened **Angular 22.3.0**, verified from rendered DOM. No cache wipe was needed. The final preview tab is at sign-in.

Private evidence, fresh database dump, previous API/config/key references and original browser directory remain in VM `.local/vm/deployments/angular22-20261123/`. Previous images: `knowledgevine-api:vm-before-angular22-20261123` and `knowledgevine-web:vm-before-angular22-20261123`. Do not replay completed helpers. Prefer frontend-only recovery preserving current API/data/keys; the old VM API lacks initial-photo-permission support. No database restore is required by this frontend upgrade.

## Frozen production preparation — not deployed

Private local candidate: `.local/production/candidates/angular22-20261123/`, containing 72 public files, source/lockfile snapshot and nonsecret evidence. **No API deployment, database, keys, fixtures or credentials are included.** Public archive files/directories are 644/755. A later separately authorized rollout should update **KnowledgeVine web only**, retaining the actual production nginx/runtime/configuration and old hashed assets. Freshly inspect production before using any assumed baseline or recovery path.

| Frozen item | SHA-256 |
| --- | --- |
| manifest.json | `3b7e85ed2a8e7aac6aaccd62cae1623fa3d915d83fefd0c71f348965ccc1d31b` |
| index.html | `571d538a5e9293ee2a63b302dcc4b2a7bf2086475bf9f38916a76aeceefe5000` |
| ngsw.json | `b0f0a659ee2e6a3e632358d369fc13182ffe93893444a0d5944f7279c062512a` |

No production deployment or automation was created. The candidate awaits user review/sign-off.

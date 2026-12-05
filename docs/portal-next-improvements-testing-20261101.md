# Portal improvements: local and VM testing — 1 November 2026

Implemented the three approved improvements: separate teacher working drafts with autosave, the admin Today overview, and optional parent update alerts. **Erebor was not accessed or changed.** The laptop and testing VM use **Preview** notification transport with real sending disabled. No email or push notification was sent by this work.

## Where to test

- [Testing VM](http://127.0.0.1:8803/portal/login): use your existing VM account/password. All existing passwords and school records are preserved. The VM remains an HTTP development preview.
- [Laptop development](http://localhost:4200/portal/login): API listens on loopback port 5222. Fictional Morgan/Jamie/Alex Local Preview accounts and Ava/Noah Local Preview children were added only to the laptop database for browser checks. Their random passwords are in the ignored owner-only `.local/portal-next-improvements/preview.json`, never committed. They were not copied to the VM or production. Existing local accounts were not reset.

Keep `localhost` for laptop development and `127.0.0.1:8803` for VM testing so their session cookies remain separate. Only one signed-in account per browser origin is supported; sign out before changing roles.

## 1. Teacher autosave

1. Sign in as a teacher and open an assigned student's daily update.
2. Change a meal/mood observation and type a note. After about two seconds without another edit, check **Saving…**, then **Saved at HH:mm**. Times use South African time.
3. Reload or reopen that student/date. The server-saved observations and text must return together.
4. Check the admin/parent view before submitting: a private working copy is not a new submitted or parent-visible version.
5. Choose **Submit for review**, then confirm. The existing admin approval and 16:00 release rules still apply.
6. After an approval, edit again and allow autosave. The prior submitted/approved snapshot stays intact until deliberate resubmission. A correction to already released content remains subject to the existing review workflow.
7. Open the same student/day in two tabs. Save in one, then edit the stale tab. The stale tab must offer a comparison instead of overwriting the other teacher's work.
8. **Discard working draft** requires confirmation and leaves the submitted/released note intact.

An interrupted connection or expired session must not show unacknowledged edits as saved. Unsaved changes remain only in the open tab; there is no new private localStorage/IndexedDB/offline cache. After reconnecting, check the indicator and use Save draft now if needed. Closing a tab before its edits reach the server can still lose those edits.

A shared working copy has its own version, separate from the submitted note. Submission/discard clears its content but retains a generation marker so delayed saves cannot recreate an already consumed draft. Retrying the same submission after a lost response does not submit twice. Older clients cannot overwrite an active working copy or turn an existing submission back into a draft through the legacy save endpoint.

![Teacher draft restored after reload](portal-designs/next-improvements/local/teacher-autosave.png)

## 2. Admin Today overview

Admin sign-in now opens **Today**. Verify:

- Today's submitted daily notes awaiting review; the card opens today's Awaiting review filter.
- Current-week photo posts awaiting review; the filter is applied on the server before pagination.
- Due, unreviewed parent notes for enrolled students; the admin view stays read-only.
- Active Parent accounts awaiting password setup; the card opens Accounts with Parent/Pending filters.

Today's enrolled/teacher-outstanding/approved/released totals and the existing weekly reminder are also shown. Counts are school records, not attendance or read receipts. The overview refreshes on entry, return to the foreground, manual Refresh and a visible 60-second poll. Polling does not renew inactivity sessions. Failed checks clear stale figures and show an error.

![Admin Today overview with fictional local data](portal-designs/next-improvements/local/admin-today.png)

## 3. Parent update alerts: simulation only

1. Sign in as a parent and choose **Update alerts**. Both options start off.
2. Choose phone notifications and/or email fallback, then **Save preferences**. Saving preferences does not silently grant browser notification permission.
3. In Preview, **Enable alerts on this phone** explains simulation instead of opening a real permission prompt or registering a device.
4. Opt in before creating/approving a new eligible note or photo. After 16:00 SAST, allow roughly a minute for the worker. **Recent alert activity** should show **Simulated — nothing sent**.
5. Further eligible updates for the same parent/day do not produce repeated batches. Historical content available before opt-in or the deployment activation boundary does not generate alerts.
6. Turn off all update alerts and confirm. Both preferences and all server-side device registrations are revoked.

A generic future alert contains no child name, note/checklist content, photo or access token. Parent access is rechecked before dispatch and again when the portal is opened. Email fallback is optional and is used only when no usable/accepted/ambiguous phone delivery exists. Provider acceptance is not a read receipt. Definitive transient errors have bounded retries; ambiguous acceptance is recorded without blindly resending.

Personal-device registrations survive ordinary inactivity timeout, while private portal access still locks after 30 minutes. Explicit logout revokes the current registered device. Signing into a different account also revokes the previous device owner. Disabling all alerts revokes every registered device.

![Parent simulated alert activity](portal-designs/next-improvements/local/parent-alerts.png)

### Before real alerts are enabled

Real delivery remains off. It requires a phone-reachable HTTPS origin, explicitly authorised test recipients/devices, actual iPhone Home Screen/Android checks, and review/publication of a new Privacy Notice version incorporating [the proposed notification addendum](portal-notification-privacy-addendum-draft.md). The currently accepted legal document and consent hashes were not rewritten. The VM's loopback HTTP address does not let a separate phone access the VM.

The transport supports modern encrypted Web Push through Lib.Net.Http.WebPush 3.3.1 and the existing verified-TLS SMTP transport. Signing keys are environment-specific owner-only files; subscriptions are encrypted with the existing persistent Data Protection key ring. Endpoints are restricted to supported browser push providers, redirects are disabled, and endpoint credentials are excluded from HTTP logs. Production backup source now includes notification signing keys, excluding private weekly photo bytes as before. No production operation occurred.

## Verification completed

| Check | Result |
| --- | --- |
| Full backend suite against dedicated local PostgreSQL | **247 passed, 0 skipped** |
| Frontend suite | **216 passed** |
| Production Angular service-worker checks | **5 passed** |
| Linux x64 API publish and frontend production build | Passed |
| EF model/migration consistency | No pending model changes |
| Final NuGet direct/transitive vulnerability query | No vulnerable packages reported by configured NuGet source |
| Browser workflow | Autosave, reload recovery, explicit submission, filtered admin review, exact approved parent content and simulated queued alert verified |
| Phone-width alert settings | 390px, no horizontal overflow; no browser errors observed |
| VM HTTP/security checks | 14 deep links, 13 private unauthorised endpoints, 83 assets, error/redirect/304 headers passed |

The 216-test frontend run preceded a final template-only draft-status label correction; the fresh production build and browser reload verified that correction. Backend tests include version conflicts, response-loss retries, consumed-draft protection, approval preservation, role/CSRF/family boundaries, activation/16:00/late/backdated alert timing, restart/uncertain delivery, partial-device/fallback and shared-device ownership cases. They use isolated fictional fixtures and fake delivery transports.

## VM release and recovery

Release **`next-improvements-20261101-182416`**. The VM moved from migration 10 to 13 using only the three missing additive migrations: existing admin name corrections, teacher working copies, and parent notification persistence. It now has **26 public tables including EF history, 30 functions and 18 triggers**. The working-copy and notification additions total five new tables; name corrections adds the sixth table needed to bring this older VM up to the current application baseline.

A fresh private database dump was restored in an isolated networkless PostgreSQL container, with all **19 pre-existing application-table row fingerprints** matching. Configuration and existing protection keys were backed up and checked. The database container/volume/ports, original accounts/passwords/records, application appsettings, Compose/nginx configuration, host service identities and all other VM container identities were preserved. Only KnowledgeVine API/web were recreated. Notification preview settings were appended to the VM's private env file, and separate test signing keys were generated on the VM. Post-release key/config recovery copies remain private. No laptop fixtures, database, passwords or keys were deployed.

The first cutover hit an nginx 403 because the protected archive extraction made public build artifacts owner-only. Its check automatically restored the previous API/frontend. Corrected permissions only on the public website artifacts, rebuilt web, and completed the cutover on the already applied additive schema. **No database restore, migration rerun, bootstrap, host update or runtime change occurred.** Runtime remains .NET/ASP.NET Core **10.0.14**. All 83 publicly built assets and deployed API bytes matched after recovery. No API error-level startup entries were observed.

Private recovery/evidence is under `.local/vm/deployments/next-improvements-20261101-182416/` on the laptop and VM. Earlier images and original API/browser directories remain there. Notification signing keys and configuration archives are secrets; do not attach them to issues or commit them. Avoid destructive migration rollback or running an old writer against new drafts: retain saved working copies, disable real sending and prefer a forward fix. Do not restore an older database over new user activity.

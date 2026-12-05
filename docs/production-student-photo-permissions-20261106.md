# Production deployment — 6 November 2026

**API/frontend release `20261105-220041` is live on Erebor.** The release ID uses UTC; the school date is Friday, 6 November 2026 SAST. The authorized midnight job fired at **00:00:28 SAST**, the independent UTC clock was checked at **00:00:41**, and the first SSH inspection ran at **00:00:55**. Production work did not start early.

After fresh inspection/staging and image/configuration verification, the KnowledgeVine-only quiet/cutover window was **00:09:43.810–00:10:50.080 SAST**, **66.3 seconds**. Application/HTTPS/preservation checks completed at **00:11:01.643 SAST**; independent security verification and evidence recording followed. This interval measures the stop/start window, not a separately sampled exact HTTP outage duration. Only KnowledgeVine API/web were stopped/recreated.

## Live changes

- Today → **Need teacher attention** links to the outstanding-note list for the overview's displayed school date, including when its count is zero.
- **Add student** includes separate initially unchecked private-family and group-photo permissions. Selecting sharing requires the school's permission source and explicit verification. Student, parent/teacher links, permission and ordinary photo audit commit atomically; existing student edits do not replace/reset permissions. See [feature and local testing](portal-student-photo-permissions-20261105.md).

There were **no schema, function, trigger, migration, seed, bootstrap, permission-backfill or credential changes**. Photo review, 16:00 release, family/access/consent boundaries, teacher working drafts and weekly media expiry remain unchanged. Parent alerts remain **Preview with real sending disabled**. No email or push was sent, and no live test student, note, password or permission was created/edited for verification.

## Frozen package and deployment

The exact accepted package from [the scheduled plan](production-student-photo-permissions-20261106-plan.md) was hash-verified locally and after upload. Manifest SHA-256: `531b65c44a52e66c3c245819e950dc9b4a5e5fe20e578f2d9e2e44684bd0ce61`. API assembly SHA-256: `a3d8dce0caff2689e471f7f3868687390244c7d6ccc7771c7ef61edaaee12568`. All **26 API publish files** and **85 current frontend files** match. Only the API assembly/PDB differ from the prior frozen API; dependency/native-photo/runtime configuration files match.

No application source was rebuilt from the dirty working tree. Published appsettings contain logging/AllowedHosts only; production raw environment/SMTP, secure mode, notification flags, keys and storage were preserved. No VM/laptop accounts, credentials, fixtures, database or keys entered production.

Both images were built from verified tags of the actual running immutable API/web images, with no mutable pull/runtime/dependency upgrade. .NET/ASP.NET Core stays **10.0.14**; the existing nginx binary and configuration are byte-identical. The API's non-root UID **1654**, existing security/restart settings, loopback **8082/8083**, static/internal routing, unpublished DB and persistent mounts are retained. Public browser files/directories are 644/755, and application files are readable by the non-root API.

Only necessary API/web image/build and web bind-source paths changed in root Compose. The root `.env` release selector remains unchanged and is overridden by the explicit pins. The school/shared nginx configuration was not edited or reloaded. The retained TLS header include still references release `20261021-173507`; keep it available.

| Current image | Immutable image ID |
| --- | --- |
| `knowledgevine-api:20261105-220041` | `sha256:85789da7e6bce80acacf4335982e26f905daf75d56fad444d0ff095726b7409b` |
| `knowledgevine-web:20261105-220041` | `sha256:6b71a5d4266b24f83a78061d0efe4364750ae3f4f4a99cb671ac72e8e8814fed` |

## Backup, recovery and preservation

Fresh pre-release recovery set: `/root/KnowledgeVine/.local/production/backups/20261105-220947`. The dedicated `knowledgevine_live` dump and private key/configuration archive were restored into a temporary PostgreSQL container using the exact deployed DB image, **no network and no published ports**. Complete row fingerprints matched across **all 26 tables including migration history**, with recoverable keys/config verified. Only that labelled temporary container and its anonymous volume were removed.

Encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261105-220041.enc`, SHA-256 `ed9ec764639d6e4532704fbb0d4de98b6e3d9d07f9d88a7065defe986760e53b`. Component hashes and authenticated encryption/decryption round trip passed. The existing private recovery key remains separate from the archive. The archive includes authentication and notification signing keys, private configuration and prior Compose/environment; it excludes indefinite copies of ephemeral private child-photo bytes.

All original rows match before reopening **and at final verification**: 23 accounts, 12 student records (nine currently enrolled), 45 daily updates, 46 review/submission revisions, 24 working-copy generation records, 13 consent records, 11 photo permissions, links, reminders, parent messages and other stored evidence. Schema remains **13 migrations, 26 public tables, 30 functions and 18 triggers**; migration and function/trigger fingerprints match. Persistent key/private environment hashes are unchanged. All **28 private media files** (12,824,852 bytes) retain their hashes; storage/expiry configuration is unchanged.

Fresh production inspection found the **4 November GOTR release plus its current fallback**, rather than the older container set in the previous runbook. All **four actual GOTR container IDs/images/start/restart state, ports, mounts, networks, security and configuration hashes** match this run's fresh baseline. All **26 protected configuration hashes** and shared nginx, Docker and host PostgreSQL service identities match. GOTR HTTPS returns 200. No GOTR business-data/host-PostgreSQL query, client deployment, host/package/runtime update, SSH/firewall change, reboot, shared reload/restart or global Docker operation occurred.

## Verification

- Accepted local checks remain tied to the frozen bytes: **252 backend, 220 frontend, 37 focused frontend and six production PWA upgrade checks**, including upgrade from the actual previous production frontend.
- A standalone probe against the exact new application assembly used an explicitly **read-only transaction** and no application host/background jobs/mail sender. It checked the admin directory/Today/reminder/legal documents, two teachers' worklists and **88 current/historical editor views**, 13 ready parents' preferences/access and **54 feed rows**, all **45 note review/history projections**, 22 message views and 17 photo views. The new initial-permission input is present; stored permissions remain unchanged.
- **85 current assets plus 45 retained prior hashed JS/CSS compatibility files** match through server loopback and public HTTPS. Fourteen public/portal deep links per origin pass, including Add student and dated outstanding notes. Existing open clients can load their prior chunks without changing new entrypoints.
- Private APIs and an unauthenticated student-create request return 401/no-store. Secure antiforgery cookie, HTTPS/CSRF boundaries, unchanged accepted legal hashes, hidden development diagnostics and `/portal/` worker/manifest scope/MIME/revalidation checks pass.
- Independent enforced security verifier passes **14 deep links, 13 private unauthorized endpoints and 85 current assets**, including error/redirect/304 headers and existing HSTS `max-age=300`.

Live authenticated creation/consent writes were deliberately left for the school's normal use; they were exercised in the isolated local HTTP suite. No actual-phone installation/delivery result is claimed by this deployment.

## Operations and recovery

Immutable application release: `/root/KnowledgeVine/releases/20261105-220041/`, with `api/`, `web/`, the read-only probe and generic `operations/database.py` / `operations/maintenance.py`. Private deployment evidence/helper/prior Compose/image references: `/root/KnowledgeVine/.local/production/releases/20261105-220041/`, mirrored in the local ignored directory. No persistent interactive SSH session was opened.

Prior API image is tagged `knowledgevine-api:pre-20261105-220041`, ID `sha256:1abdfd272b195a1bb79c658c644443b1ce998562efd812e2af8ab1a299c7d0cf`; prior web is `knowledgevine-web:pre-20261105-220041`, ID `sha256:ff0edc5c715cb3f04df77b468ce3efc4a397a1f2aaa883ca10d6ce53b5cbb8dd`. Prior immutable assets and original private Compose remain retained.

Prefer a forward fix, or a reviewed **frontend-only rollback keeping the compatible new API**. Do not blindly restore prior Compose/API after newer clients can submit `initialPhotoPermission`: the older API can silently ignore that optional JSON. Any API fallback must explicitly handle this client compatibility issue. Preserve existing permission/audit records and working-draft generation markers; never restore an older database over new client work or reverse earlier migrations. The helper's `resume` action is only for a failed pre-cutover quiet window while root Compose is still original, not a post-cutover rollback command.

The completed one-time automation **`deploy-knowledgevine-6-nov-midnight` was deleted**. This deployment will not recur.

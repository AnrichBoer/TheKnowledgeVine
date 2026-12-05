# Production parent/student name corrections — 1 November 2026

User explicitly authorised building and deploying this feature to Erebor. Release **20261101-114657** is live. This was a KnowledgeVine-only application/schema deployment; no VM deployment, GOTR deployment, host package updates, reboot, SSH/firewall change or shared nginx reload was performed.

## Behaviour

- Accounts → **Manage parent** → **Edit details** corrects first name/surname. The email remains read-only. Pending and inactive parent accounts are supported; teacher-only/admin accounts are excluded.
- Students → **Edit student** → **Edit details** corrects names separately from access/enrolment, family links and teacher assignments.
- Required/max-length validation, expected-record versions and administrator/antiforgery enforcement protect saves. A real correction and its append-only audit history commit atomically. Trimmed no-op saves create no history. No invitation/reset email is sent by a name correction.
- Existing passwords, security stamps, login emails, roles and links are retained. See [implementation and local verification](portal-name-corrections-testing.md).

## Production preflight and release

The fresh inventory contained **seven running containers**, including four GOTR current/fallback containers. KnowledgeVine's dedicated PostgreSQL 18.6 container remained on its existing volume, external network and unpublished DB port. API/web remain bound only to **127.0.0.1:8082/8083**. All active private settings, raw SMTP environment, persistent key/photo mount, feature configuration, non-root API user and restart policies were preserved.

Both fresh builds passed. The release uses the exact existing patched API image as its base and the exact existing web image as its nginx base. Running .NET and ASP.NET Core remain **10.0.14**; nginx remains **1.31.6**. No mutable runtime/base upgrade was introduced. Published appsettings contain only logging/AllowedHosts; no local credentials, test fixtures, VM databases or unsanitized settings were shipped.

Only API/web image/build paths and the immutable web bind paths changed in Compose. Parsed old/new configuration comparisons verified everything else. No proxy change was needed; the existing 16 MiB school upload limit, CSP/TLS headers and retained `20261021-173507` header include remain intact.

| Current image | Immutable ID |
| --- | --- |
| `knowledgevine-api:20261101-114657` | `sha256:4a1c10b594f0e94127a0ab9ac65b787581e433ae1455f248bd7e4068a59d0d6f` |
| `knowledgevine-web:20261101-114657` | `sha256:d7716eee0cd7ca96f980df61868595fc1b93edd2bdf36ce61198979707f3af15` |

## Fresh backup and migration rehearsal

Only KnowledgeVine API/web were stopped. The measured quiet/cutover window was **94.7 seconds**, from `2026-11-01T11:53:11.682362+00:00` to `2026-11-01T11:54:46.359725+00:00` UTC; the public readiness checks then passed.

Fresh private server backup: `/root/KnowledgeVine/.local/production/backups/20261101-115317`. It contains the dedicated `knowledgevine_live` custom-format dump plus authentication keys, database/API/SMTP configuration, Compose/environment and the school vhost. Ephemeral private child-photo bytes are excluded from indefinite archives and remain in their existing private persistent storage with the existing weekly expiry/cleanup policy.

Recovery was actually verified in a temporary PostgreSQL container using the **exact currently deployed DB image**, **no network and no published ports**. All 19 existing application tables matched their source row counts and complete-row fingerprints; archived keys/config matched too. The candidate migration was then rehearsed on that isolated restored clone: all existing data stayed identical, the eleventh migration applied, and the new history table/privileges were verified. Only the labelled temporary restore container and its temporary anonymous volume were removed.

Encrypted off-server copy: `/home/anrich/dev/backups/knowledgevine/portal-pre-20261101-114657.enc`. Ciphertext SHA-256: `4a52dd56845c113f2facec92a78e3b07ec9a46cd23cf974314358e944f07c6d9`. The archive's component hashes and authenticated encryption/decryption round trip passed. The existing private recovery key remains separate from the archive and repository. Previous application images/assets and patched-runtime recovery references are retained; no global image cleanup was run.

Live migration **20261101075038_AdminNameCorrections** ran as the dedicated migrator in a transaction with a lock timeout. It adds `profile_changes`, indexes/restrictive FKs, one validation function/append-only trigger and its EF history entry. Runtime SELECT/INSERT are allowed; UPDATE/DELETE and public access are revoked. There are now **11 migrations, 21 public tables including EF history, 28 functions and 16 triggers**. No seed/bootstrap/full schema replay or existing-record rewrite ran. Every original application table matched before reopening; a subsequent check also found no differences at verification time.

## Verification

- Local PostgreSQL-backed suite: **227 backend tests passed**, zero skipped; **204 frontend tests passed**, final 27 workspace tests passed; fresh API publish/frontend production build passed and model/migration consistency passed.
- A standalone probe using the exact newly published application assembly read the actual admin directory, teacher worklists/editors, parent feeds, note/review history, reminders, acceptance evidence, parent messages and photo views in an explicitly **read-only transaction**. No application host, duplicate cleanup worker, mail sender or customer write was started by the probe.
- Direct web/public HTTPS checks verified **80 exact artifact hashes per origin**, deep links, private 401/no-store boundaries, Secure antiforgery cookies, manifest/worker content types, `/portal/` service-worker scope and update caching. Both new PUT endpoints reject unauthenticated requests. Development DB health/Swagger remain hidden.
- Dedicated HTTPS/CSP verifier: **14 deep links, 13 private endpoints, 80 assets**; error/redirect/304 headers and existing five-minute HSTS passed. Live portal browser loads without warnings/errors. Existing account passwords were not used or changed for deployment tests; authenticated correction UI/save was already tested locally and is ready for the user's live acceptance test.
- Fresh package checks found no reported production npm or direct/transitive application NuGet vulnerabilities. The lockfile and published dependency hashes are tied to this release's private manifest. The fixed runtime remains consistent with [Microsoft's Brotli advisory](https://github.com/dotnet/runtime/security/advisories/GHSA-p3jp-9v83-76w9). This deployment check is not a new comprehensive host or GOTR dependency audit; earlier separately recorded fallback findings are outside this change.
- **All four GOTR container IDs, images, start/restart state, ports, mounts, network and runtime-configuration hashes match the initial baseline.** Shared Docker/nginx/host-PostgreSQL service identities and all 24 protected configuration file hashes match. GOTR HTTPS remained 200. No GOTR database was queried. KnowledgeVine DB container, keys/private settings and API environment hashes also match. No real email was sent.

Private deployment evidence is under `/root/KnowledgeVine/.local/production/releases/20261101-114657/`, copied locally to the matching ignored `.local/production/releases/20261101-114657/`. Each SSH/scp command completed; no persistent SSH session was opened.

## Scoped recovery

Saved prior Compose and patched-runtime image IDs are in the private release's `previous/` and `rollback-images.json`. For an application problem, review current state and use only the release helper's scoped `rollback` action from `/root/KnowledgeVine`; it restores the prior photo-aware .NET 10.0.14 API/web and Compose while retaining the additive migration, database, keys and any new correction history. It never restores an old database over subsequent parent/staff activity. Do not run schema Down if history exists, revert to a vulnerable runtime, replay initial provisioning, remove volumes or restart shared services. Prefer fixing forward if new corrections have been recorded.

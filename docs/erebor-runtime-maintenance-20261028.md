# Erebor scheduled runtime and host maintenance — 28 October 2026

**Runtime rollout completed in the user-approved 19:00 SAST window. Both sites are available. Host package installation and reboot were not started: Afrihost console/rescue access is still unconfirmed.** The user answered that they need to check that access. No SSH/firewall change was made. This is a partial completion of the combined maintenance plan, not a completed host update/reboot.

## Authorised scope and baseline

The user authorised patching both KnowledgeVine and Gas on the Run following the shared-VM rehearsal, taking fresh private recovery copies, supported Ubuntu maintenance updates and a host reboot. Temporary outages were authorised. The user subsequently explicitly requested no SSH changes; SSH keys/configuration/authentication and firewall policy are unchanged.

Fresh inspection at 19:03 SAST found seven running containers, healthy services, no failed units, about 59 GiB free disk and 2.9 GiB available memory. Production differs from the VM: GOTR has four retained containers and uses host PostgreSQL 16.15, while KnowledgeVine has three containers and its dedicated PostgreSQL 18.6 database. No retired Compose entry point was used.

| Component | Before | Verified running runtime | Preserved application release |
| --- | --- | --- | --- |
| KnowledgeVine API | .NET/ASP.NET Core 10.0.13 | 10.0.14 | 20261028-042720 |
| GOTR live API | 10.0.13 | 10.0.14 | 20261022-101520 |
| GOTR compatible rollback API | 10.0.12 | 10.0.14 | 20261022-101520 |

The [Microsoft advisory](https://github.com/dotnet/runtime/security/advisories/GHSA-p3jp-9v83-76w9) identifies 10.0.14 as the .NET 10 fix for CVE-2026-111497. Installed affected runtimes were confirmed; an exposed attacker-controlled Brotli decoding path was not demonstrated. This servicing change does not resolve unrelated findings in the earlier security review.

All candidates use the verified official Noble base:

`mcr.microsoft.com/dotnet/aspnet:10.0.14-noble@sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee`

They copy each exact deployed `/app` from its prior image. Full application-file hashes match, and framework-dependent deployment was checked. No application republish, feature deployment, schema migration, bootstrap, seed, user/password change, email, payment or business write is part of this maintenance. No parallel production application instance was started. Credential-free compatibility probes use no network; database probes are separate short-lived read-only clients, without application background services.

## Recovery and preservation

Fresh scoped dumps are taken only from `knowledgevine_live` in `knowledge-db` and the verified host database `gotr`. Private configuration, authentication keys, GOTR uploaded images, current/fallback container images, and fixed candidate images are protected. KnowledgeVine's private weekly photo directory remains in place and is excluded from retained backup archives.

Isolated restores use temporary PostgreSQL containers with `--network none`, no published ports, and scoped temporary-volume removal. Every public application table is fingerprinted: 20 KnowledgeVine and 18 GOTR tables. Recovery archive files are checked against their source bytes. Encrypted off-server recovery files use authenticated AES-256-GCM and a verified decrypt/hash round trip; keys are held separately from backup files and are not committed.

Private server evidence: `/root/KnowledgeVine/.local/production/maintenance/runtime-host-20261028-1700/`.

Private laptop evidence/tools: `.local/production-maintenance-20261028/`. Off-server archives: `/home/anrich/dev/backups/knowledgevine/runtime-host-20261028-1700/` and `/home/anrich/dev/backups/gotr/runtime-host-20261028-1700/`. The private `decrypt-recovery.py` tool decrypts one file locally and performs no database operation. Never restore these dumps over subsequent customer activity.

Before-runtime images are retained under `maintenance-recovery/*:before-20261028-1700`. These contain the affected runtime and are emergency comparison/recovery material, not normal patched rollback choices. Both old and fixed image bytes are included in encrypted recovery archives.

## Verification corrections and outage accounting

The first image build stopped before producing a candidate because Docker requires a named local image tag rather than `sha256:…` as a Dockerfile stage source. A second preparation attempt identified an omitted optional image-config `Cmd` field. Both were corrected before application cutover. Image-level environment comparisons exclude only the expected runtime version variables and prevent live container credentials from being baked into replacement images.

The initial KnowledgeVine readiness check incorrectly used the development-only health URL and initially retained an `/api` prefix on the direct API port. Production intentionally returns 404 for that development endpoint; its outer proxy strips `/api/`. These check failures briefly returned the prior API image. Verification was corrected to the existing production privacy-document endpoint and the fixed image was reapplied. No route was added or security restriction relaxed to satisfy a test.

The initial GOTR isolated restore comparison used different PostgreSQL session timezones. Production uses `Africa/Johannesburg`; isolated PostgreSQL defaults to UTC. JSON fingerprints of `timestamptz` values therefore differed. The existing GOTR APIs were restarted while the check was corrected to use the same timezone. A fresh quiet-period dump and fingerprint baseline are required before retrying; existing configuration/image archives may be reused only after integrity and current-source comparisons. No live database was restored.

The recorded stop-to-final-verification durations include archive generation, off-server transfer and verification. They are conservative maintenance intervals, not a continuous external uptime measurement.

KnowledgeVine's recorded interval was **427 seconds**. GOTR's successful retry interval was **400 seconds**, in addition to the initial restore-check interruption. The sites returned before all subsequent read-only checks/recovery-file housekeeping finished. All seven containers, including both GOTR web health checks, were healthy at 19:38 SAST. Successful route-helper checks at 19:42 SAST did not switch public traffic.

The public GOTR catalog comparison was also corrected to use the existing forwarded HTTPS scheme and `/api` prefix. Product `imageBlob` URLs depend on that request context. Direct API catalog responses remained byte-identical to the baseline; public responses match direct responses with the same normal ingress headers. No application or proxy change was needed.

## Completed verification and fixed recovery references

- All three running APIs list **only 10.0.14** for `Microsoft.NETCore.App` and `Microsoft.AspNetCore.App`; framework-dependent configuration and every original `/app` file hash match.
- Both database restores match every public-table fingerprint. After runtime cutover, all **20 KnowledgeVine and 18 GOTR** table fingerprints still match the fresh quiet-period snapshots, including credentials, accounts, links, notes, reviews, legal evidence, messages, reminders, catalog/orders and photo metadata.
- Three short-lived fixed-runtime database probes successfully opened fresh guarded connections and rolled back read-only transactions. No application instance/background job was used for those probes.
- All **548 GOTR uploaded image files**, KnowledgeVine authentication keys and private photo-file hashes match the initial baseline. Runtime environment/configuration, JWT/issuer/feature controls, ports, mounts, networks, non-root users and security/resource restrictions are preserved. Existing web/database containers were not recreated.
- KnowledgeVine's public verifier passes **80 exact frontend file hashes, 14 deep links and 13 private unauthorised endpoints**, including secure/private caching, redirect/error/revalidation headers and existing five-minute HSTS. Development health/Swagger routes remain hidden.
- GOTR passes public HTTPS/header/PWA checks for both hostnames, public product/category image samples, private order denial, reset-mail-disabled behaviour and catalog equivalence. Both current/fallback private health/catalog checks pass. Release, rollback and legacy fallback compatibility helpers pass readiness without changing routes.
- Credential-free normal Brotli round-trip/decoder checks pass in all three fixed images. KnowledgeVine's actual isolated photo worker converts the non-personal HEIC sample to the expected **1280×854 JPEG** and thumbnail. These were compatibility checks, not exploit tests.
- Host nginx syntax is valid; Docker, nginx, host PostgreSQL, SSH socket/service and certificate-renewal timer are active, with no failed units observed. The boot ID remains `ba503b96-3b89-498c-a12e-45d45bd15128`: no reboot occurred.

Current image IDs:

| Image | Immutable ID |
| --- | --- |
| `knowledgevine-api:runtime-20261028-1700` | `sha256:2864e161eafc0bf6cd7ea729630f80e5145e1b0c2f96b4fbe2be0eb10907933a` |
| `gotr-security-api:runtime-20261028-1700` | `sha256:411d4a545b31136b859ec9276ea298fab9d6d607962cec58fab8909259986779` |
| `gotr-security-rollback-api:runtime-20261028-1700` | `sha256:4b69465b0946978e99d47f3525e100161201b7a8fa089e657804209dc1e3c248` |

Both Compose files pin the new tags. GOTR's recovery inventory pins the new IDs and updated Compose hash; normal rollback no longer selects 10.0.12/10.0.13. KnowledgeVine's current/future production API Dockerfile bases pin the official fixed digest. The source production runbooks/references were updated without publishing unrelated checkout changes.

Canonical encrypted recovery packs include `config-and-files.scoped.tar.gz.aesgcm` and `after-runtime-recovery.tar.gz.aesgcm`, together with dumps, scoped role definitions, restore verification and Docker image archives. Container-inspection recovery metadata is separated by application. Shared host nginx/TLS/boot configuration is included as private host-recovery material. Source byte comparisons and authenticated off-server round trips pass; database dumps were actually restored in isolation. No whole-host/provider-snapshot restore was performed. Private recovery keys are not included in the archives or repository.

## Host maintenance preflight

Refreshed metadata proposes **82 upgrades, 20 newly installed firmware dependencies, zero removals, zero held updates**. The reviewed transaction remains within Ubuntu 24.04 and the installed PostgreSQL major. It includes Docker 29.1.3 → 29.9.2, containerd, AppArmor, networking/cloud-init/initramfs tools and firmware changes. No package installation has started while console/rescue access is unconfirmed.

The running kernel is **6.17.0-1018-azure**; GRUB's existing default selects the already installed **7.0.0-1017-azure** kernel. Other retained kernels include 6.8.0-147-generic. The host has a pre-existing reboot requirement after 139 days of uptime. This is a material production difference from the VM; no zero-risk reboot or matching kernel is assumed. The existing SSH socket and service are active, with socket activation enabled. No SSH setting was changed.

Do not silently run this one-time maintenance on a later date. Complete or reschedule the host phase only after recovery access is confirmed and within a user-agreed window. No distribution/database major upgrade, removals, autoremove, global Docker prune, firewall/SSH hardening or unrelated configuration changes are authorised here.

Final host verification at **19:49 SAST** confirmed all seven containers healthy, no failed units, valid nginx configuration and active host services. Installed package inventory and boot ID are unchanged from preflight; Docker remains 29.1.3 and the existing reboot requirement remains pending. Root filesystem has about 55 GiB free, and `/boot` about 1.6 GiB free. The one-time rollout schedule was removed to prevent a later unattended retry. Existing maintenance SSH commands completed; no persistent implementation SSH session is required.

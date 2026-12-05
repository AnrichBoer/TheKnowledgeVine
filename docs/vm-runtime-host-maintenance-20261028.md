# VM runtime and host-maintenance rehearsal — 28 October 2026

**Completed on `ubuntu24testenv` only. Erebor was not connected to or changed.** The user authorised the runtime patch, Ubuntu updates and reboot rehearsal, then explicitly confirmed patching GOTR too. Both applications now run the fixed runtime on the VM.

| Component | Verified result |
| --- | --- |
| KnowledgeVine API | Microsoft.NETCore.App and Microsoft.AspNetCore.App **10.0.14** |
| GOTR main API | Both shared frameworks **10.0.14** |
| GOTR compatible fallback API | Both shared frameworks **10.0.14** |
| Ubuntu host | **18 packages upgraded**, none installed/removed; no distribution upgrade |
| Docker Engine | **29.9.0 → 29.9.2**; containerd and Compose plugins also patched |
| Kernel | **6.8.0-147-generic**, unchanged; no kernel upgrade was offered |
| Final startup | Both projects returned automatically after reboot; no manual Compose start required |
| Services | Docker, nginx, SSH and host PostgreSQL active; no failed systemd units |
| KnowledgeVine data | All **20 public-table fingerprints**, migration history, keys, credentials and application bytes preserved |
| GOTR data | All **18 table fingerprints**, **543 image files**, accounts/JWT/config and catalog responses preserved through its runtime patch and final reboot |

Microsoft identifies [CVE-2026-111497](https://github.com/dotnet/announcements/issues/494) as a high-severity Brotli decoder issue. Exposure requires attacker-controlled Brotli decoding; default ASP.NET Core/HttpClient configurations do not automatically enable it. [10.0.14 release notes](https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.14/10.0.14.md) identify the fixed servicing release. The KnowledgeVine source search found no explicit Brotli/request/automatic-response decompression path; this is not proof that no dependency can expose one. No exploitability claim or malicious-payload test was made.

Updating Ubuntu does not replace runtimes inside existing application images. All three APIs were rebuilt from the official **`mcr.microsoft.com/dotnet/aspnet:10.0.14-noble`** image, pinned to digest `sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee`. Ubuntu Noble and the existing .NET 10 major release were retained. Existing `/app` bytes were copied from each previous image and verified identical; no application republish, code/behaviour change, migration, seed or credential reset was performed. No new decompression middleware was enabled.

## Work performed

1. Guarded SSH to **127.0.0.1:2222**, hostname `ubuntu24testenv`; recorded runtime, application/configuration/key hashes, KnowledgeVine rows, packages, kernel and boot ID. Only the VirtualBox VM UUID `e3595d34-0371-4326-aec4-fc8b07b819b5` was operated on. The laptop OS was not updated or rebooted.
2. Created VirtualBox snapshot **`knowledgevine-pre-maintenance-20261028`**, UUID **`ef97c5bc-6711-468b-b901-314951963e71`**, before runtime/package changes. It is a whole-VM recovery snapshot and includes GOTR and private test configuration. KnowledgeVine had no private photo files/rows at that point. Keep it private; restoring it discards later VM testing changes. It was created successfully but was not itself restored during this rehearsal.
3. Took a fresh KnowledgeVine-only database/key/config backup and verified an isolated PostgreSQL restore matching all 20 original public tables. Built the patched API, changed only its image and pinned its future Dockerfile. Web/database container IDs, ports, mounts, settings/keys and all application bytes were preserved.
4. Refreshed the VM's existing package sources and reviewed `apt-get -s --no-remove --with-new-pkgs upgrade`. Applied the 18 reviewed updates with existing configuration retained. No removal, autoremove, new repository, Ubuntu release change, database major upgrade, firewall/SSH policy change or global Docker cleanup was performed. `dpkg --audit` was clean; the remaining update simulation reported no upgrades.
5. Rebooted the VM. A new boot ID and fresh SSH/API database readiness were verified in approximately **19.1 seconds**. Host configuration hashes for the recorded SSH/nginx/PostgreSQL/Docker/repository files were unchanged, with no failed services or further reboot requirement.
6. The final inventory corrected an earlier mistaken assumption: this VM also contains the existing GOTR mirror. It recovered from the first reboot but still had 10.0.13 APIs. The user explicitly authorised patching those main/fallback APIs as well. No GOTR production connection was used.
7. Verified GOTR's target as the dedicated **`gotr-vm-db` container / `gotr_vm` database**, with connection host `db` on the VM-only internal network. Captured all 18 table fingerprints and all 543 image hashes, backed up its database/images/private settings and verified a network-isolated database restore. That GOTR data baseline was captured **after the first host reboot**, before its runtime patch.
8. Built GOTR main/fallback images using the same fixed base, preserving their original application bytes, UID 1000, read-only filesystems, dropped capabilities, no-new-privileges, resource limits, ports, volumes, JWT/config and static proxy addresses. Patched and checked the fallback first, then main. Only their image references changed in the VM Compose file; web/TLS/database containers and KnowledgeVine were not recreated by this cutover. Both future VM API build contexts and the repository's VM Dockerfile pin the fixed base.
9. Rebooted once more with **all three APIs patched**. Fresh boot ID, SSH and KnowledgeVine readiness returned in approximately **19.3 seconds**. Both projects started automatically and passed their checks. The GOTR laptop loopback tunnel was reopened after reboot; VirtualBox forwarding rules were unchanged.

## Checks completed

- `dotnet --list-runtimes` in each running API reports .NET/ASP.NET Core **10.0.14**, with no active 10.0.13 shared framework.
- KnowledgeVine's fresh HTTP checks cover database readiness, **80 exact frontend file hashes, 14 deep links, 13 private unauthorised endpoints**, private caching and redirect/error/revalidation headers. The actual sign-in page/logo renders without console warnings/errors after reboot. The application files and all 20 original public-table fingerprints match the original baseline, including password/key and migration evidence.
- A credential-free, network-isolated normal **BrotliStream round trip and BrotliDecoder valid-input check** passed on 10.0.14. A non-personal HEIC sample still produces the expected 1280×854 JPEG and thumbnail through KnowledgeVine's actual decoder. These are compatibility checks, not exploit tests or evidence of an enabled application attack path.
- GOTR's **36 existing read-only VM security checks**, including explicitly trusted VM-certificate HTTPS, pass after the final reboot. Main/fallback health, websites, private order denial, headers, PWA files, non-root/read-only/capability/network restrictions pass.
- GOTR's full public product responses are byte-identical to pre-patch responses for main and fallback. All 18 table fingerprints, image bytes and private settings/account/JWT hashes match. No order, performance review, upload, account, password or database schema was changed.
- Both API images and their previous `/app` contents match byte-for-byte. Existing application regression suites were not rerun against changed source because application source/binaries were unchanged; this record reports the runtime/host checks actually performed. Authenticated order creation, staff-review writes and new portal submissions were not exercised during maintenance.
- The final browser checks show the KnowledgeVine and GOTR sign-in pages rendering on their original testing URLs. No real user was signed in and no email or legal acceptance was generated.

One verification guard initially rejected normal Docker address reassignment after reboot. **GOTR's dynamic internal database-network IPs changed**, while its configured static API/proxy network addresses, loopback ports, mounts and credentials stayed fixed. The guard was corrected to allow only that expected private dynamic network after a changed boot ID, and then explicitly verified the network remained internal and within `172.29.78.0/24`. Fresh main/fallback catalog reads verified service-DNS/database connectivity. No application/network policy was changed to silence the check.

## Recovery and current files

Private evidence, before-images, database dumps, configuration/key archives and the verified restore results are under:

`/home/anrich/KnowledgeVine/.local/vm/maintenance/runtime-maintenance-20261028-130527/`

Ignored laptop evidence is under `.local/vm-maintenance-20261028/` in this repository. These files contain private recovery material and must not be committed. Whole-VM snapshot and the application/database restore checks are separate recovery mechanisms; a successful dump restore does not mean the whole-VM snapshot was restored/tested.

- KnowledgeVine current image: `knowledgevine-api:runtime-maintenance-20261028-130527` (the existing `knowledgevine-api` alias also points to it). Source `/home/anrich/KnowledgeVine/api/Dockerfile` pins the fixed base; Compose and its private env files are unchanged.
- GOTR current images: `gotr-vm-api:runtime-maintenance-20261028-130527` and `gotr-vm-fallback-api:runtime-maintenance-20261028-130527`. Its `compose.yml` pins those two API tags while preserving the existing web/TLS/database references and `.local/release.env`.
- Old application images are retained as `knowledgevine-api:vm-before-runtime-maintenance-20261028-130527`, `gotr-vm-api:before-runtime-maintenance-20261028-130527` and `gotr-vm-fallback-api:before-runtime-maintenance-20261028-130527`. Reverting to those **reintroduces the affected runtime**; they are recovery/comparison images, not patched fallbacks. GOTR's currently running compatible fallback is patched.
- Full image/DB restore is not required to undo a runtime-only application cutover. Prefer reviewed fixes forward; never restore a pre-maintenance dump over later testing data casually. No Docker-wide prune or volume removal was used; only the labelled temporary isolated restore containers/volumes were removed.

## Production remains separate

This rehearsal authorises no Erebor operation. Its actual packages, kernel, runtime packaging, other-client configuration and current datasets must receive a fresh review before a separately authorised rollout. **The VM offered 18 updates; that is not a substitute for Erebor's previously reported 82-package list.** Verify current recovery/console access, backups for both applications/databases/uploads/keys, startup policies and a maintenance window for all clients before a host reboot. A production reboot interrupts both sites even when runtime cutovers are handled one application at a time. No production database, firewall, SSH policy or .NET installation was changed here.

Testing links: [KnowledgeVine](http://127.0.0.1:8803/portal/login), [GOTR main](http://127.0.0.1:18081/), [GOTR fallback](http://127.0.0.1:18083/). GOTR uses its existing laptop SSH tunnel; neither application gained a new public port.

![GOTR VM sign-in after the patched restart](portal-designs/runtime-maintenance-20261028/gotr-after-reboot.png)

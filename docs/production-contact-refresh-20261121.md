# Contact Us frontend deployment — 21 November 2026

The approved Contact Us refresh is live on [the school website](https://www.knowledgevinemontessori.co.za/contact). Frontend release **`20261121-103420`** uses the exact frozen candidate from [local preparation](production-contact-refresh-20261121-plan.md). The API remains **`20261105-220041`**. Only KnowledgeVine web was recreated; school API/database, all four GOTR containers and shared services were preserved.

The successful cutover began **12:42:17 SAST** and verification finished **12:42:21 SAST** on 21 November 2026 (**10:42:17–10:42:21 UTC**, 4.4 seconds). This measures cutover plus checks, not a separately sampled exact HTTP outage.

## Scope and integrity

The contact page now uses the approved cream/green/gold layout, arched existing classroom photo, clear address/telephone/email/directions, and accessible enquiry form. Existing field limits, email endpoint/payload, retry/error behavior, duplicate-send protection and confirmed-success reset remain. Home/About, shared navigation/footer, portal behavior, security configuration, dependencies, API/schema and school data did not change.

- Frozen candidate: `.local/production/candidates/contact-refresh-20261121/`.
- Manifest SHA-256: `2202dc6acced6f39f351ebf3e4b4a0d746ca02e43d57570d3936beae5bd98156`.
- Public archive SHA-256: `5c8ecf4fa83b9594db69ecd5ab6eb31c00ee1c451a903c1b67c81ef049b9a7bc`.
- Active frontend: `/root/KnowledgeVine/releases/20261121-103420/web/browser`.
- Image: `knowledgevine-web:20261121-103420`, ID `sha256:1d4b3389b8ad42a18c87fddded039886d3d13a35f97162ecc4140217e0907433`.
- Existing nginx **1.31.6** binary/configuration retained from the actual immutable current web image. Image runtime configuration and nginx binary hashes match. No mutable pull or runtime update was performed.
- Public directories/files are explicitly 755/644. The release retains **82 prior hashed JS/CSS compatibility files** for already-open sessions alongside **83 current files**. Existing worker code, manifest and stable assets are unchanged.
- Root Compose changes are restricted to web image, build context/base reference and public browser bind source. The nginx configuration bind remains `/root/KnowledgeVine/releases/20261105-220041/web/nginx.conf`; retain that release. API/database definitions and all global Compose settings match the fresh baseline.

## Permission failure and recovery

The initial attempt started **12:39:40 SAST**. The extractor ran with a deliberately private `umask 077`; passing mode 755 to directory creation still produced 700 directories. Static requests failed readiness. The guard automatically restored the prior frontend at **12:40:20 SAST**, a 40.3-second attempt/recovery interval. A separate continuous HTTP outage measurement was not taken.

The inactive release directories were explicitly changed to 755, retaining file mode 644. Before retry, **all 165 current/compatibility assets were read and hash-verified as the actual nginx worker user through the staged bind mount**. The deployment helper now explicitly applies directory permissions after extraction. The fresh rollback state was compared against the original baseline: school API/database, GOTR, private settings/keys and shared services were unchanged. The successful retry used that verified recovered baseline; the frozen application bytes/archive were not changed.

## Verification and preservation

- Local preparation passed **220 frontend tests**, including nine mocked contact tests, the production build without warnings, responsive browser checks and **six production PWA tests**, including upgrade from the actual prior deployed frontend retained locally. No unrelated source was rebuilt for deployment.
- Both nginx loopback and public HTTPS serve all **83 current assets** and **82 compatibility assets** with the expected hashes. **Ten deep links per origin** pass, including Contact, retired Open Day query links, Home/About and portal entry routes. Classroom image MIME, worker scope `/portal/`, manifest/worker revalidation, private 401/no-store and Secure antiforgery-cookie checks pass.
- The independent enforced browser-security verifier passes **14 deep links, 13 unauthorized private endpoints, all 83 current assets**, plus error/redirect/304 response headers and existing HSTS `max-age=300`.
- Live browser review confirms the redesigned page, original classroom image, enquiry shortcut, successful form submission and cleared fields.
- Before/after/final-after-enquiry inventories confirm identical **school API/database container IDs/images/start/restart state/configuration/ports/networks/mounts**, API assembly/runtime hashes, private settings and **two key files**. Runtime remains .NET/ASP.NET Core 10.0.14; notifications remain Preview with real delivery disabled.
- All **four GOTR containers** match the fresh baseline identities, images, start/restart state, configuration/environment hashes, ports, networks and mounts. **29 protected configuration hashes** and nginx/Docker/host PostgreSQL service identities match. Both public sites return HTTPS 200.
- No database connection/query/migration/seed/bootstrap/restore, API restart, private-photo copy, GOTR change, shared-service restart/reload, host/package/SSH/firewall change or reboot was performed. Current accounts/passwords, school records, private photo storage and keys were not modified by this frontend deployment.

## One authorized live enquiry

The user additionally requested one real enquiry after deployment. This superseded the preparation plan's no-mail-test instruction for this single test only. One click on the live form submitted:

- Name: **Knowledge Vine deployment test**.
- Reference: **`KV-CONTACT-20261121-103420`**.
- Existing configured recipient: **info@knowledgevinemontessori.co.za**.
- Existing subject: **New Contact Form Submission**.

By **12:43:34 SAST**, the form displayed “Thank you! Your enquiry has been sent” and cleared all four fields. The existing API reports success after the SMTP transport completes. **Inbox delivery was not independently checked**; the user can check inbox/spam for the test. No parent/staff invitations, resets, push alerts or further test messages were sent.

![Live contact page and enquiry confirmation](website-designs/contact-refresh/production-enquiry-success-20261121.jpg)

## Operations and rollback

Private server evidence/helper/recovery material is at `/root/KnowledgeVine/.local/production/releases/20261121-103420/`, with owner-only off-server copies under the local ignored directory of the same release ID. Prior Compose, root environment and nginx configuration were copied off-server before cutover. Prior image `knowledgevine-web:pre-20261121-103420` retains ID `sha256:6b71a5d4266b24f83a78061d0efe4364750ae3f4f4a99cb671ac72e8e8814fed`. Previous public assets remain unchanged at `/root/KnowledgeVine/releases/20261105-220041/web/browser`.

This zero-database change needed no new DB backup/restore. Existing encrypted recovery sets remain in place. No child-photo bytes entered deployment/recovery archives.

For an authorized recovery, first verify that no later release changed Compose. The scoped helper's rollback only accepts the exact candidate Compose hash and uses the saved prior configuration; parsed staging comparison proved that only web selectors differ. Recreate **web only** with `--no-deps --no-build`, retain compatibility assets and verify both sites plus preservation evidence. If a subsequent release has changed Compose, review a web-only selector patch instead of restoring the whole older Compose. Never roll back the API, database, keys, schema, working drafts or newer user activity for this frontend change.

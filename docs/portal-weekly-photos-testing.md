# Weekly photos — implementation and VM testing

27 October 2026 local/VM implementation; updated 28 October. **VM release `weekly-photos-20261027-185420` is verified.** The user subsequently explicitly authorised production deployment, completed as **`20261028-042720`** on 28 October. See [production preservation, checks and recovery](production-weekly-photos-20261028.md). The VM build/deployment below did not access Erebor; the later production release was a separate operation.

## Try it on the VM

1. Open [the VM portal](http://127.0.0.1:8803/portal/login) and use your current VM admin password. If an older installed app shows an update banner, update it first.
2. Open **Photos → Student photo-sharing permissions**. For an enrolled test student, record the school's actual permission separately for private family photos and group photos shared with other families. Include the source of the permission and confirm it was checked. Unknown permission starts disabled; the portal's setup/privacy acknowledgement is not photo consent. Do not invent permission for a real child just to test.
3. Ensure the test teacher is assigned to that student and the test parent is linked to the student. Sign in as the teacher and open **Photos**. Select **One student's family**, choose the student, add a caption if wanted, and select **Take photo** or **Choose from gallery**. Check the thumbnails, audience and Sunday deadline, then confirm the visible children and **Submit for review**.
4. As admin, open **Photos → Review photos**. Inspect every full image, the identified children, caption and audience. Confirm the inspection and **Approve photos**, or add private feedback and **Request changes**. **Withdraw post** immediately blocks future access to a problematic post.
5. As the parent, open **Photos**. Approved photos appear only after their release time. Open a photo, close it with the button or Escape, and try **Download**. The downloaded copy is a processed JPEG; the phone/browser decides whether to open a save/share menu or save to Files.
6. Repeat with **All school families**. The teacher must identify every visible child using their current assignments, and each child needs recorded group-sharing permission. This explicit audience distributes the post to eligible school families, independently of the individual-child gallery.

Approval does not bypass **16:00 South African time on the submission day**. Before 16:00, approved photos wait; after 16:00, approval releases them immediately. Photo review never delays an existing text/checklist daily update. No email or push notification is generated.

## Behaviour and limits

- Five still images per post, an optional 300-character caption, and 15 MiB per incoming image. JPEG, PNG, WebP and HEIC primary stills are supported. Video, GIF/animation, SVG/PDF and corrupt files are rejected. The UI labels the limit as 15 MB.
- Server validation checks bytes and decoded dimensions, capped at 50 megapixels and 12,000 pixels per dimension. A credential-free child process has a hard 20-second timeout; native decoder time/cache/thread limits and a single processing slot bound work. Native HEIC containers may contain auxiliary images; only the primary still is extracted.
- Correct orientation, convert to sRGB JPEG, strip EXIF/GPS/other metadata, create a maximum-2560px download and maximum-640px thumbnail, and delete the incoming original. JPEG processing is intentionally lossy; downloads are not original camera files.
- Uploads are sequential with per-file progress and failure feedback. Same-request retries use stable IDs and compare file hashes; uncertain retries keep the selected file only in memory. Posts use version checks. Submitted/approved bytes cannot be silently replaced; returned drafts can be corrected, or a new post submitted for new approval.
- Operational guards include 100 posts per teacher/week, 25 recorded assets per post, five active files/post, a roughly 1 GiB active-media budget and authenticated per-account upload throttling. No hard container CPU/RAM limits or shared-host changes were introduced.
- Unsubmitted/returned drafts become unavailable 24 hours after original creation, capped by weekly expiry. A pending submitted post can wait for review until its original Sunday deadline; it never rolls into the next week.
- Individual posts contain only the selected child. Group posts use the explicit wider audience and teachers' identified subjects. Staff check actual images: no face recognition or automatic assurance that every visible child was tagged is provided.
- Group recipient student IDs are snapshotted **at approval**. A parent must still have an active ready account and a current link to an eligible enrolled child. A newly enrolled unrelated family does not inherit an older group post. Subject permission revocation or departure blocks further serving; unlinking/deactivation also revokes access. Already saved/displayed copies cannot be recalled.

## Storage, expiry and privacy

PostgreSQL stores four new tables: `photo_posts`, `photo_assets`, `photo_permissions` and append-only `photo_events`. They hold IDs, audience/subject links, captions, review/version timestamps, file dimensions/counts/hashes and cleanup/audit metadata. **Image bytes are not stored in PostgreSQL.** Files use generated UUID directories outside public web assets; paths are derived from IDs rather than original filenames or public links.

VM storage is `/home/anrich/KnowledgeVine/.local/vm/portal/photos`, mounted in the API as `/var/lib/knowledgevine/photos`, in the existing private persistent portal bind. It survives API recreation and is separate from protection keys, public school photos and release artifacts. Production now explicitly sets `Portal:Photos:Path` to that container path backed by `/root/KnowledgeVine/.local/production/portal/photos` in its existing private persistent bind; no VM files/accounts were copied.

Every metadata/thumbnail/full-image/download request checks the caller, current access, exact approved post, release time and expiry. Media responses are authenticated JPEGs with `Cache-Control: private, no-store`, opaque download names and no public static route. Mutations retain CSRF protection; role, permission and transition rules also have database guards. Runtime DELETE privileges are restricted on the new records and audit history cannot be updated/deleted by the runtime role.

The deadline is the **end of Sunday in Africa/Johannesburg**, implemented as exclusive Monday 00:00. For 26 October–1 November 2026, that is 1 November 22:00 UTC / 2 November 00:00 SAST. Access fails exactly at that boundary even if the maintenance worker has not run. An already transferred file cannot be recalled.

The cleanup worker runs at startup and every minute. It deletes due full images/thumbnails, removed/withdrawn media, abandoned drafts and old untracked UUID staging directories. It records successful deletion only after removing files, retries failures and exposes tracked pending cleanup to admin. It processes 100 tracked assets per pass; physical removal may lag access expiry during outages/failures or a backlog. Minimal review/cleanup metadata remains; there is no staff photo archive.

Private media is excluded from Angular offline caches (`dataGroups` remains empty), and media URLs bypass the service worker. Visible-page expiry/logout/account/visibility/offline handling clears private galleries, open viewers and object URLs; stale responses cannot repopulate another account's page. Existing cached application assets remain available.

The database/key/config recovery archive **excludes ephemeral photo bytes**. Do not add indefinite copies of incoming originals, downloads or thumbnails to backup jobs. Any future short-lived media recovery must honour the original deadline. Parent downloads and originals on a teacher's phone are outside server cleanup. Restored metadata cannot extend expiry.

The new immutable notice is `privacy-2026-10-27-v1`, including section 16 on photos. Earlier notice resources and acceptance evidence remain unchanged. No photo permission or new acceptance is fabricated for existing families. Public marketing permission remains separate.

## Verification completed

- **216 backend tests**, including HTTP/PostgreSQL photo cases: roles/CSRF, other-family access, release/expiry boundaries, permissions/revocation, group audience enrolment boundaries, exact review/versioning, duplicate retries, immutable submissions, change requests/withdrawal, draft ageing, actual deletion/retries and image validation/orientation/metadata removal/HEIC/WebP.
- **194 frontend tests**, including composer/reviewer/parent gallery, uncertain retry identity, stale responses, account/visibility changes, expiry timers, viewer/download and route guards. Production build passes without budget warnings.
- **Six previous-VM-to-current PWA upgrade checks** pass, including private-cache exclusion and safe updates. The actual installed VM app updated to show Photos while retaining its signed-in session.
- Local real-browser tests cover individual two-JPEG and group synthetic-HEIC upload, exact-image admin review, approval, separate parent galleries, actual JPEG download, desktop/390px layout and no console errors. Synthetic/room-only pictures and fictional records were used.
- Actual VM nginx/API browser testing covers two JPEG uploads, submission, full-size review, approval, parent access, full viewer/Escape/focus return and a real downloaded JPEG whose SHA-256 matches the private processed file. Parent/teacher 390px layouts have no horizontal overflow and no console errors. A separate network-isolated VM decoder preflight successfully extracted the primary still from a multi-image HEIC container without database credentials.
- VM security verification passes **14 deep links**, **13 unauthorised private endpoints**, **80 browser assets**, redirect/error/revalidation headers and expected HTTP-only policy. Only the VM web container's `/api/` upload limit changed to 16 MiB; existing CSP and camera policy remain enforced.
- All **15 preexisting application-table fingerprints** match after local and VM fixture cleanup. Both guarded fictional fixtures, permissions/posts/audit/files, downloaded test files and temporary credentials were removed. The four photo protection triggers remain enabled.

The NuGet audit reported no vulnerable packages in the current configured sources. This is a point-in-time check, not a guarantee against future disclosures.

**Still requires actual devices:** Safari/iPhone and Android camera/gallery selection, real phone HEIC/orientation examples and download/save behaviour, especially in installed PWAs. Native file capture has a gallery fallback; a desktop viewport test cannot establish device permission/OS behaviour. The VM is an HTTP loopback preview rather than a phone-reachable HTTPS staging address. No live embedded camera stream was added and `Permissions-Policy: camera=()` was not relaxed.

## VM deployment and recovery evidence

Release `weekly-photos-20261027-185420` reuses the VM's existing .NET 10, nginx and PostgreSQL runtime layers. Only KnowledgeVine API/web were stopped/recreated. The tenth additive migration `20261027183138_WeeklyPortalPhotos` adds four tables, five functions and four triggers without rewriting previous records. The resulting dedicated schema has 20 public tables including migration history, 27 functions and 15 triggers.

A KnowledgeVine-only PostgreSQL/key/config backup restored successfully in a network-isolated disposable container before migration and matched all 15 original application tables. Current passwords, original account/student/link/note/acceptance records, protection keys, private settings, environment hashes, ports/mounts, database container/volume and host services were preserved. No real email, bootstrap or password change occurred. No host PostgreSQL, Erebor or GOTR access/change occurred.

Private evidence and recovery artifacts remain under `.local/vm/deployments/weekly-photos-20261027-185420/` on the VM and in the local project; browser/test results are under `.local/weekly-photos-20261027/`. They are ignored by Git and must remain private. Previous API/web images are tagged `knowledgevine-api:vm-before-weekly-photos-20261027-185420` and `knowledgevine-web:vm-before-weekly-photos-20261027-185420`, with previous publish/browser/schema/nginx files retained. Do not blindly reverse the migration after photos/permission history exists: its Down guard rejects that loss. A future rollback should preserve additive metadata or explicitly restore the matched private backup during a controlled outage.

The subsequent separately authorised [production deployment](production-weekly-photos-20261028.md) reviewed both KnowledgeVine-only proxy upload limits, explicit private path, decoder/runtime compatibility, permissions, recovery exclusions and other-client preservation. Only the school vhost received a scoped API upload limit; global/GOTR configuration is unchanged. Future deployments still need explicit approval.

![Actual VM parent gallery with fictional test records and room-only photos](portal-designs/weekly-photos/vm/parent-desktop.png)

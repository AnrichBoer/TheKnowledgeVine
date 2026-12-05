# Weekly student and group photos — design and implementation decisions

27 October 2026 design; updated 28 October. The original discussion was planning only. The user subsequently approved local implementation and **VM deployment**, completed in release `weekly-photos-20261027-185420`, then separately approved **production release `20261028-042720`** on 28 October. See [production checks and recovery](production-weekly-photos-20261028.md). The feature provides teacher camera/gallery uploads, individual-student sharing and group photos for eligible school parents. The user explicitly confirmed expiry at the **end of Sunday for that school week**, in Africa/Johannesburg. This is not a rolling seven-day entitlement. See [the implementation, tests and remaining device checks](portal-weekly-photos-testing.md).

## Confirmed and proposed decisions

| Topic | Status and approach |
| --- | --- |
| Upload source | Requested: teachers can take a picture from their phone or choose existing gallery photos. |
| Individual audience | Requested: a photo linked to an individual student, available to that student's authorised parents. Teacher upload must respect their current student assignments. |
| Group audience | Requested: group photos shared with all school families. The UI must explicitly name this wider audience, rather than infer it from the number of children tagged. |
| Expiry | **Confirmed:** end of Sunday, South African time; access ends at the exclusive next-Monday 00:00 boundary. Photo and thumbnail files are then deleted by the cleanup process. |
| Admin approval | Approved with the implementation: submit photo posts for admin review. Approval covers the exact photo files, caption and audience; changing any of these needs a new review. |
| Release time | Approved with the implementation: use the existing submission-day 16:00 rule for new photo posts. Both approval and the release deadline must be satisfied. Photos are a separate section, so they do not delay a child's text/checklist report. |
| Week selection | Recommended: bind a draft to the current school week when created; never silently extend a late/unapproved post into the following week. Show the actual expiry before submission; reject approval when release would be on/after expiry. |
| Initial limits | Implemented: five still photos/post, optional 300-character caption, 15 MiB/file, 50 megapixels and 12,000px per dimension. JPEG, PNG, WebP and HEIC primary still conversion passed server/local/VM checks. Actual iPhone/Android capture/save remains to verify. No video or animated-image uploads. |
| Downloads | Requested: a per-photo download action, for the same authorised audience and expiry as viewing. A phone's Save/Share/Files behaviour varies; do not promise automatic saving into the camera roll. No bulk ZIP feature initially. |
| Storage | Recommended: private KnowledgeVine-only persistent file storage, outside the website assets/web root, with PostgreSQL metadata rather than image blobs. No paid/external image platform is needed for this small first version. |

## Teacher experience

Add a **Photos** navigation item beside Daily updates. Keep the existing worklist and report editor available. The weekly photo page has a clear **Who is this for?** choice:

- **One student's family:** select a currently assigned, enrolled child. Display a lock and the intended family audience before submission.
- **All school families:** explicit group choice, with a prominent wider-audience notice. This is not a public website post and not an individual photo accidentally made school-wide.

Both modes offer **Take photo** and **Choose from gallery**. Show thumbnails, upload progress/failure per file, remove-before-submit, a short optional caption and the weekly expiry. Proposed draft/review states are Draft, Uploading, Processing, Awaiting review, Changes requested, Approved/awaiting release, Shared and Expired. Publishing is disabled until every selected file is processed successfully. Retrying an upload/submission must not create duplicate posts or assets.

The teacher can remove or replace draft files. Submitted content is frozen until an admin requests changes; returned drafts remain subject to the original 24-hour draft deadline. Approved content is immutable: a replacement needs a new post and review. Staff cannot replace bytes behind an approved photo ID. An admin can withdraw a problem post immediately; existing downloaded copies cannot be recalled.

![Teacher photo-sharing concept](portal-designs/weekly-photos/teacher-concept.png)

## Parent experience

Add **Photos** beside Daily updates. On the parent weekly gallery, show an obvious **Download by Sunday, [date] · 23:59** message, with an explanation that school-hosted photos are removed after Sunday. Existing text/checklist history keeps its current retention rules.

Two clear sections avoid confusing the audiences:

1. **[Child]'s moments:** private photos for the selected linked child; selecting a sibling changes only that private section.
2. **Classroom moments:** approved group photos shared with eligible school families, shown once rather than duplicated for each sibling.

Show thumbnails, optional caption, shared date, full-size view and an individual **Download** action. Parents see only approved/released/unexpired versions. The file download has the same access checks as the thumbnail and full image. There is no parent upload, comments, likes, public link, email attachment or social-sharing integration in this first proposal.

On visible pages, recheck at expiry and clear thumbnails/open viewers/object URLs on expiry, sign-out or loss of access. The server denies new requests at the expiry boundary even if a tab is stale or cleanup has not yet run. An image already displayed in a browser or downloaded to a device cannot be remotely recalled.

![Parent weekly-gallery concept](portal-designs/weekly-photos/parent-concept.png)

## Camera, gallery and image processing

Use the browser/operating system's normal file capture and gallery selection first: a camera-oriented file input for **Take photo**, and an ordinary multiple-image picker for **Choose from gallery**. Native capture support/choices vary; a working gallery fallback is mandatory. This does not require designing a live embedded camera view.

The current portal deliberately denies `getUserMedia` camera use with `Permissions-Policy: camera=()`. Do not broadly relax this policy just to try a camera button. Verify native file capture on Safari, Chrome and the installed PWAs first. A future live camera preview would need an explicitly scoped policy change, HTTPS and user camera permission. The current CSP also needs a narrowly reviewed `blob:` allowance in `img-src` if local/object-URL previews use it; do not add external image origins or weaken script policy.

Before deciding the final accepted-format promise, test real iPhone camera/gallery files, including HEIC/HEIF, Android photos and rotated images. Validate actual bytes, format and decoded dimensions server-side; filename/MIME hints are not sufficient. Use a maintained decoder with processing/time/pixel limits. Convert supported still images to a consistent, useful-resolution downloadable JPEG and create small thumbnails. Correct orientation before stripping EXIF, GPS and unnecessary metadata. Discard the original incoming file after successful conversion. Reject unsupported/corrupt/animated/oversized files clearly without losing the rest of the draft. Do not silently discard an iPhone selection or depend on client-only compression for protection.

Keep a short-lived private staging area. Abandoned/failed uploads need a short cleanup deadline (proposed 24 hours, capped by the week boundary), rather than waiting indefinitely for a submitted post. Offline upload queues and background transfer are outside the first version; a lost connection must not claim success or silently keep child photos in persistent browser storage.

## Private storage and audience checks

Use generated file keys under a dedicated KnowledgeVine photo volume. It must survive API container rebuilds and be separate from GOTR, the public school images, application release directories and authentication keys. PostgreSQL stores post/file identifiers, caption, uploader, student/audience links, review version/decision, timestamps, expiry, storage keys, dimensions/byte counts and cleanup status. Image bytes stay out of PostgreSQL.

Serve thumbnails/full images/downloads only through authenticated API routes that recheck active account, current links/enrolment, approved version, release time, audience and expiry. Opaque UUIDs are helpful identifiers, not an authorisation mechanism. There must be no unauthenticated `/images/` or static-folder route to the new private store. Staff previews require the correct staff access too.

Implemented group audience: snapshot the eligible enrolled students **at approval**, then require the requesting parent to have a current link to an eligible, still-enrolled student. This reaches the intended families while avoiding exposure of an old group post to an unrelated newly enrolled family. Siblings do not duplicate posts. A departed child/deactivated account/unlinked parent loses access immediately. Teacher access remains tied to current assignments or the teacher's own upload workflow; group-photo tooling does not expose unrelated children's private reports or expand roster access.

Return `Cache-Control: private, no-store` for photos and metadata; keep media routes outside the Angular worker asset/data caches. Use CSRF protection for mutations, request/rate/storage/pixel limits and content-safe image conversion. Prevent path traversal, original-filename storage and arbitrary file processing. No unbounded anonymous download endpoints or bearer links that outlive authorisation/expiry.

## Group-photo permissions and review

The existing setup terms/privacy acknowledgement is **not** photo-sharing permission. The implemented admin screen records the school's verified permission separately for private family sharing and for sharing a child in a group photo with other families, with its evidence/source. Unknown permission defaults disabled. This is separate from permission for public marketing photos; no real-child permissions were invented during the build or migration.

Teachers identify children visible in uploaded pictures using their current assignments; group distribution cannot bypass an identified child's sharing restrictions. Submission/approval is blocked where required permission is missing or unknown, and admin checks the actual image and wider audience. Changing a database tag does not remove a child from the pixels; reject, crop outside the portal or replace the photo if necessary. No face recognition or automatic assurance that every child was identified is provided. Admin can withdraw a photo promptly, and a later permission change blocks further serving. The school remains responsible for the underlying permission wording/evidence and for rejecting photos with visitors/unidentified children who cannot be authorised in this workflow.

## Sunday expiry and cleanup

Use Africa/Johannesburg consistently. For the illustrative week **Monday 26 October–Sunday 1 November 2026**, the hard access cutoff is **Monday 2 November at 00:00 SAST**. A Friday upload gets only the remaining days, not seven additional days. A Sunday post approved too late does not roll into Monday's gallery. Any future publication rescheduling must be explicit and separately reviewed.

Separate two guarantees:

- **Exact access expiry:** every metadata, thumbnail, viewer and download request checks `now < expires_at`. New access fails at the boundary independently of the maintenance worker. Start a download only before the deadline; an already transferred copy cannot be recalled.
- **Physical deletion:** a small KnowledgeVine-only cleanup worker processes expired files immediately after the boundary and retries at a short interval. A crashed/offline server cannot promise instantaneous physical removal; catch up on startup, keep access denied, and expose failures to admin/operations. Do not silently call a failed deletion complete.

Delete the processed download, thumbnail, incoming original, staged/draft copies and orphans. Keep minimal cleanup/audit metadata with deleted time/outcome, not a browsable photo archive. Do not retain the image bytes or small preview inside review-history records. Review history may retain the object identity/decision while its referenced media is gone.

Use a staged/idempotent deletion process: mark expired/deletion pending, remove only validated generated file keys under the private school media root, record successful deletion, and retry failures. Test week boundaries and missing files. No broad filesystem or Docker prune operations. Database restore must not make expired photos visible again; apply expiry/catch-up before serving restored media.

Photo bytes must not acquire an indefinite backup life. The existing database/key/config backup does not automatically cover a new media volume; explicitly document that. Recommended first version excludes these ephemeral media files from long-lived recovery archives; database metadata backups do not contain image bytes. If short-lived media recovery copies are desired, they must share the same original expiry and cleanup/restore rules. Do not claim Sunday deletion while retaining indefinite originals/thumbnails/backups. Parent-saved copies and the teacher's own phone originals are outside server cleanup.

## Original build order and current verification

The following order informed the completed local/VM implementation and subsequent separately authorised production release. Detailed test/recovery records are linked above. Real-device native capture/save verification remains pending; future deployments require separate authorisation.

1. Agree photo approval/release timing, school photo permissions/eligible audiences and final upload limits. Verify native camera/gallery/download behaviour and HEIC conversion on both real phone types.
2. Add additive metadata/review/audience/cleanup schema, private persistent volume, bounded processing and authenticated media routes. Preserve all existing text/care/parent-note data. Confirm proxy body limits at both school proxy layers without changing global/GOTR settings.
3. Build teacher composer/progress and exact-version admin preview/approve/request-changes/withdraw workflow. A batch can contain up to five photos, but reviewers must see every image and the audience.
4. Build parent weekly gallery/viewer/download, expiry notices and session/access/rollover handling. Keep the existing report feed and parent-note panel intact.
5. Implement and verify expiry, staging/orphan cleanup, deletion retries/visibility, restart catch-up and backup/restore rules. Verify files and storage are reclaimed, not only hidden from the UI.
6. Test cross-family ID guessing, group enrolment/permission boundaries, inactive/departed/unlinked access, approval/version races, Sunday boundaries, old installed apps, denied camera, failed/retried upload, iPhone HEIC/orientation, Android capture, downloads, media cache exclusion and image/pixel limits. Use fictional/example photos only. Verify existing approval/16:00 and note flows remain unchanged.
7. Local visual review first. VM and production each need separate explicit deployment authorisation and the usual KnowledgeVine-only backup/preservation checks. Update staff/parent instructions and version the privacy notice to describe the actual photo feature before rollout; preserve existing acceptance history without fabricating new consent.

## Design provenance and sources

The teacher and parent concepts are generated proposal images, not implementation screenshots. They use the current logo and fictional-account screenshots as style references; names, dates and classroom images are illustrative. Their admin-review/16:00 workflow was subsequently approved with the build. Actual local/VM screenshots are linked in the testing record. Prompts and built-in image-generation provenance are saved in [the design record](portal-designs/weekly-photos/design-prompts.md).

- [MDN: HTML capture](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Attributes/capture) — native media capture is a mobile/device-dependent file-input capability.
- [MDN: getUserMedia](https://developer.mozilla.org/en-US/docs/Web/API/MediaDevices/getUserMedia) — live camera streaming needs a secure context, permission and an allowing Permissions Policy.
- [MDN: download links](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/a#download) — browser download behaviour and save/open handling vary.
- [OWASP: file upload guidance](https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html) — validate content, bound uploads/processing, generate names, store privately and enforce access.

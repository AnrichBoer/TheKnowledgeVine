# About Us refresh

**Current production status:** included in authorized frontend release `20261017-174427` on Erebor, 17 October 2026. See [the deployment and preservation record](production-frontend-20261017.md). Earlier local/VM-only statements below describe those earlier operations.

Implemented locally and **deployed to the testing VM on 17 October 2026** after explicit authorization. Open [About Us on the VM](http://127.0.0.1:8803/about), or [the local preview](http://localhost:4200/about). Latest VM release: `school-gallery-20261017-152324`, including the two newer school photos. Only the VM web service was replaced; production/Erebor and GOTR were not accessed or changed.

**Latest gallery update, 17 October 2026:** both newer school photos are now deployed to the VM, side by side on desktop and stacked on phones. They replace the earlier single-photo draft, which was superseded before deployment.

## Page and content

- Introduces **Kaylynn**, the headmistress, with the spelling explicitly confirmed by the user.
- Uses the user's replacement portrait (`WhatsApp Image 2026-10-17 at 16.32.14.jpeg`). The earlier photo was not added. The supplied JPEG is unchanged, has no EXIF fields and is about 120 KB; the layout frames it using CSS.
- Keeps the school's cream, forest green, sage and muted gold palette, serif headings and existing navigation. The portrait moves immediately after the introductory heading/text on phones.
- Presents the diploma as a framed excerpt with an enlarged, labelled dialog. The details are taken from the supplied diploma: The College of Modern Montessori; Early Childhood Course (2½–6 years), in the theory and application of the Montessori Method of Education; Highly Commended; awarded in 2017. The course age range describes the qualification, not an enrollment policy.
- The public excerpt is an actual raster extraction from the scan. It was not regenerated, retouched or recreated as a certificate. It preserves the college, name, course and result. Signatures and the certificate number fall outside the extracted region. The original PDF and full-page render remain outside public/tracked assets; there is no link to the original PDF.
- Refreshes the school vision/approach and prepared-environment sections and adds two links to arrange a visit through Contact Us. The latest deployed update uses two actual school photographs in a responsive gallery. No invented employment history, years of experience, endorsements, current accreditation claim or personal quotation was added.
- Updates the About Us route's search description. No API, database, login/session, open-day schedule or unrelated portal behavior changes.

## Assets and implementation

Public assets:

- `knowledevinefront/src/assets/images/kaylynn-headmistress.jpg` — 1200 × 1600, supplied replacement portrait.
- `knowledevinefront/src/assets/images/kaylynn-diploma-excerpt.jpg` — 900 × 945, about 173 KB, extracted from the user-supplied diploma.

For reproducibility, the excerpt uses Poppler's JPEG renderer at a full-page maximum dimension of 1800px, extracting x=205, y=185, width=900, height=945 at JPEG quality 90. The private full-page render was inspected first, then the extracted output was inspected independently before it was added to public assets. Originals are untouched.

The page layout stays in `pages/aboutus/aboutus.*`. The qualification section and its dialog are encapsulated in `about-qualification.*`, keeping the existing component-style budgets. The dialog supports Escape, a 44px close button, focus trapping and focus restoration. Portrait dimensions reserve space; the certificate and environment image load lazily.

## Local verification

- **112 frontend unit tests pass**, including opening the labelled diploma excerpt and closing it without leaving the page.
- Production Angular build passes with **444.50 kB** initial assets and no style/bundle warnings. No dependency or budget changes.
- Desktop (1280px), phone (390px) and the normal in-app preview were visually reviewed. No horizontal overflow; the correct portrait, certificate excerpt and environment image load. The enlarged excerpt fits at both desktop/phone sizes.
- Browser checks verify dialog focus/Tab containment, Escape and button close, focus returning to the preview button, and the visit link opening Contact Us. No contact message or email was sent.
- The browser viewport was restored and the local About Us page was left open. During local implementation no VM/Erebor/GOTR connection or change occurred; the subsequently authorized VM deployment is recorded below. Application data, credentials and unrelated work were preserved.

Screenshots are desktop-browser responsive previews, not native iPhone/Android results:

- [Desktop introduction](website-designs/about-refresh/about-desktop.jpg)
- [Full desktop page](website-designs/about-refresh/about-full-desktop.jpg)
- [Desktop diploma viewer](website-designs/about-refresh/diploma-desktop.jpg)
- [Phone introduction](website-designs/about-refresh/about-phone.jpg)
- [Full phone page](website-designs/about-refresh/about-full-phone.jpg)
- [Phone diploma viewer](website-designs/about-refresh/diploma-phone.jpg)


## Authorized VM deployment

Release `about-us-20261017-145017` was deployed on 17 October 2026. Built from the existing VM web image to retain its nginx runtime, validated nginx, and recreated **only `web`** with `--no-deps --no-build`. The API/database containers were not stopped/recreated. There was no migration, admin bootstrap, credential change, contact-message submission or email.

All **62 frontend files** match the production build byte for byte through VM port 8083 and laptop port 8803, including the exact replacement portrait and diploma excerpt with image/jpeg responses. Six deep links, database readiness, private API 401/no-store and worker scope/manifest headers pass. The full source PDF and earlier portrait are absent from the deployed artifact.

Before/after fingerprints match for all eleven application/history tables, migration history, authentication keys, application/private configuration, original Docker/Compose/nginx files and host service identities. Existing records/passwords and the API/database containers are unchanged. Production/Erebor and GOTR were not accessed.

VM browser checks confirmed the portrait/excerpt load, no horizontal overflow at the normal preview width, diploma dialog labelling, Tab focus containment, Escape close with focus restoration, and the visit link reaching Contact Us. The VM About Us tab was left open. Local 1280px/390px responsive checks remain recorded above; these are not native-device tests.

Rollback assets remain in `.local/vm/deployments/about-us-20261017-145017/previous-browser`; the previous image is tagged `knowledgevine-web:vm-before-about-us-20261017-145017`. Private verification evidence is retained in that release directory.

- [VM About Us screenshot](website-designs/about-refresh/vm-about.jpg)
- [VM diploma preview](website-designs/about-refresh/vm-diploma.jpg)


## Initial classroom-photo draft — superseded before deployment

Replaced the environment image on About Us with the first of the user's two supplied school photos, showing low learning shelves, materials and child-sized wooden furniture. The selected image is copied unchanged to `src/assets/images/knowledge-vine-classroom.jpg` (1080 × 1080, about 118 KiB, no EXIF fields). The other supplied photo was not added. Existing legacy assets remain available to other pages.

The section keeps its 4:3 frame, rounded corners and lazy loading. CSS positions the image at 50%/60% to keep the learning materials and furniture visible. Natural dimensions and descriptive alternative text are updated. No page copy, interactive behavior or API/schema change was needed.

Production build passes without warnings (444.50 kB initial assets), and the built photo matches the supplied original byte for byte. Desktop 1280px and phone 390px checks confirmed the correct image loads, the crop works and there is no horizontal overflow. No additional unit tests were added or repeated for this image/CSS-only change.

The single-photo draft was not deployed. The user replaced it with two newer photos and authorized deploying the resulting gallery, recorded below. No database/account, credential or email operation was needed.

- [Desktop classroom section](website-designs/about-refresh/classroom-desktop.jpg)
- [Phone classroom section](website-designs/about-refresh/classroom-phone.jpg)


## Two-photo school gallery — authorized VM deployment

The user superseded the earlier photo choices with two newer images and authorized VM deployment. Release `school-gallery-20261017-152324` now shows the room/world-map photograph and the learning-shelves photograph below the environment introduction. Desktop displays them side by side; phones stack them. Both keep their complete native 4:3 composition, descriptive alt text, dimensions and lazy loading.

- `knowledge-vine-classroom.jpg`: room/world-map view, 1280 × 960, 123,077 bytes.
- `knowledge-vine-learning-shelves.jpg`: learning materials/shelves, 1280 × 960, 169,444 bytes.

Both JPEGs are copied unchanged from the latest attachments, with zero EXIF fields. The previous single-photo draft was overwritten before its first deployment. The user's original Downloads files remain untouched.

Production build passes without warnings (444.50 kB initial assets). Local desktop 1280px and phone 390px browser checks confirmed both photos load, retain their full composition and align/stack without overflow. VM browser checks verified the same gallery and both natural image dimensions. This static image/layout update did not require new or repeated unit tests; the underlying About Us feature previously passed 112 tests.

Only the VM web service was recreated, retaining the existing nginx runtime, original Compose/Docker/nginx settings and rollback assets/image. All **64 frontend files** match through VM port 8083 and laptop port 8803; both photos return image/jpeg. Six deep links, database readiness, anonymous 401/no-store and PWA headers pass. API/database containers, all existing records, migrations, keys, configuration and host service identities match their baseline. No migration, bootstrap, account/password change, real email, production/Erebor or GOTR access/change occurred.

Rollback assets/evidence remain under `.local/vm/deployments/school-gallery-20261017-152324/`; the previous image is tagged `knowledgevine-web:vm-before-school-gallery-20261017-152324`. The VM gallery tab was left open and the browser viewport was restored.

- [Latest desktop gallery](website-designs/about-refresh/gallery-desktop.jpg)
- [Latest phone gallery](website-designs/about-refresh/gallery-phone.jpg)
- [Deployed VM gallery](website-designs/about-refresh/gallery-vm.jpg)

# Homepage photos

Updated on 17 October 2026 using the photographs supplied by the school. Deployed to the testing VM, then to production after separate explicit authorization in release `20261017-174427`. See [the production record](production-frontend-20261017.md).

| Homepage category | Supplied file | Website asset |
| --- | --- | --- |
| Independence | `independance.jpeg` | `assets/images/home-independence.jpg` |
| Respect | `respect.jpeg` | `assets/images/home-respect.jpg` |
| Hands-On Learning | `handson.jpeg` | `assets/images/home-hands-on.jpg` |
| Child-Led Exploration | `explore.jpeg` | `assets/images/home-exploration.jpg` |
| Top banner | `4c35b58d-4be4-440a-a93b-8402b6d0ca97.jpeg` | `assets/images/home-hero.jpg` |
| Why Knowledge Vine | `9b9906ae-1b73-4ecf-be01-8042ea5638e8.jpeg` | `assets/images/home-practical-life.jpg` |

The original JPEG bytes are preserved. Square photo panels show more of the portrait photographs; Respect uses a slightly higher crop to retain both faces and the shared activity. Updated intrinsic dimensions and descriptive alt text; retained lazy loading and asynchronous decoding.

Validation: production build passes (444.50 kB initial bundle); all four files match their originals in source, build output and the local HTTP preview. Desktop 1280 × 900 and phone 390 × 844 browser checks confirm correct category mapping, loaded images, visible subjects/activities and no horizontal overflow. Screenshots are in `website-designs/home-photos/`.

The top banner uses the school's edited original. The lower practical-life photograph is a real image element with descriptive alt text, square framing and a lower crop to keep the child's face, hands and banana preparation visible. It is capped at 520px on desktop and stacks beneath the school benefits on phones. Original JPEG bytes are preserved for both files.

Local preview: <http://localhost:4200/home>. VM preview: <http://127.0.0.1:8803/home>.

VM release `home-photos-20261017-173353` includes all six new homepage photos. The production build passes without warnings (444.50 kB initial assets). All 70 files match through VM port 8083 and laptop port 8803; six deep links, database readiness, private 401/no-store and PWA MIME/scope/revalidation checks pass. Desktop and 390px phone reviews confirm loaded images and no horizontal overflow. Screenshots, including the deployed VM views, are in `website-designs/home-photos/`.

Recreated only `web`, building from the existing VM nginx image without changing runtime or configuration. API/database containers, all eleven existing table fingerprints, migrations, authentication keys, application/private settings, Compose/Docker/nginx files and host service identities match the baseline. No migration, bootstrap, credential change, email, production/Erebor or GOTR operation occurred.

Rollback image: `knowledgevine-web:vm-before-home-photos-20261017-173353`. Previous browser assets and private verification evidence remain under `.local/vm/deployments/home-photos-20261017-173353/` on the VM.


## Lower homepage photo — 2 November 2026

Replaced the lower Why Knowledge Vine photo with the supplied classroom photo of a child exploring a book about the planets. The original 1200×1600 JPEG bytes are preserved at `src/assets/images/home-discovery.jpg`, with updated descriptive alt text. A new asset name avoids stale cached copies of the previous photo; the existing square frame now aligns to the top so the child's face and book stay visible. Original source assets remain available.

Production build and original-to-built-file hash check pass. The actual local browser layout was visually checked; no new tests were needed for this asset-only update. Following explicit approval, this and the Open Day retirement were deployed to Erebor in frontend release `20261102-131859` at 15:36 SAST. Live photo bytes/crop and security/PWA checks pass; only the web container was recreated. API/database, GOTR and shared services were preserved; the VM was not changed. See [production evidence and recovery](production-frontend-20261102.md).

![Updated lower homepage section](portal-designs/homepage/discovery-photo-20261102.png)

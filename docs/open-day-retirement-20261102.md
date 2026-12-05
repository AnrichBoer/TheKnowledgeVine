# Open Day promotion retired — 2 November 2026

Removed the expired 31 October campaign from the active frontend: the application no longer imports/starts its popup service, the public banner and its styles are removed, and the contact page no longer prefills or promotes the event. Old `/contact?enquiry=open-day` links still show the normal contact form. Removal does not depend on a visitor's device clock. Existing event source/artwork is retained for reference but is no longer imported by the running website; event text is absent from the production HTML/JS/CSS bundle.

The 10 affected application/contact tests and production frontend build pass. Local browser checks confirm no banner/dialog and an empty normal contact form for the old enquiry URL. No message was sent. Public navigation and Parent Portal navigation remain available.

Preview: [local homepage](http://localhost:4200/home).

![Homepage without the event promotion](portal-designs/open-day-retired/home-20261102.png)

After the user's explicit go-ahead, this change and the new lower homepage photo were deployed to Erebor in frontend release `20261102-131859` on 2 November at 15:36 SAST. Live browser and HTTP checks pass. Only the web container was recreated; API/database, GOTR and shared services were preserved. See [deployment and recovery evidence](production-frontend-20261102.md). The VM was not changed. Ignored before-edit copies and verification logs are in `.local/open-day-retirement-20261102/`.

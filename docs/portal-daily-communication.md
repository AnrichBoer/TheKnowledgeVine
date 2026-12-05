# Daily communication checklist — local review, 19 October 2026

The user initially authorized implementing the school's paper form **locally only**. After visual review, a separate production deployment was authorized and completed on 19 October: see [release `20261019-104724`](production-portal-20261019.md). The earlier four-improvement VM release remains unchanged; the VM was not accessed for this update. Sections below document the original local implementation and validation.

## Teacher workflow

Open [the local teacher view](http://localhost:4200/portal/teacher), choose the student and continue/write their update. The existing student heading and school-date selector are reused; there are no duplicate name/date fields.

- **Potty / nappy:** independent Dry, Wet, BM (bowel movement) and Potty / toilet checkboxes; changes/visits count; optional short notes.
- **Food:** Breakfast, Snack and Lunch each offer All, Some or Little / none. These are radio choices, so two conflicting answers cannot be selected for one meal. Not recorded clears a meal's answer.
- **Mood:** Happy, Calm, Tired, Upset and Other checkboxes. Several moods may apply across a day. Other reveals a short description field; unchecking it clears that text.
- **Nap:** Not recorded, No nap or Slept. Slept reveals start/end times in South African time. Switching away from Slept clears the hidden times.
- **Teacher's notes:** a separate optional written area remains below the checklist, with the existing 2,000-character cap. Potty notes allow 300 characters; Other mood allows 120. Changes/visits accepts whole numbers from 0 to 99, including an explicitly recorded zero.

The working defaults are deliberately optional: a fresh update has no observations checked, no count and no invented meal/nap answers. Teachers may submit checklist details without writing a paragraph, or use written notes alone. Sharing an entirely empty update is rejected. Drafts may be incomplete. Nap times are optional, but if either is entered both must be completed before sharing; the end must follow the start on the same school day. A draft can hold a start time while the child is still asleep.

Save draft, Share with parents and Save correction persist the **whole update** together. All assigned teachers continue the same student/date record. The version check covers written text and all care fields, so a stale checkbox edit cannot silently overwrite another teacher's work. Conflict comparison displays the latest observations as well as the latest text; choosing a version applies to both.

Unsaved notes and selections remain in tab memory through same-account reauthentication, including a checkbox-only update. They are not stored in browser storage or a private offline cache. Leaving/reloading protects unsaved changes. If assignment access is lost during recovery, only that teacher's previously entered copy is shown read-only; saving is blocked. Closing/reloading a tab loses its unsaved copy.

## Parent view

[The local parent view](http://localhost:4200/portal/parent) presents Potty / nappy, Food, Mood and Nap as four readable cards, followed by Teacher's notes where provided. It includes counts, short notes, Other mood and recorded nap times, and shows unfilled sections as Not recorded. Earlier written-only updates retain their text without invented care observations.

Everything remains part of one private update. The complete record stays hidden until its existing `release_at` timestamp, including direct-note requests. The submission-day 16:00 SAST rule, immediate late submissions/corrections after release, current-year/enrollment/family access and 30-minute idle timeout remain unchanged. Checkboxes do not send emails or push notifications.

## Local sample for visual review

The API runs at `127.0.0.1:5222` and Angular at `localhost:4200`, using only the local `knowledgevine_local` database. Both preview tabs are left signed in to a clearly fictional **Jamie Preview** Teacher/Parent account, linked only to **Avery Preview**. There are two examples: today's editable draft and a historical released update for the parent layout. The historical example is seeded locally with a transaction-scoped trigger adjustment; normal application release logic and the system clock are unchanged.

This fixture is intentionally retained for the user's review. Its credentials/IDs, a readable `preview-login.txt` and guarded seed/cleanup helper are private under `.local/daily-care-20261019/`; credentials are not in this document or Git. The original admin and its password are unchanged. This dual-role demo is not a change to public registration or the normal admin invitation flow. Refresh/sign-in is still required after the normal inactivity timeout.

## Database and compatibility

Migration `20261019085712_DailyCommunicationDetails` is applied only to local `knowledgevine_local`. It adds eleven nullable/empty-default care columns to `daily_updates`, with database constraints for valid choices, counts, text lengths and nap times. It adjusts the nonempty-share check to accept genuine observations or written notes. Existing note text, versions, authorship, timestamps and release times are not rewritten. There are still twelve public tables, sixteen functions and six triggers; the local migration count is now five. Earlier released migrations/resources are unchanged. The exported guarded schema SQL includes the fifth migration.

The teacher and parent note JSON includes a nested `care` object. Old text-only teacher requests that omit it preserve existing care details. An explicit empty `care` object clears the observations subject to the nonempty-share rule. Reverse migration refuses to silently drop recorded care data.

## Verification

- 156 PostgreSQL-backed backend checks pass with none skipped: full detail/text persistence through host restart, draft/release/direct-note privacy, checklist-only sharing, older-client preservation, invalid/null choices, partial nap drafts, shared-teacher corrections/version conflicts and direct database constraints.
- 130 frontend checks and all 5 production-worker checks pass. The production build stays within its budgets. Private API responses still bypass the worker.
- Real local-browser checks verify the meal/mood/nap controls, conditional fields, saving/reloading the whole update, parent read-only cards, and 1280px/390px layouts without horizontal overflow. The local preview and images use only fictional records.
- Original local rows and keys are fingerprinted separately from the retained fixture. The VM, Erebor, GOTR and host PostgreSQL settings are untouched. The test runner uses polling file watchers to avoid consuming the host's inotify instance quota; host limits were not changed.

Update the staff training guide for these controls before wider staff onboarding; its existing PDF still describes the earlier text-note workflow. Production deployment is complete under the user's later authorization. VM deployment still needs a separate go-ahead.

## Screenshots

![Teacher checklist on desktop](portal-designs/daily-communication/teacher-desktop-local.jpg)

![Parent daily report on desktop](portal-designs/daily-communication/parent-desktop-local.jpg)

[Teacher on a phone](portal-designs/daily-communication/teacher-phone-local.jpg) · [Parent on a phone](portal-designs/daily-communication/parent-phone-local.jpg)

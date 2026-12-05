# Admin review of daily updates — proposal, 20 October 2026

Status: **approved, implemented and deployed to production, 20 October 2026**. Erebor release **`20261020-113815`** includes admin approval and the weekly reminder. See [implementation/testing](portal-admin-approval-testing.md) and [production/recovery evidence](production-admin-approval-20261020.md). The VM was not accessed. The proposal below remains the design record; the mockup is not an implementation screenshot.

## Recommended workflow

1. Teachers complete the same care checklist and written notes, save drafts and use **Submit for review** instead of Share with parents. One shared update per student/date and multiple-teacher editing remain.
2. Admin **Daily notes** highlights **Awaiting review**. Keep Not started and Draft states; add Changes requested, Approved / awaiting 16:00 and Released. An approved update whose correction is pending must show both that the previous version is released and that a correction needs review. Released continues to mean available, not read by a parent.
3. **Review update** opens the complete submitted checklist and teacher's note, with student/date, submitting teacher, submission time, review status and release explanation. The admin can **Approve update** or **Request changes**. A short private message is required when requesting changes; teachers see it in their portal, parents do not. Admins review individual updates; bulk approval and direct admin rewriting are outside this proposed first version.
4. The teacher corrects a returned update and resubmits. Requests for changes do not discard content. Submitted content remains fixed for that review; further saved changes create a new revision, so an older open admin screen cannot approve altered content silently.
5. Parents receive only approved content when the timing rule permits. There is no automatic approval at 16:00, deadline bypass or release of an unapproved update. A parent should see a neutral no-update state while the first update is pending; staff feedback/statuses are private.

## Release timing

Both conditions must hold: **the relevant version has admin approval AND its earliest release time has arrived**.

For a first publication, retain the original rule's earliest release time: **16:00 SAST on the submission day**, including backdated notes. Approval never moves that original deadline to the following day merely because the review was late. Release is the later of approval time and the existing deadline.

| Example | Parent availability |
| --- | --- |
| Submitted at 13:00, approved at 15:00 | 16:00 that day |
| Submitted at 13:00, approved at 16:20 | Immediately at 16:20 |
| Submitted after 16:00 | Once approved |
| Submitted yesterday, first approved this morning | Immediately after approval; yesterday's earliest release time has passed |
| Never approved or changes requested | Hidden, including after 16:00 |

All decisions use Africa/Johannesburg/server time. A background job is not required merely to reach 16:00; the parent API can enforce approval plus the timestamp, as it currently enforces time. Existing refresh/foreground checks can update the displayed state.

## Proposed correction policy

- **Before first release:** a saved teacher change invalidates the pending publication's approval and holds the update for a fresh submission/review. Even if the old deadline passes, a changed, unapproved first update must not slip through. Unsaved keystrokes cannot change server publication state.
- **After release:** retain the last approved, released snapshot for parents. Save/submit corrections as a separate candidate revision; parents cannot see any of its changed care fields or text until approved. An approved correction is available immediately, preserving the previously released update's timing rather than scheduling it for another 16:00.
- A request for changes to a correction leaves the previous parent-visible version intact. Record subsequent approval/editor metadata accurately; do not attribute an unpublished teacher edit to the visible version.
- This intentionally replaces the current rule that corrections to released notes appear immediately without review. It is a proposed change awaiting agreement.

## Implementation approach

The existing daily_updates row currently contains the editable care fields/text, draft/shared status, submission/release times and concurrency version. Merely adding an Approved boolean would allow later edits to overwrite approved content. Add immutable submitted/approved revision snapshots and review records instead.

- Keep one student/date daily-update identity and its editable working content. Add a revision table containing a full snapshot of all care fields plus teacher's notes, version, submitting teacher and submitted timestamp. Associate approval/change-request decisions with that exact revision, reviewer, timestamp and private feedback. Retain history and original authorship.
- Track the latest candidate and eligible approved publication explicitly. Parent queries return the released approved snapshot, never current working fields. All existing parent enrollment/link/current-year checks remain mandatory on list/detail/helper paths.
- Add ready-active-admin-only review/detail/approve/request-change endpoints using existing authentication, CSRF and private no-store responses. Teachers cannot approve through their teacher role. Recheck role/student access and exact revision/version inside the review transaction. Stale reviews return a conflict and require reloading the changed submission.
- Update teacher labels, feedback/resubmission controls, confirmation copy, draft/conflict recovery and pending-correction states. Update the admin overview's filters/counts and drill-in review screen. Keep review messages/history out of parent payloads and offline storage. Weekly reminders remain a separate feature.
- Review/save concurrency and the 16:00 boundary must be tested together, including two teachers editing and two admins reviewing. Approval applies to the reviewed content, not whatever happens to be newest at click time.

## Existing live records and rollout

Proposed transition: retain already released notes exactly as visible history, marking their baseline as a **legacy publication** rather than inventing an admin approval/person/time. Existing submitted but unreleased updates require review; existing drafts stay drafts. The next correction to a legacy publication requires approval under the new rules. Finalize this transition before coding the migration.

Implement locally first, with tests for approval/return/resubmit, every checklist field, stale versions, pre-release changes, released corrections, role/privacy/access rules, midnight/backdating and the exact 16:00 boundary. Migration preservation and parent-visible snapshots need explicit coverage. Update the teacher/admin testing instructions and staff guide. VM and production deployment each require the user's separate go-ahead and the normal scoped backup/preservation checks. Do not change GOTR/shared services or copy development fixtures into either server.

## Design concept

This image is a generated proposal, not a screenshot of built functionality. All names, reports, counts and times are fictional; examples do not represent a live classroom. Left: filtered review queue within the existing admin dashboard, retaining the weekly reminder. Right: one full read-only report with approval timing, feedback and individual review actions. Not-started/draft and other statuses remain available through the filters; the image highlights the review states.

![Admin daily overview and review screen concept](portal-designs/admin-note-approval/admin-review-concept.png)

Generated with the built-in image tool using the existing fictional admin/teacher screenshots as visual references. The original generated file is retained; the project copy is in docs/portal-designs/admin-note-approval/. The exact prompt and reference paths are saved alongside it in [design-prompt.md](portal-designs/admin-note-approval/design-prompt.md).

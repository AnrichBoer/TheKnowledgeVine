# Parent-to-teacher notes: proposal

Prepared 22 October 2026 as a design proposal; subsequently **approved for local implementation and testing-VM deployment**. The feature is implemented locally and deployed to VM release `parent-notes-20261022-150807`. The original design below is retained for context; [the implementation and testing record](portal-parent-notes-testing.md) describes the actual behaviour, including the next-weekday rule and holiday limitation. The user subsequently authorised production deployment after passing tests; Erebor release `20261022-201039` is verified. See [the production record](production-parent-notes-20261022.md).

## Parent experience

Add **Note to the teacher** beside the existing child selector. The selected enrolled child is preselected; parents with several linked children can choose which child the note concerns. The existing weekly reminder and daily-update feed remain available.

The form contains the child, an explicit **For Friday, 23 October** target-date label, one plain-text message of up to **500 characters**, and **Send note**. The date comes from the school-time rules on the server. No extra child-name field or parent-name field is necessary; the signed-in account supplies the sender.

Show a brief help line: “For urgent matters, please phone the school.” This next-day workflow suits reminders such as sending a hat or jersey home.

After sending, show the unchanged message, child, target date and submission timestamp. Before its target day, the status is **Scheduled**; when due, it is **Awaiting review**. Following an explicit staff action, show **Reviewed by [teacher]** and the review timestamp. Reviewed means acknowledged, not that the requested task has been completed.

Allow the sender to cancel an unreviewed note, with confirmation and a retained cancellation record. Keep sent messages immutable: if the wording needs changing, cancel and send a new note. If a teacher already reviewed it, a follow-up is a new note. A cancel/review race must return the current state rather than hide an acknowledgement.

![Parent compose and status concepts](portal-designs/parent-to-teacher-notes/parent-concept.png)

## Teacher experience

Add a **Notes from parents** panel above the current student worklist. Its outstanding count and cards show due, unreviewed notes for currently assigned, enrolled students. Each card identifies the child and sending parent, displays the original message and submission time, and offers **Mark reviewed**.

One teacher's explicit acknowledgement records their account and the server timestamp, removes the item from every assigned teacher's outstanding queue, and updates the sender's status. Simply opening the dashboard does not mark notes reviewed. Concurrent acknowledgements are safe and preserve the first acknowledgement. A **View reviewed notes** link provides history.

Unreviewed notes carry forward instead of disappearing at midnight. Older items retain the original target date and show that they are overdue. Removing one teacher's assignment does not remove the note for other assigned teachers. Newly assigned teachers inherit the student's outstanding queue. The panel follows today's school date, independently of the date selected for writing a historical daily update, so a teacher cannot accidentally hide a current parent message by changing that selector. A scheduled note can enter the queue on the next dashboard load/refresh; an already-open page should recheck at school-day rollover.

The desktop picture shows Friday, 23 October 2026 and fictional example families. On phones, the cards stack above the student list and buttons remain easy to tap.

![Teacher next-day dashboard concept](portal-designs/parent-to-teacher-notes/teacher-concept.png)

## Delivery dates and scope to settle

- **Recommended default:** the next weekday in `Africa/Johannesburg`, from the submission date. A Thursday note is for Friday; Friday/weekend submissions are for Monday. Show the exact target date before sending, rather than just “tomorrow”.
- **School holidays/public holidays:** the current app has no school-calendar feature. A next-weekday calculation does not automatically know closure dates. Agree whether to accept this simple first-version rule, add a parent-selectable later date, or maintain closure dates before promising “next school day”. The pictures illustrate a normal Thursday-to-Friday handover only.
- A due note becomes available to assigned teachers from the start of its target day. This is dashboard availability, with no promise of an email, phone notification or real-time delivery.
- Parent notes do not wait for admin approval or 16:00. The existing teacher-to-parent report review and release rules continue separately.
- Recommend a read-only admin overview of due/overdue/reviewed notes for oversight. An admin review action can be added if explicitly desired; the first proposal leaves acknowledgement with assigned teachers.
- No replies, chat threads, attachments, photos, recurring reminders or external notifications in the proposed first version.

## Access and records

The server must permit a parent to submit only for their own currently linked, enrolled child. The sender can view their own messages; another parent linked to the same child does not automatically receive the sender's private messages. Only the child's currently assigned teachers and authorised admins can view staff-side messages. Deactivated accounts and removed assignments lose access through the same existing checks; student departure ends parent access immediately. Historical records remain available to authorised administration under the school's retention policy.

Recommend matching the current parent-history boundary: the sender sees their own current-year records while their child remains enrolled and linked. Retain messages, timestamps, cancellations and review attribution according to the agreed purpose-based retention policy; do not introduce an automatic deletion schedule by this change. Update the privacy notice's description of collected information to cover parent-authored messages before releasing the feature.

## Implementation outline after approval

1. Add an additive PostgreSQL migration for a student-linked `parent_notes` table. Proposed fields: `id`, `student_id`, `parent_user_id`, `message`, `target_date`, `sent_at`, nullable `reviewed_by_user_id`/`reviewed_at`, nullable `cancelled_at`, and a concurrency version. Enforce message limits, paired review fields and mutually exclusive cancellation/review. Keep author identity and message immutable. Retain child/account history through restricted foreign-key deletion. Reuse one request identifier on retries to prevent duplicate sends.
2. Add parent create/history/cancel endpoints and assigned-teacher due/history/review endpoints, plus a read-only admin overview. Use the existing authenticated sessions, role and relationship checks, CSRF protection, request limits and no-store responses. Calculate dates and timestamps on the server. Serialize review/cancel operations and recheck access at the write, including assignment changes while a form was open.
3. Add the parent form/status list, teacher panel and compact admin oversight list. Use accessible labels, keyboard/focus handling, plain-text rendering and mobile layouts. Keep private notes out of service-worker caches and persistent browser storage. On failure, preserve the typed message only in the current signed-in tab for retry; never claim it was sent until the server confirms.
4. Verify the complete flow with fictional accounts in isolation: Thursday/Friday/weekend date calculations, target-day visibility, overdue carry-forward, review attribution, two assigned teachers, duplicate requests, simultaneous review/cancel, current-year boundaries, role/child access rejection, departure/deactivation, and parent/teacher phone-width layouts. Verify the existing report approval/16:00 workflow still behaves correctly.
5. Review locally, then deploy to the VM or Erebor only when separately authorised. Preserve existing school records and all unrelated client systems.

## Picture provenance

Both pictures are static mockups generated with the built-in image-generation tool in reference-edit mode, using existing local portal screenshots and the actual school logo. They are not running application screens or evidence that the feature is built. All people, messages and statuses shown are fictional examples. The saved [design prompts](portal-designs/parent-to-teacher-notes/design-prompts.md) record the references and generation instructions.

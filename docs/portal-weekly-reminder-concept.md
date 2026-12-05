# Weekly parent reminder — design proposal, 20 October 2026

Status: **approved, implemented and deployed to production, 20 October 2026**. The user first requested these images before coding, then approved local implementation. See [the implementation/testing guide](portal-weekly-reminder-testing.md). The user later authorized production deployment; see [the release record](production-weekly-reminder-20261020.md). The images below retain the original design proposal.

## Requested behaviour

The admin can load a reminder of the week from their dashboard. All parents see it neatly on their dashboards for that week, until Sunday evening. The reminder shows when it was set.

## Approved first version

- One active school-wide reminder for the current week, with a short title and message.
- An admin dashboard card above the daily-note totals. Its normal view is compact, with Add/Edit controls; editing expands a title/message form and parent preview. The admin can publish, save edits or remove the reminder early.
- A parent card above the child selector and daily-note feed. Parents with multiple children see the school-wide reminder once; it is also visible to a signed-in parent awaiting their child link.
- Publishing makes the reminder visible immediately. The daily-note 16:00 release rule remains separate.
- The card displays the week range and original **Posted** date/time. Edits retain that original timestamp and additionally show **Updated** date/time.
- Week: Monday through Sunday in **Africa/Johannesburg**. The approved cutoff is the end of Sunday, **23:59 SAST** in the interface; expiry is enforced at the following Monday 00:00.
- Expiry removes the reminder from parent views, including a dashboard already open. An old reminder is not automatically carried into the next week. Preserve the record rather than deleting its history merely because its display week ended.
- Use the existing cream, forest-green, sage and muted-gold visual style. The reminder is a normal dashboard card, with a small bell accent and clear contrast.

This is a portal display feature. Email/push delivery, attachments, child-specific audiences, replies and read receipts are outside this first version. A fictional example reminder is published locally for review and was not copied to production. The feature is now live on Erebor; the VM remains unchanged.

## Mockup examples

All names and reminder content are fictional design examples. The sample week is 19–25 October 2026, with an example posted time of 20 October 2026 at 08:15 SAST. The admin image demonstrates the expanded editor; the parent image demonstrates desktop and phone placement.

Proposed example title: **Sun hats & water bottles**.

Proposed example message: “Please pack a labelled sun hat and water bottle every day. Thank you for helping us keep our little explorers comfortable.”

Built-in image generation is used for the concepts, referencing the existing fictional admin/parent screenshots. The image briefs specify: (1) the familiar admin Daily notes screen with a new weekly-reminder title/message editor, week/expiry metadata, save/remove controls and matching parent preview above the existing note totals; (2) the familiar parent dashboard on desktop and phone, with the same reminder above the child selector, original Posted timestamp, week range and expiry, keeping the existing daily-report feed underneath. These are proposals rather than screenshots of implemented functionality.

![Admin dashboard reminder editor concept](portal-designs/weekly-reminder/admin-concept.png)

![Parent reminder on desktop and phone](portal-designs/weekly-reminder/parent-concept.png)

## Image-generation prompt briefs

**Admin prompt:** High-fidelity flat desktop UI concept matching the existing admin screenshot and authentic brand. Keep the utility bar, logo masthead, Daily notes/Students/Accounts navigation, school date and existing staff-monitoring totals/table. Add a full-width Reminder of the week module above the totals, shown in expanded edit mode with an Active pill. Use two columns: title/message fields, fixed current-week/expiry information, original Posted timestamp and Save changes/Cancel/Remove actions on the left; the matching parent card preview on the right. Use the exact sample title/message, 19–25 October 2026 week, Posted 20 October 2026 at 08:15 SAST and Sunday 25 October 23:59 SAST expiry. Match cream, forest green, sage, muted gold and serif/sans-serif hierarchy; keep text crisp and names fictional. No new feature controls beyond this simple reminder.

**Parent prompt:** High-fidelity concept sheet with the existing branded parent dashboard on desktop and the same layout stacked naturally in a front-facing phone. Keep Growing, together, the child selector and the existing daily-report context. Place a calm sage/ivory weekly card above the child selector, with a fine gold border/bell, week range, exact same sample title/message, original Posted timestamp and Sunday expiry copy. Use fictional Sarah/Ava Jacobs and the sample week/time above. Keep the reminder readable, central and undismissed throughout the week, without adding notification, read-receipt or reply features. Use the existing cream/green/gold typography and visual style. The phone is a design demonstration, not evidence of device testing.

Both images were generated with the built-in image tool, visually reviewed and copied into `docs/portal-designs/weekly-reminder/`. The original generated files were retained.

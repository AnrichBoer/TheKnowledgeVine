# Parent-to-teacher note design prompts

Prepared 22 October 2026. Built-in image generation, reference-edit mode. These are proposed UI pictures with fictional data; no application change.

## Parent concept

References:
- `docs/portal-designs/weekly-reminder/local/parent-phone.png`
- `knowledevinefront/src/assets/images/knowledge-vine-brand.webp`

Output: `parent-concept.png`.

Edit the supplied Knowledge Vine parent-portal screenshot into a polished, high-fidelity UI concept board for a small new feature: a parent sends a short reminder for their child's teachers to review the following day. The second reference is the actual school logo. Use the existing screenshot as the visual source, redesign only the content necessary to demonstrate the feature, preserve the actual logo faithfully. This is a concept, with fictional names and dates, not a real account screenshot.

Create ONE landscape 1536x1024-style image showing TWO large readable mobile web-app viewports side by side, straight-on, no perspective, no photographic device shells. Warm off-white presentation background. Small presentation heading at top: "A little note from home". Under it: "Parent view — proposed design". Each phone-width viewport is cream #fbfaf3 with forest green #005b3f, pale sage panels #edf3e5, subtle muted-gold #b49645 borders, Cormorant-style serif headings and clean Montserrat-style UI text. Use the real horizontal Knowledge Vine Montessori vine-and-open-book logo, sized neatly, not gigantic, with a simple "Sign out" control. Restrained, friendly and legible; no illustrations or child photos. Screens should have crisp text, generous spacing and an ordinary usable app layout.

LEFT VIEWPORT label above screen: "1. Write a reminder".
Screen header: school logo and a small "Emma Jacobs" name. Small navigation "Daily updates".
Title: "Note to the teacher"
Child selector label "Your child"; selected value "Ava Jacobs".
Pale sage date strip with calendar icon: "For Friday, 23 October" and smaller "Tomorrow".
Field label "Your note".
Large plain textarea containing this EXACT sentence: "Please send Ava’s sunhat home tomorrow. Thank you!"
Below the textarea a subtle "Up to 500 characters" hint.
A concise helper below: "Your note will be on the teachers’ dashboard tomorrow."
A filled forest-green full-width button: "Send note" with a small right arrow.
Quiet text below: "For urgent matters, please phone the school."

RIGHT VIEWPORT label above screen: "2. Follow its status".
Screen header same logo, parent name and navigation.
Title: "Your notes to school".
Child name small heading: "Ava Jacobs".
First warm-white bordered card has a muted-gold pill "Scheduled for tomorrow", a heading "Friday, 23 October", and the EXACT note "Please send Ava’s sunhat home tomorrow. Thank you!".
Metadata: "Sent Thu, 22 Oct · 18:35".
Helper: "Waiting for a teacher to review".
Small text button "Cancel note".
Second smaller older card beneath, visually quieter, has green tick and pill "Reviewed", date "Thursday, 22 October", text "Please keep her jersey in her bag.", metadata "Reviewed by Ms Dlamini · 07:45".
A subtle bottom note: "Reviewed means a teacher has acknowledged your message."
Do not add chat bubbles, teacher replies, attachments, emergency messaging, read-receipt counters, or unrelated new portal modules. No 16:00/admin-approval wording: this is a separate inbound reminder. Include a tiny outside-the-screens footer: "Design concept · fictional example data". Keep all essential text readable at full image size.

## Teacher concept

References:
- `docs/portal-designs/teacher-step5-vm-worklist.jpg`
- `knowledevinefront/src/assets/images/knowledge-vine-brand.webp`

Output: `teacher-concept.png`.

Edit the supplied Knowledge Vine teacher dashboard screenshot to show a proposed next-day parent-reminder panel. The second reference is the actual school logo: preserve it faithfully. Retain the screenshot's recognizable teacher dashboard layout, cream/forest-green/muted-gold palette, refined serif headings and clean Montserrat-style UI. Replace all old fictional test account data with the fictional examples specified below. This is a high-fidelity website design mockup, not code and not a real account.

ONE landscape 1536x1024-style image, straight-on crisp desktop browser content with generous padding and no decorative laptop shell. The entire important interface must fit legibly. Outside the interface at the very top, a modest concept caption: "Teacher view — the following morning". Bottom small caption: "Design concept · fictional example data".

Within the interface, header with actual horizontal school logo left, "Ms Dlamini" and "Sign out" right. Navigation "Daily updates" with green underline. Main page background warm ivory #fbfaf3. Header eyebrow "SMALL DISCOVERIES, EVERY DAY", large serif title "Your students", smaller line "A few words about a day full of growing.". Date input upper right labelled "School date", value "23 October 2026".
Below main heading introduce a prominent but calm sage-bordered module with subtle gold top border, titled "Notes from parents" and a small gold badge "2 to review". On the same line or just below: "Friday, 23 October · South African time". Caption: "Everyday reminders from home. Unreviewed notes stay here."
Inside this module show TWO equal-width white reminder cards, no chat bubble styling:
CARD ONE: a circle with initials "AJ"; heading "Ava Jacobs"; author line "From Emma Jacobs"; small line "For today · Sent Thu, 22 Oct, 18:35"; main text EXACT "Please send Ava’s sunhat home tomorrow. Thank you!"; a green-outline button "Mark reviewed" with small check icon.
CARD TWO: a circle with initials "NJ"; heading "Noah Jacobs"; author line "From Alex Jacobs"; small line "For today · Sent Thu, 22 Oct, 19:10"; main text EXACT "Please pop Noah’s blue jersey into his bag today."; same "Mark reviewed" button.
At the bottom of this module show a quiet text link "View reviewed notes →" and a tiny note "Reviewed records who acknowledged the message."
Below, preserve the existing daily-update area separated with adequate breathing room: small green-tinted summary strip "2 students · 0 submitted · 0 drafts", then search field labelled "Find a student" and a Refresh button. Then two existing-style student cards with name "Ava Jacobs" and "Noah Jacobs", both badge "Not started" and button "Write a note →". Keep these student cards visually quieter and shorter than the new reminders.
A short footer hint: "Daily updates still go through admin review and are released from 16:00."
The reminder panel is for inbound parent notes and must not say they wait for admin approval or 16:00. No photo avatars, chat, email inbox, metrics charts, extra modules, completed-task claims or reply buttons. All wording should be clean, exactly spelled and comfortably readable.


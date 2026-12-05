# Parent portal terms and password-setup proposal

Historical proposal — 21 October 2026. The user subsequently supplied a privacy notice, confirmed the missing identity/retention/hosting details and authorised implementation and VM deployment. See [the current implementation and VM review record](portal-privacy-testing.md). The sections below retain the original planning proposal; they do not describe the latest deployment status. The user subsequently authorised production rollout too; it is complete in release `20261021-173507`. See [the production record](production-security-privacy-20261021.md).

## Suggested checkbox

> I agree to the **Parent Portal Terms of Use** and acknowledge that I have read the **Privacy Notice**.

The two document names open separate readable views. This checkbox records agreement to the terms and acknowledgement of the notice; it is not blanket consent to process children's information, publish photographs or send marketing.

## Parent Portal Terms of Use — proposed version 1.0

Welcome to The Knowledge Vine Montessori Parent Portal. These terms explain how to use your school account. They apply to the portal and do not replace the school's enrolment agreement or emergency procedures.

### 1. Your account and authorised access

Use your own account only for children whose information you are authorised to receive. The school manages account invitations and child links. An invitation does not itself establish guardianship or change parental rights. Tell the school immediately if your access details change or you see a child who should not be linked to you.

### 2. Keeping your account safe

Keep your password and setup links private. Do not share your login; another authorised parent or guardian should ask the school for a separate account. Sign out after using a shared device. Sessions end after 30 minutes of inactivity. Contact the school promptly if you suspect someone else has accessed your account.

### 3. Daily updates and reminders

The portal shares routine classroom and care observations and school reminders. Daily updates become available only after school approval and no earlier than 16:00 South African time on the day submitted. Later approvals and approved corrections may appear later. Check the portal for updates; automatic alerts are not currently provided. Observations are not medical advice. For urgent matters or concerns, contact the school directly rather than relying on a portal update.

### 4. Respecting privacy

Treat portal information as private. Share your child's information only with people lawfully entitled to receive it. Do not publish or circulate private information about other children, families or staff without appropriate permission or another lawful basis. This does not prevent lawful complaints, safeguarding reports or the exercise of your legal rights. Do not attempt to access another person's account or interfere with the service.

### 5. Access and leaving the school

Parent access covers released updates from the current calendar year for linked children who are enrolled. Access to a child's updates ends when that child leaves; access for another enrolled child continues. Ending portal access does not automatically delete school records or remove any applicable rights to request them. Contact the school for record requests or access questions.

### 6. Personal information and corrections

The separate Privacy Notice explains what information the school processes, why, who may receive it, retention and your rights. Tell the school if information is incorrect or your contact details change. Accepting these terms does not authorise public photographs or marketing and does not waive privacy rights. Where separate consent is required, the school must obtain it through an appropriate process.

### 7. Availability and account restrictions

Maintenance, internet problems or other interruptions may temporarily affect the portal. Contact the school through its normal channels when necessary. The school may restrict an account where necessary to protect children or respond to suspected misuse or incorrect access, and will explain the restriction where appropriate. Nothing in these terms excludes liability or rights that cannot lawfully be excluded.

### 8. Questions and changes

Contact info@knowledgevinemontessori.co.za or 061 304 1993 with questions about the portal. The school will notify you of material changes and request renewed acceptance where appropriate. South African law applies. These terms do not limit your statutory rights or your right to approach a regulator or court.

## Separate Privacy Notice: content to finalise before publishing

This is an outline, not a complete notice ready for parents to accept.

- **Who is responsible:** confirm the school's full legal operator name and Information Officer/contact details. The trading name is The Knowledge Vine Montessori; the published school address is 2 Geelvink Street, Atlasville, Boksburg. The public support email is info@knowledgevinemontessori.co.za.
- **Information and sources:** account names and emails provided to the school, password verification data, student records and parent-child links maintained by the school, teacher-recorded care observations and notes, review/correction records, and necessary account-security records. Include the proposed acceptance record when implemented. Do not claim passwords are stored as readable text.
- **Purpose and legal basis:** providing private school communication, managing authorised access and operating the service. Confirm the actual lawful basis, the section 35 basis for children's information and any applicable requirements for health information. Check existing enrolment consents and notices; setup-screen acceptance is too late to authorise earlier processing retrospectively.
- **Recipients:** explain actual authorised staff, linked parents/guardians, hosting/support and email providers, and any required legal disclosures. Confirm provider arrangements and any overseas transfers before describing them; do not make an unverified promise that everything remains in South Africa.
- **Required and optional information:** identify the minimum information needed for a portal account and child link, any optional information, the consequences of not supplying required details, and the school's available alternative communication arrangements. Agree the alternative with the school rather than inventing one.
- **Retention:** distinguish the current-year parent view from school retention. The current implementation retains the entire note history; it has no agreed automatic deletion schedule. Confirm record-specific purposes, a justified period or criteria, review/deletion arrangements, and backup treatment before publishing a final retention statement. This proposal changes none of the existing retention behaviour.
- **Rights and contact route:** explain applicable rights of access, correction, deletion/restriction, objection and withdrawal of consent where consent is relied on, including relevant legal limits and consequences. Include the school's request route and current Information Regulator complaint details. Do not promise unconditional deletion of records the school is lawfully required to keep.
- **Security and service providers:** describe safeguards accurately without promising absolute security or encryption at rest that has not been verified.
- **Separate choices:** do not bundle optional marketing or public-photo permissions into account setup. If child-data consent is required, obtain specific informed consent from a legally competent person separately, before the relevant processing. An authorised portal recipient is not necessarily the person legally able to give that consent.

## Proposed screen and implementation behaviour

1. Show the unticked checkbox on initial **parent account setup**, below password confirmation and above **Set password**. Teacher/admin setup needs separately appropriate wording; do not silently apply parent terms to those roles.
2. Keep both documents readable before acceptance, including on a phone. Opening and closing them must preserve the password fields and setup token in the current screen's memory. Do not put passwords or setup tokens in document links, history or persistent storage.
3. Enable submission only when passwords pass validation and the checkbox is selected. Provide a clear accessible explanation when acceptance is missing. Do not force scrolling as evidence that someone read the terms.
4. Enforce the same requirement in the API. In one transaction, validate the invitation, accept only the currently supported document versions, set the password, activate the account and record acceptance/acknowledgement. An error must not consume the invitation or leave a partial account activation.
5. Proposed PostgreSQL acceptance record: generated ID, user ID, terms-version ID, privacy-notice-version ID, server-recorded accepted-at UTC, and acceptance context (initial setup or later acknowledgement). Keep a separate immutable document-version record containing the exact published content and effective date. Preserve earlier acceptance records; do not overwrite them. No need to collect a raw IP address merely for this feature.
6. Use a distinct record/flow for any actual parental processing consent, including identity/authority, specific purpose and scope, version/time, and withdrawal where applicable. Do not label a privacy-notice acknowledgement as consent.
7. Routine password resets should not require accepting the same terms again. Existing parents should receive a clear, planned first-login acknowledgement flow if this becomes a requirement, without resetting their passwords or fabricating earlier agreement. Material changes may need fresh acceptance.
8. Keep the published documents available from inside the portal. Decide a proportionate retention policy for document/acceptance evidence alongside other school records.
9. When authorised to build, test unchecked/checked submissions, direct API bypass attempts, role-specific onboarding, invalid/expired invitations, document changes, atomic failures, keyboard/mobile reading, password resets, and preservation of existing school records. Develop locally first; deployment needs separate authorisation.

## Legal review points and primary sources

This is a practical draft for review, not a statement that a checkbox achieves POPIA compliance. Before publishing, have the school's adviser confirm the legal operator, notice, children's-data lawful basis and retention policy.

- [Protection of Personal Information Act, sections 14, 18, 26–35 and 72](https://www.justice.gov.za/legislation/acts/2013-004.pdf): retention, transparency, special/children's information and overseas transfers.
- [Information Regulator guidance on children's information](https://inforegulator.org.za/wp-content/uploads/2020/07/GuidanceNote-Processing-PersonalInformation-Children-20210628-1.pdf): section 35 exceptions include prior consent of a competent person and other specified grounds. Not every school processing activity requires an application to the Regulator; assess the applicable basis.
- [Information Regulator complaints](https://inforegulator.org.za/complaints/).

# Current and historical admin lists

**Current production status:** included in authorized frontend release `20261017-174427` on Erebor, 17 October 2026. See [the deployment and preservation record](production-frontend-20261017.md). Earlier local/VM-only statements below describe those earlier operations.

Implemented locally and **deployed to the testing VM on 17 October 2026**, after separate user authorization. Open [the VM portal](http://127.0.0.1:8803/portal/login) and use your current VM account. Only the KnowledgeVine web service was replaced; the API/database containers, saved records, credentials, configuration and authentication keys were preserved. Production/Erebor and GOTR were not accessed or changed.

## Behaviour

- **Accounts** opens with **Active accounts** selected. Active teachers, parents and admins remain visible, including pending teacher/parent setup. Deactivated teachers and parents are excluded from the default table.
- **Status: Inactive** shows deactivated accounts; **All accounts** includes current and inactive accounts. Ready and Pending setup continue to exclude inactive accounts.
- **Students** opens with **Enrolled** selected. **Enrollment: Left school** shows former students; **All students** includes both groups.
- Search, role and status/enrollment filters combine. The count above each table describes only the visible results, including zero-result searches.
- Returning to a list defaults to current records. An explicit Refresh preserves the selected filters and search. Account state changes appear in the appropriate list after the directory reloads.
- Historical rows still open their existing detail pages. Inactive parents retain their child links; inactive-account reactivation and student enrollment controls remain accessible. Stored note history and the existing server-side access rules are preserved. Teacher reactivation does not restore previously cleared assignments automatically.

This uses the existing admin-only directory response and state fields. It changes list presentation rather than deleting records or altering authorization. No API change, migration or new dependency is required.

## Checks performed

- **111 frontend tests pass**, including eight new regression tests for current-account defaults, pending setup, historical role/search/count combinations, ready/pending boundaries, enrolled-student defaults, searchable former records and refresh behaviour, deactivation/reactivation visibility, route-entry defaults and retained inactive-parent child links/reactivation access.
- Production Angular build passes without budget warnings: initial bundle **439.23 kB**.
- Whitespace checks pass. Existing staff-training documents and unrelated work are preserved.
- The earlier local visual preview was unavailable. VM browser verification now covers admin sign-in using the browser's prefilled account, the Active accounts default, the Inactive empty view/count, and the enrolled/former-student filters against the existing former student. No account activation, enrollment or school-data changes were needed. Actual-phone checks remain pending.
- All **59 frontend files** match the build byte for byte through both VM port 8083 and the laptop preview at `127.0.0.1:8803`. Four public/portal deep links return the new shell; database readiness, private API 401/no-store, worker scope and manifest/worker revalidation checks pass.
- Before/after fingerprints match for all eleven existing application/history tables, three migrations, protection keys, Compose/Docker/nginx/API/private settings and host service identities. API/database containers were not recreated. The previous web image and browser directory are retained under the VM-only release staging folder for rollback.

Run the checks from `knowledevinefront`:

```bash
CHROME_BIN=/usr/bin/google-chrome npm test -- --watch=false --browsers=ChromeHeadless
npm run build
```

## VM and local preview checklist

Use [the VM portal](http://127.0.0.1:8803/portal/login), or the normal local setup in [the development guide](portal-local-development.md). Use fictional test records/private invitations. If an older tab offers **Update app**, finish any unsaved work before updating; a fresh tab loads the current release.

1. Open Accounts. Confirm active ready and pending accounts appear and inactive accounts do not.
2. Choose Inactive, then combine Teacher/Parent and name/email search. Check the visible count and zero-result message. Choose All accounts to include both groups.
3. Open an inactive account and inspect its retained details/links and Reactivate account control. Reactivate a fictional test account, return to Accounts and confirm it appears under Active accounts.
4. Deactivate a fictional test account. Return to Accounts; confirm it is absent by default and available under Inactive.
5. Open Students. Confirm only enrolled children appear. Choose Left school, search a former child and open the retained record. All students should include both groups.
6. Change a fictional test child's enrollment, save and return to the list. Verify that the record moves between Enrolled and Left school views while its family links remain available.
7. Check a phone-width layout: filters, count and historical-view hint should wrap without horizontal overflow.

VM release: `current-lists-20261017-112138`. The user subsequently authorized production deployment; the improvement is now live in frontend release `20261017-174427`. See [the production deployment record](production-frontend-20261017.md). The earlier VM verification details below describe that deployment's own scope.

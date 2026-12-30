# RecruitPro — screening summary update

Base: the RecruitPro.zip supplied on 29 December 2026. Existing modules and the ApplicationDAL AddRange compilation correction are retained.

## Setup
1. Back up the MySQL database. Run `Database/2026-12-hr-criteria-review.sql` once in MySQL Workbench against recruitpro. The previous screening migration must already be present; this release reuses screening_review_json.
2. Restore the local MySQL password in appsettings.json (placeholder YOUR_MYSQL_PASSWORD) or override with user secrets. No real database password is distributed.
3. Open Recruit Pro.slnx, restore NuGet packages and build with the .NET 10 SDK.
4. Confirm Ollama is running with the configured model. The existing model setting is preserved.
5. Open Candidate screening for an advertisement. Run screening. Pending applications with new/outdated/older reports are processed; check Rescreen existing pending reports to explicitly replace current reports.

## Workflow
Ollama locates records for individual advertised criteria, with relaxed semantic matching. The server validates the source IDs and assembles a candidate-specific evidence narrative using the original data, including dates, qualifications, experience, and missing/omitted criteria. It records the model, time, evidence cutoff and criteria hash. No model-generated candidate-level eligibility or suitability label is provided. The Screened label indicates that a report was stored, not that criteria were met. The report button opens a native dialog without calling the model again. Older reports remain readable, and criteria changes invalidate the current report; old HR assessments are also hidden when their criteria hash no longer matches.

HR records Meets / Does not meet / Needs review / Unreviewed separately, independently of eligibility. Save All stores these assessments with decisions in the existing MySQL transaction and adds audit entries. The HR assessment filter uses saved assessments, not staged edits. For bulk action on AI report-filtered rows, first save the individual HR assessments; bulk actions then stage eligibility for the visible rows and still require Save All. Existing advanced filters, search, collapsed sidebar, AJAX workflow and ordinary bulk actions are retained. Quick filters are page-only and do not change calling-sheet export scope. The new database column is required for saving assessments.

## Verification
- `node --check wwwroot/js/site.js` passed.
- `CHROMIUM_PATH=/usr/bin/chromium python tests/screening_ui_fixture.py` passed, using actual JS with synthetic HTML and simulated server responses. Covers report dialog, report and HR filters, saved assessment payload, bulk review safeguard, existing batch operations, conflicts, sidebar and search.
- .NET SDK, live MySQL and Ollama are unavailable here. No end-to-end build, database transaction or actual model response has been verified. Run the migration on a backup first and test locally.

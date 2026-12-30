# Screening report v4 and styled dialogs

## Installation

This archive combines the previous Sorting/Pause release and the MultiLevel Sorting replacement files. Extract it to a new folder, restore your MySQL connection string in `appsettings.json` (password placeholder), and open `Recruit Pro.slnx` in Visual Studio with the .NET 10 SDK. Build, run MySQL and Ollama, and open Screening for an advertisement.

No new migration is required if the earlier `Database/2026-12-screening-and-panel.sql` and `Database/2026-12-hr-criteria-review.sql` migrations are applied. If not, apply them to a backup/test database first according to `Database/README.md`. Do not reapply already executed ALTER TABLE statements.

## Report workflow and storage

- The screening table displays a one-word **AI screening status** (`Pending`, `Screened`, or `Older`), a dedicated Screening remarks column and a View screening summary button for stored reports.
- Pending means there is no valid report for the current criteria; pending status and remarks are derived from the absent/stale report instead of writing placeholder text to the database. A report with older criteria is not treated as current.
- Ollama receives advertisement criteria and qualification/employment records, and returns criterion IDs and source IDs. The C# service validates IDs, calculates durations and composes factual short remarks from real records. Age, where requested by the advertisement, is calculated locally and not sent to Ollama. Education duration, accreditation and job duties remain unverified when not explicitly recorded.
- The JSON report, including remarks, is persisted per application in `application.screening_review_json`. Version 4 is produced on new runs; pending applications with older reports are eligible for rescreening. Existing eligible/ineligible applications are not automatically rescreened.
- Report status describes processing, not whether an applicant qualifies. Overall relevance/criteria fulfilment (`Relevant`, `Not relevant`, `Needs review`, `Unreviewed`) is entered by HR and stored in `hr_criteria_review`. Final eligibility is also a recruiter decision. No AI eligibility recommendation or automatic eligibility change is implemented.
- Saved report changes refresh both report and remarks cells while processing, at most once per five seconds during ordinary polling, and on pause or completion. Existing HR drafts, filters and sorting are preserved. The summary opens from saved report data, not a new Ollama request.

## UI

The summary has status cards, short remarks, expandable full narrative, numbered criterion cards showing requirements beside source evidence, local factual comparisons and verification notes. Cards stack on narrow screens. Both remaining application-native JavaScript confirmation calls (bulk staging and discard) were replaced with keyboard-accessible styled dialog elements, and the existing shared confirmation dialog was restyled. No direct alert/confirm/prompt calls remain in the application's Razor views/site.js. Browser-managed validation and beforeunload warnings cannot be styled; the latter is retained to protect unsaved work.

## Testing

- `node --check wwwroot/js/site.js` passed.
- `CHROMIUM_PATH=/usr/bin/chromium python tests/screening_ui_fixture.py` passed using actual site.js and mocked server responses. Includes confirmation/cancel/Escape, absence of native JS confirmations, saved report/remarks refresh during active screening, preserved drafts, saved HR assessment, bulk editing, save conflicts, summary, filters, single sort compatibility and search.
- `CHROMIUM_PATH=/usr/bin/chromium python tests/screening_pause_fixture.py` passed (mocked endpoints).
- These tests are not live ASP.NET, MySQL, Ollama or Razor compilation tests. .NET SDK is unavailable in this environment; build on your machine before use. Pause queue state remains in memory.
- Any source edits made locally after the last supplied release need merging; this package does not contain unshared local edits.

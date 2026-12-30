# RecruitPro - screening report cards, sorting and pause/resume

Base: RecruitPro-Summary-Updated.zip from the preceding revision. This preserves existing Save All, advanced filters, asynchronous updates, review dialog, recruiter assessment, access control and audit logic. If you edited the project after that revision, compare your local changes before replacing files.

## Setup

- Back up the MySQL database. If already using the preceding summary update, no new SQL migration is needed. Otherwise apply the existing `Database/2026-12-screening-and-panel.sql` and `Database/2026-12-hr-criteria-review.sql` as appropriate (only if not already applied). Do not re-run existing migrations blindly.
- Set the local password in `appsettings.json` or use user secrets. The distributed connection string uses `YOUR_MYSQL_PASSWORD`. Ollama configuration is unchanged; the default model remains `qwen2.5:0.5b`.
- Build `Recruit Pro.slnx` using .NET 10 and restore NuGet packages. Open Candidate screening and select the advertisement. Pending version 2 or older reports will be refreshed on the next screening run. Previously decided applications are not automatically rescreened.

## Screening report version 3

Ollama receives the advertisement's text, numbered criterion IDs, qualification records and dated employment records. It returns source IDs for each criterion. The server validates source IDs, retrieves their actual text and computes durations itself (overlapping employment intervals counted once). The summary now stores short factual remarks, individual criterion comparison notes, source records, model and time, and evidence cutoff in the existing `application.screening_review_json` column. The table displays the short remarks and a View Screening Summary button. Report cards show original requirements, returned records, calculated values and verification gaps. A maximum-age requirement displays the local calculated age at the closing date, when available; neither date of birth nor age is sent to Ollama. The database does not separately verify formal years of education or HEC recognition. The duration of AI-retrieved jobs is not a verified duration of relevant experience. The model does not issue an overall relevance/eligibility verdict; Relevant/Not relevant are HR-entered assessments using the existing stored `meets` / `does_not_meet` values. The independent HR eligibility field remains unchanged by screening.

Example: Minimum 16 years of education in CS/IT/DS at an HEC-recognized university; minimum 3 years of relevant experience; maximum age 35. Recorded BS Computer Science and 2 years of documented employment. Show the degree, 2.00 years of employment, actual age if available and flags for unverified accreditation, educational duration or job duties. The requirements remain visible side-by-side. Never infer a candidate's age from the degree or infer HEC recognition from the university name.

## Sort and filter

Open Advanced candidate filters and sorting. Pick an allowed recorded field, ascending/descending order and how multiple values are handled (lowest/highest, using numeric/date order or alphabetical order). Missing values appear last, and application ID breaks ties. The sort runs on the server over the selected advertisement's filtered data, using the existing AJAX filter request. Save/discard any HR drafts before changing advanced filters or sorting. Quick search and filters remain client-side, and the search also includes short remarks. Clear all filters resets sorting. Sorting covers recorded administrative, qualification, work-history and selected interview-status fields; there is no AI suitability ranking or new sorting by sensitive personal traits. Other existing advanced filters are unchanged. The sorting implementation loads per-candidate records as required; large datasets should be load-tested before production deployment.

## Pause and resume

`POST /Screening/Pause?id=<run-id>&paused=true` requests a cooperative pause; `paused=false` resumes. Endpoints use the authenticated recruiter identity, the existing antiforgery middleware and owner-scoped job IDs. The current request finishes (including its database save), then the queue stops before the next application. A paused job releases the single worker so another advertisement may run. Resume continues from the last processed application. Progress and already saved reports are updated without replacing the HR forms, and re-opening the advertisement recovers the active run in the current server process. The queue remains in memory; a server restart loses run state, but persisted reports remain and a new run skips current reports. Pause is not an immediate interruption of a running HTTP request. Up to 40 active/paused runs are retained under the existing queue limit. 

## Verification and limitations

- `node --check wwwroot/js/site.js`: passed.
- `CHROMIUM_PATH=/usr/bin/chromium python tests/screening_ui_fixture.py`: passed, including original shortlist interactions and new sort request/reset controls. Tests simulate server responses; they do not execute C# sorting.
- `CHROMIUM_PATH=/usr/bin/chromium python tests/screening_pause_fixture.py`: passed, including pause request, intermediate/paused states, refresh, resume and completion using simulated server responses.
- Removed an unrelated duplicate shortlist event-handler block from the roster selector to avoid undefined variables on pages using that selector.
- .NET SDK, live MySQL and Ollama are not available in this environment. Compilation, Razor rendering, real queue concurrency, SQL persistence and model performance need local verification. Test pause/resume with two advertisements, missing/multiple sort values, and the example criteria on a database backup. Original source package omitted the font binary; retain it locally if needed.

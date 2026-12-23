# Recruit Pro UI regression report

## Scope and method

The redesign uses the existing server-rendered MVC application. The baseline was `da0cc60` on main. The working branch is `codex/recruit-pro-redesign`. The [implementation log](RECRUIT_PRO_REDESIGN_LOG.md) provides the file and form inventory.

- Built a separate copy of the existing project in Release mode with the supported .NET 10.0.405 SDK. This avoided overwriting tracked build outputs. The build used the original project dependencies and a local package cache. Package vulnerability auditing was disabled for this isolated build.
- Kestrel and MySQL 8 ran on loopback. Test writes went to a separate fixture populated with generated people, interviews, applications and workbook rows. Review data was excluded from the tests. The database objects in the application repository and the review schema were unchanged.
- Temporary Playwright scripts drove installed Chrome headlessly. Tests used page controls, real POSTs, downloads, reloads, form-data comparisons, and database checks in the fixture. The browser test harness restricted page requests to the local app. Tests and screenshots were kept outside the repository. There is no new project dependency, permanent browser suite or CI job.
- The two controlled exceptions were HTTP 400 responses injected into interviewer draft saves and a local delayed test double for the model response. The latter exercised the real screening endpoints, worker, progress polling and page state. The normal review instance keeps Ollama disabled.
- Access keys and passwords stayed outside source and documentation. Visual references used generated identities. No applicant information from the review database was included in the captures or reports.

## Follow-up design review

One shared palette now applies to all three roles. This review supersedes the original accent preference behavior. The previous browser preference is ignored. The results below combine the original functional regression with the follow-up visual and interaction checks.

- Rebuilt the existing project and checked the live CSS against the workspace. The original review database and credentials remain in use.
- Checked 43 page states at each of seven widths, including the starting views for evaluations, attendance and screening. The 301 layout checks covered page overflow, headings, active navigation, table captions, font loading and the shared teal accent. A saved prior color choice was present throughout the run. No palette selector or legacy accent override was rendered.
- Checked visible page and option text for number prefixes and raw status names. Position and date appear first in record choices. Application IDs remain explicit for decisions. The web interface changed. The existing Excel generators and the content of user-supplied records were kept intact.
- Verified search, selection, native form navigation and direct record links for all three selectors. Checked the dropdown bounds at 320px, hover movement, reduced motion and a CEO reversal confirmation without submitting a new decision.
- The first interactive run exposed lost keyboard focus when opening the mobile drawer during a transition. Made the drawer visible immediately while keeping its slide animation. Retested the close button focus, Escape and return to the menu button.
- The application-wide browser scan returned no accessibility violations under the tested rule set. The only HTTP error in the page matrix was the deliberate missing-route test.

## Passed

| Workflow | Observation |
|---|---|
| Build and source boundary | Release succeeded with 0 errors and 14 compiler warnings. The warnings come from unchanged SqlHelper, Program, DegreeMatcher and EvaluationController code. No Razor warnings remained. JavaScript syntax and Git whitespace checks passed. |
| Sign-in and roles | The setup flow initialized the test recruiter. Recruiter, panel and CEO sign-ins and sign-outs worked. Anonymous recruiter navigation returned to sign-in. Requests for an unassigned panel interview and an unrelated candidate profile returned 403. Panel and CEO profiles contained no recruiter blacklist actions. |
| Position and advertisement | Created, edited, verified details and deleted disposable records using their respective confirmations. Directory and related record links returned to the intended pages. |
| Candidate and applications | Created records, linked them to an advertisement and saved edits. Profile changes round-tripped after a reload. The blacklist warning, dedicated blacklist operation and restoration all worked. |
| Education and work | Started with three qualifications and three jobs. Checked 33 ordered child name/value pairs after removing and undoing both middle groups, after an unrelated save, and after server validation rejected a future birth date. Separately saved the two remaining groups of each type (22 values), re-added the removed data and verified all 33 values after reload. Blank and whitespace-only row identifiers fail client validation. |
| Candidate workbook | Uploaded five rows. Preview identified one valid row, one prior application, one duplicate, one blocked row and one malformed identifier. Four were skipped. Confirm persisted one new profile and returned distinct counts for skipped and failed rows. Issue counts can overlap. A second upload created one candidate, linked one existing profile and persisted the selected qualification match. Reposting that upload token returned an error page without another commit. |
| Legacy workbook | Checked the evaluation template column names. Uploaded an evaluation with all six scores, a positive recommendation and blank status. Preview and commit succeeded. The imported row showed Final and qualified for CEO review with a single panel member. A separate positive row set to SQL NULL in the fixture appeared as Unconfirmed and stayed outside CEO review. The comparison row was restored. |
| Screening and eligibility | Saved HR decisions and verified them on reload. Added and removed a filter, verified the remaining index and filtered by application ID for a single match. One locally visible row, three server rows and three export rows were distinct. The downloaded calling sheet included all three roster names. Unapplied edits suppressed the numeric preview. |
| Running screening | Held the test model response, edited two HR comments, an advanced condition and local search, then allowed the job to complete. Both comments, condition, search, URL and scroll position survived. The refresh link appeared without an automatic navigation. |
| Interview and interviewer management | Created two panel directory entries. Set their portal passwords separately and enabled CEO access for the designated user. Scheduled an interview with an initial interviewer and CEO. Three selected IDs were posted, including two outside search. Edited the interview date and reopened the register. |
| Attendance and recruiter scoring | Marked three records. The form showed three changes, two outside search. Submitted the attendance form and recorded a recruiter draft. Ranking, individual status and attendance links were checked. |
| Panel saves and finalization | Checked disabled finalization without a recommendation, rapid edits, failure on one row followed by success on another, subsequent recovery, partial finalization, CEO locks and a failed retry that prevented a finalization request. Finalized two completed recommendations on a later pass. Reload confirmed independent marks and states. |
| CEO decision and audit | The confirmation named the candidate, application and before/after decisions. Cancel had initial focus. Escape made no request. A decision, separate remark edit and reversal each posted once. Reversal required a reason, retained the expected decision and appeared in the CEO-filtered action log. Rechecked initial and reverse decisions at 320px. |
| Excel downloads | Verified XLSX response type, ZIP integrity, workbook and worksheet entries for candidate list/profile, positions, advertisements and applicants, attendance, evaluation list and individual results, panel evaluations and profile, CEO profile and the complete legacy template. Separately checked the calling sheet contents. |
| Navigation and keyboard access | Exercised desktop collapse, mobile drawer and Escape, focus return, expanded state, refresh and browser Back/Forward. Checked position, advertisement, interview, interviewer and candidate returns. Checked profile returns from advertisement, interview, attendance, evaluation, screening and both portals. The list back link reached the dashboard. Filtered audit navigation retained the role when returning to Latest. |

## Visual and accessibility verification

- The original regression run checked 40 page states at 320, 375, 430, 768, 1024, 1366 and 1440 CSS pixels. The 280 checks covered the role entry points, dashboard, directories, create/edit/detail views, import entry, shortlist, roster, attendance, scoring, role profiles, calculator, audit, empty states and a missing route. There was no page-level horizontal overflow in that matrix. Wide data tables use labeled, focusable scrolling regions and captions.
- Captured the matrix at 375, 768 and 1366 pixels. Also captured the candidate preview and outcome, legacy review, form rejection, running job and narrow confirmation dialogs. Inspected representative desktop, tablet and mobile images. The captures cover the current viewport. The inspection sampled layouts and data combinations.
- The matrix checked a single page heading, local font availability, table captions and active recruiter navigation. Automated axe checks at the final width of each page used WCAG 2.0/2.1 A and AA tags. Corrected the brand link and HR button naming mismatches. A repeat scan reported no violations in those states. Manual accessibility review is still needed for certification.
- The mobile searchable picker opened inside the 320px viewport. Both motion-enabled flows and reduced-motion captures were exercised. No uncaught browser exceptions were observed in the passing checks. The matrix console error was the intentional 404. The authorization and draft failure tests deliberately generated 403 and 400 responses.

## Audit disposition

| Finding | Result | Evidence or limit |
|---|---|---|
| Critical 01 · Finalization | Passed | Counts distinguish visible and overall pending recommendations, excluding locked rows. A partially complete sheet retained two pending choices. A failed retry prevented finalization. The success message reports a completed request without asserting a persisted count. |
| Critical 02 · Candidate association | Passed | Identity, application, marks, comments, feedback and recommendation share one row. The failed row remained marked through a different successful save. Rapid edits persisted under the right identities. |
| Critical 03 · CEO confirmation | Passed | Cancel-safe dialog, named transition, required reason, audit evidence, original submitter and expected decision. No automatic retry. |
| High 04 · Export scope | Passed | The visible/shortlist/export counts matched the workbook. The count is a preview, since the export reruns server filtering at download time. |
| High 05 · Unsaved screening work | Passed | Two edited rows survived the real progress completion event with a controlled model response. |
| High 06 · Hidden selections | Passed | Posted IDs included the default hidden selections. Attendance disclosed off-screen changes. |
| High 07 · Child collections | Passed | Ordered form values compared before and after saves, undo, removal, addition and validation. |
| High 08 · Evaluation rules | Passed | Role-specific guidance and recruiter attendance links preserve the existing differing preconditions. |
| High 09 · Draft interpretation | Passed | The ranking explicitly includes drafts and uses recorded evaluations as the denominator. Individual histories show Draft, Final or Unconfirmed. CEO eligibility depends on all initial panel members giving final positive recommendations. |
| High 10 · Blacklist | Passed for the UI | The edit warning and dedicated restore action were verified. Already inconsistent records require separate reconciliation. |
| High 11 · Partial imports | Passed | Invalid, blocked, duplicate, prior and valid rows were disclosed before submitting. The outcome came from the server. |
| High 12 · Legacy status | Passed for the UI | Blank import default and existing NULL behavior were observed separately. No default or historical data policy changed. |
| High 13 · Negative days | Blocked by backend behavior | The page warns and displays the original result. The duration calculation remains unchanged. |
| High 14 · Back navigation | Passed | Correct desktop active state, separate sign-out, dashboard return, module returns and source identifiers were verified. |
| High 15 · Cutoff semantics | Blocked by backend behavior | The form explains that the date only substitutes missing ends. Periods ending after the chosen date are flagged. |

## Failed

No unresolved frontend failures in the exercised cases. Early tests exposed a locked row included in recommendation counts and accessible names inconsistent with visible text. Both were fixed and verified again. A separate degree-mapping case exposed an off-screen hidden select. The scroll container now bounds that control. Both new and existing qualification selections fit at all seven widths. The directory action groups also stayed together in a repeat of the 280 layout checks. The two calculator behaviors below remain reproducible.

## Blocked by backend behavior

- **13** · A manual interval from 31 January 2025 to 1 March 2025 returned a negative day component. The page labels it for review without normalizing, hiding or recomputing it.
- **15** · The same closed employment periods yielded 8 years, 3 months and 0 days for both 1 January 2014 and 1 January 2026. The calculator uses the chosen date only when the job has no end date. The total is preserved.
- The finalization endpoint supplies no affected-row count. A confirmed per-row receipt would require an API change. The existing ranking model also lacks separate draft and final counts, so that breakdown is presented in the individual record.

## Requires business approval

Authorize a separate backend task before changing end-of-month calculations or imposing a cutoff on closed or future periods. Agree on inclusive dates, leap days, month-end borrowing and compatibility with past screening totals first. Reconciliation of divergent blacklist records, attendance rule alignment, changing the legacy blank-status policy or changing which evaluations count toward a ranking also need separate approval. No such changes were made.

## Not tested

- Live Ollama inference, model accuracy, real applicant data and production infrastructure.
- Safari, Firefox, physical devices, full screen-reader review, every assistive technology or every contrast combination. Browser automation covered Chrome.
- Exhaustive malformed workbook permutations, maximum-size uploads, every legacy sheet, all historical decision variants, simultaneous independent users, load, and a full audit page of 100 records.
- Independent stakeholder acceptance, long-term service hosting and deployment beyond the local review site.

## Repository and local review

- `git diff --check` passed. The 46 tracked modifications comprise 43 Razor files, two CSS files and one JavaScript file. New work includes three shared partials, a licensed DM Sans font with its license, the implementation log and this report. The earlier audit remains an independent untracked file.
- No backend files, database scripts, project dependencies or configuration files changed. No commit or push was made.
- The local review instance uses its existing accounts and database. The recruiter, interviewer and CEO sign-in endpoints and the CSS, JavaScript and font assets returned HTTP 200. The stylesheet downloaded from the running app matched the workspace file.

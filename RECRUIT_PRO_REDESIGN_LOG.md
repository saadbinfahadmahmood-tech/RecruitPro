# Recruit Pro redesign log

## Phase 0 · Baseline and inventory

Branch `codex/recruit-pro-redesign` starts at `da0cc608a375a8f1f1d4e3fa582d3798ca017f5d` on main. The pre-existing untracked audit was retained. The 46 Razor documents, controllers, models, Program, styles and scripts matched the audited sources. The baseline included no application edits. See [audit](RECRUIT_PRO_UI_UX_AUDIT.md) sections 7, 12 and 18 for baseline requests, all 94 actions and measurements. Browser sign-in screens were inspected at baseline. No form is considered verified solely from a page response.

The recruiter shell supplies the back link, alerts and confirmation. The portal shell supplies confirmation, with alerts in individual views. All use site.js. The table lists original template names, action references including cross-module links, shared controls, directly named fields and planned work. The audit issue numbers in the last column identify the original problems. Full binding rules, return contexts and the upload contracts are in the [binding inventory](RECRUIT_PRO_UI_UX_AUDIT.md#binding-and-validation-details). Authenticated access always retains server-side policies and assignment checks.

| Page and role | Module, template and actions | Partials and JS | Fields | Priority and plan |
|---|---|---|---|---|
| [Recruiter access](Views/Authentications/Index.cshtml) · Public | Authentications · Index, Register, Login | _Alerts · shared | `username`, `email`, `password`, `confirm_password`, `setupKey`, `returnUrl` | Medium · 19, 22. Lead with the current role, labels, a single Sign in button and a quiet equal-width portal link group. |
| [Dashboard](Views/Dashboard/Index.cshtml) · Recruiter | Dashboard · Index, Create | Shell · shared | Route / shared controls | High · 14, 15. Group six numbers as described in section 15. |
| [Request status](Views/Dashboard/Status.cshtml) · Public | Dashboard · Status, Index | Shell · shared | Route / shared controls | Medium · 22. Show one reason, one safe next step and links to the existing recruiter, interviewer and CEO entry points. |
| [Positions list](Views/Position/Index.cshtml) · Recruiter | Position · Index, Create, Export, Details, Edit, Delete | Shell · confirm, list search | `search`, `id` | Medium · 18, 20, 22. Lead with linked title, ID, department and status. |
| [Position details](Views/Position/PositionDetails.cshtml) · Recruiter | Position · PositionDetails, Edit | Shell · shared | Route / shared controls | Low · 22. Put status and department alongside the title and Edit. |
| [Position create and edit](Views/Position/PositionForm.cshtml) · Recruiter | Position · PositionForm, Index, Create/Edit | Shell · years/area, multiselect, Tom Select | `position_id`, `title`, `department`, `description`, `gender`, `responsibilities`, `domicile`, `locations`, `starting-salary`, `maximum-salary`, `scale`, `minimum-age`, `maximum-age`, `status`, `remarks`, `qualification_ids`, `experience_years`, `experience_area` | High · 07, 17, 21. Group identity, description, pay and age, locations, then qualifications and experience. |
| [Advertisement list](Views/Advertisement/Index.cshtml) · Recruiter | Advertisement · Index, Create, Export, Details, Edit, Import, Delete | Shell · confirm, list search | `search`, `id` | Medium · 18, 20. Pair ad ID with position. |
| [Advertisement workspace](Views/Advertisement/AdvertisementDetails.cshtml) · Recruiter | Advertisement · AdvertisementDetails, Index, Import, Create, ExportApplicants, Edit, Details, ExportDetails | Shell · shared | Route / shared controls | High · 04, 14, 18. Anchor the position link, advertisement ID, dates and Edit above criteria. |
| [Advertisement create and edit](Views/Advertisement/AdvertisementForm.cshtml) · Recruiter | Advertisement · AdvertisementForm, Index, Create/Edit | Shell · Tom Select | `advertisement_id`, `position_id`, `posted_date`, `expiry_date`, `ipl`, `remarks`, `hiring_criteria` | Medium · 16, 21. Lead with position and IPL, group posted and expiry as a range, then give hiring criteria a wide labeled text area and explain its screening use. |
| [Candidate directory](Views/Candidate/Index.cshtml) · Recruiter | Candidate · Index, Create, Import, Export, ExportDetails, Details, Edit, Delete | Shell · confirm, list search | `search`, `id` | High · 14, 18, 20. Lead with name, CNIC and text status. |
| [Recruiter profile](Views/Candidate/CandidateDetails.cshtml) · Recruiter | Candidate · CandidateDetails, ExportDetails, Edit, Index | _CandidateProfileDetails · shared | `id, advertisementId, reason` | High · 10, 14, 18. Show identity, current profile status, source destination and Edit first. |
| [Candidate create and edit](Views/Candidate/CandidateForm.cshtml) · Recruiter | Candidate · CandidateForm, Index, Create/Edit | Shell · row templates, Tom Select | `cnic`, `name`, `father_name`, `gender`, `dob`, `domicile`, `religion`, `email`, `cells`, `disability`, `address`, `last_salary`, `expected_salary`, `status`, `comments`, `qual_institute`, `qual_degree`, `qual_title`, `qual_start`, `qual_end`, `qual_percentage`, `qual_division`, `exp_designation`, `exp_organization`, `exp_start`, `exp_end` | High · 07, 10, 21. Use compact identity, contact, compensation/status, education and work fieldsets. |
| [Candidate upload](Views/Candidate/Import.cshtml) · Recruiter | Candidate · Import, ImportPreview, Index | Shell · Tom Select | `advertisementId`, `excelFile` | High · 11, 19. Put the selected advertisement and sample link before the file picker. |
| [Candidate import review](Views/Candidate/ImportPreview.cshtml) · Recruiter | Candidate · ImportPreview, ImportConfirm, Import | Shell · mapping toggles, Tom Select | `advertisementId`, `token`, `degreeKeys`, `degreeChoices`, `newNames`, `newLevels`, `newAreas` | High · 07, 11, 19. Place the file and destination above counts, then degree decisions and errors by row. |
| [Candidate import result](Views/Candidate/ImportResult.cshtml) · Recruiter | Candidate · ImportResult, Index, Import | Shell · shared | Route / shared controls | High · 11, 19. Lead with new people and existing links, followed by already applied, duplicate and failed counts. |
| [Legacy workbook import](Views/LegacyImport/Index.cshtml) · Recruiter | LegacyImport · Index, Template, Preview, Commit | Shell · confirm | `workbookFile`, `token` | High · 11, 12. Present a single sequence of complete or individual templates, keyed relationship guidance, upload, preview totals and issue rows, then conditional Commit. |
| [Experience calculator](Views/Experience/Index.cshtml) · Recruiter | Experience · Index, ExportDetails | Shell · Tom Select | `cnic`, `keyword`, `asOf`, `manualStart`, `manualEnd` | High · 13, 21. Give candidate, optional keyword and as-of date a labeled group. |
| [Screening and HR decisions](Views/Screening/Index.cshtml) · Recruiter | Screening · Index, Run, Edit, ExportCallingSheet, Filter, Details, ExportDetails, SetEligibility | _FilterRow, _FilterRow · filters, shortlist, polling, export, Tom Select, confirm | `advertisementId`, `Match`, `interviewId`, `eligibleOnly`, `applicationId`, `eligibility`, `comments`, `Filters[i].Field, Filters[i].Operator, Filters[i].Value` | High · 04, 05, 16. Arrange ad and criteria with Edit and Run first. |
| [Interview register](Views/Interview/Index.cshtml) · Recruiter | Interview · Index, Create, Details, Edit, Delete | Shell · confirm, list search | `search`, `id` | Medium · 14, 18. Prioritize Schedule interview. |
| [Schedule or edit interview](Views/Interview/InterviewForm.cshtml) · Recruiter | Interview · InterviewForm, Create, Index, Create/Edit | _SelectionTable, _SelectionTable · matched selection, Tom Select | `advertisementId`, `interview_id`, `advertisement_id`, `interview_date`, `ceo_id`, `ceo_interview_date`, `interviewer_ids, application_ids` | High · 06, 21. Keep Next in the first form. |
| [Interview details](Views/Interview/InterviewDetails.cshtml) · Recruiter | Interview · InterviewDetails, Index, Export, Edit, Details, ExportDetails, RemoveCandidate, AddCandidates | _SelectionTable · matched selection, confirm | `id`, `cnic`, `applicationIds` | High · 06, 09, 18. Show interview number, linked ad, date, initial panel and CEO as a compact header. |
| [Interviewer directory](Views/Interviewer/Index.cshtml) · Recruiter | Interviewer · Index, Create, Edit, Delete | Shell · confirm | `id` | Medium · 18, 22. Lead with name and designation, group organization and department, then contact and CNIC. |
| [Interviewer record and access](Views/Interviewer/InterviewerForm.cshtml) · Recruiter | Interviewer · InterviewerForm, Index, SetPanelPassword, SetCeoAccess, Create/Edit | Shell · confirm | `interviewer_id`, `name`, `cnic`, `gender`, `designation`, `department`, `organization`, `hiring_date`, `cells`, `id`, `panelPassword`, `enabled` | High · 14, 21. Use labeled personal, employment and contact fields with Save/Cancel. |
| [Attendance](Views/Attendance/Index.cshtml) · Recruiter | Attendance · Index, Export, Save, Details, ExportDetails | _CandidateSearch · Tom Select, local search | `interviewId`, `interview_id`, `cnic`, `initial_status`, `status` | High · 06, 08, 18. Show selected interview and Export attendance above the roster. |
| [Evaluation ranking](Views/Evaluation/Index.cshtml) · Recruiter | Evaluation · Index, Export, Details, ExportDetails, Evaluate | _CandidateSearch · Tom Select, local search | `interviewId` | High · 08, 09. Keep interview selection, Show and legacy import visible. |
| [Recruiter score entry](Views/Evaluation/EvaluationForm.cshtml) · Recruiter | Evaluation · EvaluationForm, Export, ExportDetails, Evaluate, DeleteEvaluation, Save, Index | Shell · Tom Select, confirm | `evaluationId`, `interviewId`, `cnic`, `interview_id`, `interviewer_id`, `qualification_marks`, `experience_marks`, `administrative_marks`, `general_knowledge_marks`, `physical_appearance_marks`, `communication_marks`, `remarks`, `comments` | High · 08, 09, 21. Start with candidate, interview and any CEO decision lock. |
| [Interviewer access](Views/Panel/Login.cshtml) · Public | Panel · Login, Index | _Alerts · shared | `name`, `password` | Medium · 19, 22. Keep Back to recruiter, role, full-name guidance and password in a common login layout. |
| [Interviewer score sheet](Views/Panel/Index.cshtml) · Interviewer | Panel · Index, Login, Logout, Export, Profile | _CandidateSearch · save queue, Final save, alerts, Tom Select, confirm, local search | `interviewId`, `remarks`, `comments`, `interview_id, cnic, score.*` | Critical · 01, 02, 08. Keep assigned interview, back link and Sign out clear. |
| [Interviewer profile](Views/Panel/Profile.cshtml) · Interviewer | Panel · Profile, Index, ExportProfile | _CandidateProfileDetails · shared | Route / shared controls | High · 02, 14, 18. Show Back to evaluation, interview context and candidate identity first. |
| [CEO access](Views/Ceo/Login.cshtml) · Public | Ceo · Login, Index | _Alerts · shared | `name`, `password` | Medium · 19, 22. Use a concise role title, full-name and password labels, Back to recruiter and a consistent Sign in button. |
| [CEO evaluation and decision](Views/Ceo/Index.cshtml) · CEO | Ceo · Index, Login, Logout, Profile, UpdateRemarks, ChangeDecision, Decision | _Alerts, _CandidateSearch · Tom Select, confirm, local search | `interviewId`, `applicationId`, `remarks`, `expectedDecision`, `reason`, `decision`, `comments` | Critical · 03, 09. Keep assigned interview picker, View candidates, local search, back link and Sign out. |
| [CEO profile](Views/Ceo/Profile.cshtml) · CEO | Ceo · Profile, Index, ExportProfile | _CandidateProfileDetails · shared | Route / shared controls | High · 03, 14, 18. Show Back to CEO evaluation with selected interview, candidate identity and application ID, then the authorized profile export. |
| [Action log](Views/Audit/Index.cshtml) · Recruiter | Audit · Index | Shell · shared | `role`, `before` | Medium · 18, 20. Lead with role, Apply filter and UTC explanation. |
| [Unused exception scaffold](Views/Shared/Error.cshtml) · Inactive | Shared · Error | Shell · shared | Route / shared controls | Low · 22. Leave it inactive. |

### Shared and indirect contracts

- `_ViewStart` and `_ViewImports` supply default layout and tag helpers. Keep `_ValidationScriptsPartial` inactive. Keep `_Layout` and `_PanelLayout` separate. `_BackLink`, `_Alerts` and `_ConfirmDialog` retain navigation, TempData and original submitter semantics.
- `_SelectionTable` posts interviewer_ids and application_ids on create, applicationIds on roster addition. `_CandidateSearch` hides local results only. `_CandidateProfileDetails` allows recruiter-only Apply, Blacklist and RemoveBlacklist using id, advertisementId and reason.
- `_FilterRow` uses indexed Filters[i].Field, Operator and Value. Submitter-specific export shares the filter form. Panel requests use interview_id, cnic, score.* marks, remarks and comments, then interviewId for finalization. All POSTs retain the original token mechanism.

## Implementation by phase

Paths below are relative to `Views/` unless prefixed by `wwwroot/`. The inventory above describes the starting contracts and the plan. The [regression report](RECRUIT_PRO_UI_REGRESSION_REPORT.md) records the observed results and remaining limits.

### Phase 0 · Checkpoint and test environment

- Created this log and the working branch. Inspected both layouts, shared components, all role routes, the two application stylesheets, site script, project target and startup pipeline. The existing audit was the reference for the original behavior and priorities.
- Preserved the baseline sign-in, dashboard and scheduling references in temporary storage. Kept a separate MySQL test schema with reference values and generated test records. Tested sign-in and created the test account through the existing setup flow. The review database is separate from these tests.
- No tracked test project was available. The local browser checks run outside the repository. No test credentials, applicant files or build directories are part of the change.

### Phase 1 · Design system

- Changed `wwwroot/css/site.css` and `wwwroot/js/site.js`. A single light palette now applies to all roles. The initial accent preference control was removed following design review.
- Added `wwwroot/fonts/dm-sans-latin-wght-normal.woff2` and `wwwroot/fonts/DM-Sans-OFL.txt`. The variable font is served locally. System fonts cover unavailable glyphs. The theme stays light with the five supplied palette values and darker text variants. Feedback colors remain separate.
- Centralized typography, spacing, inputs, tables, buttons, alerts, dialogs, responsive rules and reduced motion. Tested the shared controls in isolation before applying them to page templates. CSS custom properties cannot be used in media conditions, so media thresholds are literal values.

### Phase 2 · Application shells and access

- Changed `Shared/_Layout.cshtml`, `_PanelLayout.cshtml`, `_BackLink.cshtml`, `_Alerts.cshtml`, `_ConfirmDialog.cshtml`, `_CandidateProfileDetails.cshtml`, `_CandidateSearch.cshtml` and `_SelectionTable.cshtml`. Added `Shared/_Brand.cshtml` and `Shared/_AccessArt.cshtml`.
- Changed `Authentications/Index.cshtml`, `Panel/Login.cshtml` and `Ceo/Login.cshtml`. Kept first-run setup, the role-specific sign-ins, return URL and sign-out endpoints. Added password visibility and persistent validation. The desktop sidebar opens by default. The mobile drawer restores focus and follows the breakpoint.
- Shared confirmation keeps the originating form, submit button and token. The cancel action receives focus first. Existing authentication and assignment checks still govern access.

### Phase 3 · Dashboard and directories

- Changed `Dashboard/Index.cshtml`, `wwwroot/css/Dashboard.css`, `Position/{Index,PositionDetails,PositionForm}.cshtml`, `Advertisement/{Index,AdvertisementDetails,AdvertisementForm}.cshtml` and the `Index.cshtml` views in Candidate, Interviewer and Interview.
- The overview labels match the queries for applications, eligible applications and unexpired advertisements. Directory search, exports, record links and removal actions remain separate. Application and position forms use labeled groups. The dashboard uses the existing counts and date context.

### Phase 4 · Candidate history and imports

- Changed `Candidate/{CandidateForm,CandidateDetails,Import,ImportPreview,ImportResult}.cshtml`, the shared profile, styles and script. Each education or employment group can be removed and restored in place. Controls are retained together, including optional values. Missing or whitespace-only row identifiers cannot silently remove a record. An unrecognized existing division needs explicit review.
- Separated blacklist restoration from ordinary status changes. The preview identifies valid, existing, duplicate, blocked, skipped and flagged rows. Confirmation follows the row review. The final counts are the importer’s results. Existing aliases, degree selections and tokens remain in the same form.
- Remaining limit for #10 is persisted disagreement between candidate status and blacklist membership. The view cannot safely reconcile those records.

### Phase 5 · Screening

- Changed `Screening/Index.cshtml`, `Screening/_FilterRow.cshtml` and shared CSS and JavaScript. Separated the advertisement, criteria, run progress, indexed filters, local search, evidence, HR decisions and calling sheet.
- Export preview uses saved eligibility and, when selected, the roster read from the existing interview details route. It withholds the number if the roster cannot be verified or rules have unapplied edits. Quick filters only change visibility.
- Completion presents an explicit refresh link. Dirty HR rows retain their values and navigation warns when edits would be lost. The model service was simulated locally for the progress test. Actual model quality remains outside this release.

### Phase 6 · Scheduling, attendance and recruiter evaluation

- Changed `Interview/{InterviewForm,InterviewDetails}.cshtml`, `Interviewer/InterviewerForm.cshtml`, `Attendance/Index.cshtml`, `Evaluation/{Index,EvaluationForm}.cshtml`, the shared search, selection and profile partials, CSS and script.
- Selected names and IDs can be reviewed before scheduling. Attendance shows changed rows inside and outside search. Password administration and CEO access retain independent submits. Evaluation views show attendance, HR status, draft-inclusive ranking, the recorded score count, per-evaluation status and CEO locks.
- Ranking receives an aggregate. The individual draft/final split is available in the existing detail view. Attendance policy differences remain as implemented by each role.

### Phase 7 · Interviewer and CEO portals

- Changed `Panel/{Index,Profile}.cshtml`, `Ceo/{Index,Profile}.cshtml`, shared confirmation, CSS and script. Each candidate owns one score group with accessible labels, total, feedback, recommendation and comments.
- Serialized saves keep a revision per row. Failure text persists until that row saves. Locked rows are excluded from editable counts. Finalization waits for queued changes and stops on failed retries. The server returns no finalized count, so the completion text directs users to verify persisted states.
- Decisions identify candidate, application and transition. Reversals explain the audit record and require a reason. The original form posts once with its existing concurrency field. A page return clears the submission guard. No decision retry is scheduled.

### Phase 8 · Audit, edge cases and verification

- Changed `Audit/Index.cshtml`, `Experience/Index.cshtml`, `LegacyImport/Index.cshtml`, `Dashboard/Status.cshtml`, the inactive `Shared/Error.cshtml`, shared navigation and the accessible table captions across modules. Created `RECRUIT_PRO_UI_REGRESSION_REPORT.md`.
- Clarified UTC and audit navigation, the legacy evaluation default, and the existing date calculation rules. Negative results remain visible with a warning. Checked responsive layouts, headings, selection counts, focus, palette consistency, role flows, browser responses and Release compilation. Kept long directory actions together and contained hidden Tom Select controls within the degree-mapping scroller. Rechecked all seven widths after both changes.
- No controllers, models, business or data access files, startup, dependencies, settings or database scripts changed. Future work needing a business decision is listed in the report. No commits or remote pushes were made.

### Design review · Unified palette and interface copy

- Removed the accent selector, its two partials and the preference script from recruiter, interviewer, CEO, login and status layouts. A prior browser choice no longer affects the interface. The physical appearance score on evaluation forms remains unchanged.
- Updated `wwwroot/css/site.css` and `wwwroot/css/Dashboard.css` to combine Stormy Teal for primary actions, Pearl Aqua for current and selected items, Alice Blue for the workspace, Almond Silk for contextual emphasis, and Tangerine Dream for calendar, navigation and section accents. Refined button, icon, field, selection, dialog, detail, progress and save feedback. Retained reduced motion.
- Added `Shared/_ReviewSelector.cshtml` for attendance, evaluation and screening. It uses records already supplied by each view model. Users can search a position or date or follow a direct link. Duplicate position/date pairs include the ID for clarity. The picker keeps the original GET parameters.
- Reviewed the visible text in all role templates, reusable controls and JavaScript confirmations. Position names and dates lead the options. Identifiers in confirmations and references have descriptive labels. Improved singular counts, blank values, salary and age ranges, status names, date formats, import instructions and navigation labels. Workbook contents remain under the existing report generator.

# Recruit Pro · UI/UX and technical audit

**Decision document for the recruitment team** · 22 December 2026 · [main at da0cc60](https://github.com/saadbinfahadmahmood-tech/RecruitPro/commit/da0cc608a375a8f1f1d4e3fa582d3798ca017f5d) · Analysis only

[Scope and evidence](#2-project-overview) · [Feature inventory](#6-complete-feature-inventory) · [Priorities](#9-identified-issues-and-priorities) · [HTTP contracts](#12-api-integration-inventory) · [Preservation](#14-backend-preservation-strategy) · [Page proposals](#16-page-by-page-redesign-recommendations) · [Design system](#17-recommended-design-system) · [Delivery plan](#19-implementation-roadmap) · [Regression tests](#21-testing-strategy)

## 1. Executive summary

**Keep the Razor application and redesign the work recruiters perform most often.** Start by making navigation visible, giving lists one primary action and making the current candidate, advertisement and interview obvious throughout a task. The most consequential defects concern what users believe has been selected, saved, exported or finalized.

**At a glance.** The audit covers 15 controllers, 94 actions, 46 Razor files and 34 database objects. The audit ranks 3 findings critical, 12 high, 7 medium and 1 low. The critical findings concern panel finalization, matching saves to candidates and confirming CEO decisions. Two additional high-priority findings were reproduced in isolated calculations. Negative day values and dates beyond a requested cutoff can affect the interpretation of experience.

| Decision | Evidence | Recommended first change |
|---|---|---|
| Protect the meaning of decisions | HR eligibility, panel recommendation and CEO outcome have different identifiers, permissions and persistence rules. The panel finalization query skips pending recommendations. | Display each state separately. Show which rows still need work after a save. |
| Make counts and scope trustworthy | The review database has 32 candidate records and 2 applications. “Total Applicants” counts application rows. A shortlist search hides rows locally while the calling sheet uses submitted filters. | Name the unit, show the visible count, and state export scope immediately beside the action. |
| Preserve data through form changes | Editing a candidate replaces child collections in a transaction. Hiding a control by disabling it can remove a value from the posted arrays. | Protect complete row groups, form field names and postbacks before moving markup. |
| Reuse the present stack | 33 active page templates, shared layouts, a native confirmation dialog, searchable selects and CSS variables already exist. | Clarify confirmations first, then pilot the common shell, dashboard and list controls. Move to forms, screening and multi-role decisions only after contract checks pass. |

No redesign, dependency installation, application build, migration or data-changing exercise was performed for this audit. Implementation awaits explicit approval. The critical priorities below describe the cost of getting a workflow wrong. They do not assert that a real hiring decision or record was lost.

## 2. Project overview

Recruit Pro is a staff-facing recruitment management application. A recruiter defines a position, records an advertisement, creates or imports candidates, associates applications with advertisements, decides eligibility and schedules an interview. Interviewers submit scores. An assigned CEO reviews a qualifying subset. The recruiter can inspect outcomes, history and workbooks.

**Evidence key**

- **Observed** means an anonymous browser or HTTP check, an in-memory asset check, or a read-only query against the existing local review database during this audit.
- **Prior run** means an authenticated HTTP result from the preceding setup on this same commit and local review service. A successful page response establishes reachability only.
- **Source** means a traced Razor, JavaScript, controller, service, SQL or model path. It establishes implementation and identifies risks. A source trace cannot demonstrate a successful save.
- **Proposal** marks future design and testing work. Predicted narrow-screen problems on protected pages require visual validation.

The review server at `http://localhost:5273` was already running. Its temporary .NET 10 build used the checked-out C# and the repository's generated Razor sources. All 46 Razor source documents were compared with build metadata in the preceding setup. The system `dotnet` command currently lists no SDK. The local review database was prepared **before** this audit from the earlier schema, the three upgrade scripts and local compatibility additions. It is a sample environment. No production state is inferred.

## 3. Technology stack

| Layer | Finding and evidence |
|---|---|
| Solution | [Recruit Pro.slnx](Recruit%20Pro.slnx) contains one [SDK web project](Recruit%20Pro.csproj). C#, `net10.0`, nullable references and implicit usings enabled, root namespace `Recruit_Pro`. |
| Web | ASP.NET Core MVC, Razor views, MVC tag helpers, cookie authentication, authorization policies, anti-forgery filter and rate limiter. [Program.cs](Program.cs) registers services and the conventional route. |
| Presentation | HTML forms, CSS Grid/Flexbox, native dialog, details, progress and templates, vanilla JS, Fetch and FormData. Tom Select **2.5.2** is loaded by both shared layouts. Google Fonts supplies DM Sans and Syne with system fallbacks. |
| Data | MySQL **8.0.45** observed on the local review instance. Direct MySqlConnector **2.6.2**, DataTable/DataRow, parameterized commands and explicit transactions. No ORM context or generated migration pipeline was found. |
| Workbooks | ClosedXML **0.105.1**. The committed `obj/project.assets.json` also lists ClosedXML.Parser 2.0.0, DocumentFormat.OpenXml and Framework 3.1.1, ExcelNumberFormat 1.1.0, RBush.Signed 4.0.0, SixLabors.Fonts 1.0.0 and System.IO.Packaging 8.0.1. This is the recorded restore graph. |
| Other bundled files | Bootstrap **5.3.3**, jQuery **3.7.1**, jQuery Validation **1.21.0**, unobtrusive validation **4.0.0** are present under `wwwroot/lib`. The layouts load Tom Select and the project assets. The validation partial has no located caller. Bootstrap-like class names alone do not establish a loaded Bootstrap runtime. |
| Integration | Typed HttpClient for Ollama, server-side structured model responses and a hosted in-memory work queue. No browser model API key is needed. |
| Build and tests | No tracked npm manifest, SPA build pipeline, test project, browser test suite or CI workflow found. Generated files, vendor source maps and the sample workbook provide no automated regression coverage. |

## 4. Project directory structure

The checkout has **343 tracked files**. This tree groups generated and vendor files by directory. Sections 6, 10, 12 and 16 index the application modules, layouts, controller methods and page files individually.

```text
Recruit Pro/
├── Recruit Pro.slnx, Recruit Pro.csproj, Recruit Pro.csproj.user
├── Program.cs, SqlHelper.cs
├── appsettings.json, appsettings.Development.json
├── CHANGES.md, UPGRADE-README.md
├── Properties/launchSettings.json
├── Controllers/                         15 MVC controllers
├── Business Logic Layer/                17 services, helpers and processing classes
├── Data Access Layer/                   11 DAL files
├── Database/                            README.md and three SQL upgrades
├── Models/                              22 model and view-model files
│   └── enums (for handling lookups)/    six numeric lookup contracts
├── Views/
│   ├── _ViewImports.cshtml, _ViewStart.cshtml
│   ├── Advertisement/  Attendance/  Audit/  Authentications/
│   ├── Candidate/  Ceo/  Dashboard/  Evaluation/  Experience/
│   ├── Interview/  Interviewer/  LegacyImport/  Panel/  Position/
│   ├── Screening/                       includes _FilterRow.cshtml
│   └── Shared/                          layouts, partials, Error and scoped CSS
├── wwwroot/
│   ├── assets/Recruit Pro.png
│   ├── favicon.ico
│   ├── css/site.css, css/Dashboard.css, js/site.js
│   ├── templates/Candidate_Import_Sample.xlsx
│   └── lib/
│       ├── bootstrap/dist/{css,js}, tom-select/
│       └── jquery/dist/, jquery-validation/dist/, jquery-validation-unobtrusive/dist/
├── bin/Debug/net10.0/                   checked-in application binaries and manifests
├── obj/                                 restore graph, generated build metadata
│   └── Debug/net10.0/                   compressed, ref, refint and scopedcss/
│       └── scopedcss/                   bundle, projectbundle, Views/Shared
└── .vs/                                 ProjectEvaluation and Recruit Pro.slnx/
    └── Recruit Pro.slnx/                config, DesignTimeBuild, FileContentIndex, v18
```

- `Properties/launchSettings.json` defines HTTP 5273 and HTTPS 7209 plus HTTP 5273, both Development. The user project selects the HTTPS profile. Settings cover logging, hosts, `ConnectionStrings:DefaultConnection` and Ollama. The first-recruiter setup key is supplied separately. No connection value or credential is reproduced.
- `Models/` contains `Recruiter.cs`, `Position.cs`, `Qualification.cs`, `Experience.cs`, `Advertisement.cs`, `Application.cs`, `Candidate.cs`, `Candidate_Experience.cs`, `Candidate_Qualification.cs`, `Candidate_Interview.cs`, `Interview.cs`, `Interviewer.cs`, `Interview_Evaluation.cs` and `Evaluation_Score.cs`. Supporting types live in `ViewModels.cs`, `CandidateImport.cs`, `LegacyImportResult.cs`, `CeoEvaluation.cs`, `SelectionTable.cs`, `ScreeningFilter.cs`, `ScreeningReview.cs` and `ScreeningRun.cs`. Lookup enums are listed in section 13. Their filenames match their enum names.
- [Database/README.md](Database/README.md) and [UPGRADE-README.md](UPGRADE-README.md) describe upgrade assumptions. [CHANGES.md](CHANGES.md) describes an earlier state. Use the current action and DAL code to resolve differences. The historical base dump is outside this checkout.
- The Git metadata directory is local repository state. The generated `.vs`, `bin` and `obj` trees include machine-specific material. Target source assets and templates for any approved work.

## 5. Architecture analysis

```mermaid
flowchart LR
  B[Browser and Razor forms] --> M[ASP.NET Core MVC]
  M --> A[Authorization and action filters]
  A --> C[Controllers]
  C --> S[Recruitment services]
  C --> D[Data access layer]
  S --> D
  C --> V[Razor views and shared partials]
  V --> B
  V -->|Some lookup reads| D
  D --> H[SqlHelper and MySqlConnector]
  H --> Q[(MySQL)]
  S --> W[ClosedXML workbooks]
  S --> R[ScreeningRuns]
  R --> O[OllamaClient]
  R --> D
```

The main boundary is a **server-rendered document and its next form submission**. A controller builds a model, commonly adds ViewBag or ViewData, then returns a Razor document, a redirect with TempData, a file, a status response or a small JSON response. Most interactions replace the document. The panel score sheet and screening progress are the important asynchronous exceptions.

Seven templates perform direct DAL reads. Re-rendering a partial can fetch more data. A visual refactor can also change what gets submitted through form ownership, control order, submitter selection or disabled state. Those contracts deserve the same attention as a URL.

**State ownership**

| Owner | Examples | Redesign constraint |
|---|---|---|
| Request and URL | `search`, `interviewId`, `advertisementId`, `runId`, `cnic`, `role`, `before`, source context | Keep deep links and the server's return path. Avoid adding personal data to new URLs. |
| Server-rendered state | Model, ViewBag lookup lists, ViewData back links, TempData alerts and conditional read-only flags | Preserve redisplayed input and consume messages once. |
| Browser memory | Hidden list rows, checked items, modal handler, enhanced select state, pending saves and progress timers | Recompute after row changes. Document reload can discard unsaved values. |
| Server memory and temporary storage | Per-owner jobs, progress snapshots, staged XLSX files, protected tokens | A refresh, expiry or restart can invalidate intermediate work. Never replay a write automatically. |
| Persistent data | Profiles, application eligibility, history, evaluations, decisions and audit rows | The server remains authoritative for permission, identity, validation, transitions and locks. |

## 6. Complete feature inventory

The tables below work together. This section follows user tasks, section 12 specifies every action and payload, and section 16 maps controls to individual templates. **Fully functional** applies only to the exact path exercised. **Partially functional** means a verified subset works and a limitation is identified. **Broken** requires a reproducible failure of the stated behavior. **Unable to verify** denotes an implemented path with insufficient runtime evidence. **Not implemented** denotes an absent capability. No independent **UI implemented but backend integration missing** case was established. A disabled service and a different export scope have existing handlers.

**Coverage.** Of 27 scoped workflows and checks, four passed the stated test, five have a working subset with a limitation, one has a reproduced failure, and 17 remain unverified end to end. The final row groups capabilities absent from this project. These figures describe test coverage and are unsuitable as a product reliability percentage.

| User task and current workflow | Frontend → dependency | Classification and limit |
|---|---|---|
| Arrive anonymously, follow recruiter, interviewer and CEO links and return | `Authentications/Index`, `Panel/Login`, `Ceo/Login` → cookie challenges and login GETs | **Fully functional** for role navigation and observed redirects. |
| Recruiter login, preserve local destination, sign out | Login form and header → `Authentications`, `RecruiterDAL`, `PasswordHasher` | **Unable to verify** as a full cycle. Prior run verified login and dashboard. Logout and invalid credentials were not exercised. |
| Create first recruiter with operator setup key | Conditional form → `Register` and `TryInsertFirstRecruiter` | **Unable to verify**. Existing recruiter hides first-run branch. No general recruiter creation screen. |
| Check operational counts and create records | Dashboard and three quick links → `DashboardDAL` and create forms | **Partially functional**. Prior page load succeeded. Labels obscure units and date scope. |
| Find a job, view requirements, create, edit or delete | `Position` list, details, form → `PositionDAL`, `QualificationDAL` | **Unable to verify** writes. Prior list and detail loaded. City lookup can skip unmatched names and return a warning inside success text. |
| Create a posting record and inspect applicants | `Advertisement` → position lookup, `AdvertisementDAL`, `ApplicationDAL`, `InterviewDAL` | **Unable to verify** writes. Prior list and detail loaded. Expiry and criteria are stored internally. No publishing integration located. |
| Search people, view profile, edit phones, education and experience | `Candidate` and shared profile → `CandidateDAL`, `QualificationDAL` | **Unable to verify** end to end. Prior list loaded. Save replaces child collections. |
| Link person to ad, block or restore applications | Profile Apply, Blacklist and Remove forms → `ApplicationDAL`, `CandidateImportDAL` and `CandidateDAL` | **Unable to verify** writes. Duplicate and blacklist checks exist. Editing profile status can diverge from blacklist membership. |
| Track each application through eligibility, interview and outcome | Ad applicants, profile history, screening, interview and evaluation → application, roster and evaluation DALs | **Partially functional** as a cross-page workflow. Separate views share IDs. Returning from a profile can lose the prior filter or source page. |
| Download candidate input example | `Candidate/Import` → static XLSX link | **Fully functional** for asset retrieval and readable first-sheet headers. Importing its rows was outside this check. |
| Preview, reconcile degrees, confirm and review per-row import results | Three candidate import views → `CandidateExcelImporter`, `DegreeMatcher`, `DegreeClassifier`, `CandidateImportDAL` | **Unable to verify** processing. Local file staging and database writes excluded. Existing candidate handling and per-row commits differ from legacy import. |
| Restrict a shortlist by field and compare applicant evidence | `Screening/Index`, `_FilterRow`, `site.js` → `Filter` and `ScreeningFilters` | **Partially functional**. Predicate verified for sample conditions. Local chips and search leave the server count and export scope intact. |
| Start intelligent screening, poll progress, inspect assessments | `Run` and `Progress` → `ScreeningRuns`, `AdvertisementScreening`, `OllamaClient`, `ApplicationDAL` | **Unable to verify**. Ollama disabled in review. Run can appear enabled with an unavailable configuration. |
| Set HR decision and comment for one application | Row form → `Screening/SetEligibility` → `UpdateEligibility` and transactional audit | **Unable to verify** writes. Saving redirects to the advertisement and may discard unrelated unsubmitted edits or filtering. |
| Invite eligible applicants, assign panel and CEO, edit roster | `Interview` wizard and details, shared selection table → `InterviewDAL` and `CeoDAL` | **Partially functional** in review. List reachable previously, zero CEO accounts prevents a new valid schedule until configured. No schedule was submitted. |
| Maintain interviewer directory, password and CEO entitlement | `Interviewer` list and edit → `InterviewerDAL`, `CeoDAL` | **Unable to verify** writes. Credential and access forms are separate from profile save. |
| Record attendance and inspect changes | Interview selection and roster → `Attendance/Save` and `InterviewDAL.UpdateAttendance` | **Unable to verify** writes. Prior page loaded. Search hides rows but retains their posted values. |
| Inspect rank, enter or delete panel marks as recruiter | `Evaluation/Index` and `Evaluate` → `InterviewDAL`, `CeoDAL` | **Unable to verify** persistence. Prior index loaded. Score total tested. Averages include drafts and recruiter save requires presence. |
| Interviewer signs in, opens assigned roster, reads profile, saves and finalizes | `Panel` views and inline Fetch → `PanelCredentials`, assignment checks and `InterviewDAL` | **Unable to verify** authenticated use. No password-enabled interviewer in review. Finalization can succeed with pending rows. |
| CEO opens unanimously recommended profiles, records or revises a decision | `Ceo` views → `CeoDAL` and audit | **Unable to verify** authenticated use. No enabled CEO. Changes require a saved decision, expected state and reason. |
| Calculate work history with keyword and overlapping jobs | `Experience/Index` → `ExperienceCalculator.Calculate` | **Fully functional** for the isolated overlapping-period and keyword example in section 7. Other calendar boundaries need regression coverage. |
| Calculate experience through a past cutoff | Date input → `MakePeriod` and `Calculate`, also used by screening | **Partially functional**. The cutoff supplies missing end dates. Explicit end dates later than the cutoff can still count, even for a job starting after it. |
| Quick calculation across a short month | Same page → `MakePeriod` and `Difference` | **Broken** for the tested month-end interval. A negative day component is returned. |
| Download legacy templates, preview, commit related historical records | `LegacyImport/Index` → `LegacyWorkbook`, `LegacyImporter` and data protection | **Unable to verify** workbook round trip. Prior index loaded. Template selection, stable keys and transaction rules are implemented. |
| Export lists, applicant records, calling sheets, attendance, profiles and evaluations | Feature-specific buttons → `ExcelExporter` and `RecruitmentReports` | **Unable to verify** generated file contents. Audited reads deliberately excluded. See section 12 for coverage and scope. |
| Filter activity by actor role and page backward | `Audit/Index` → `AuditTrail.Read` | **Unable to verify** paging. Prior page loaded. Viewing the log also records an event. |
| Recover from a missing resource | `Dashboard/Status` with status code → role-independent error view | **Fully functional** for direct 404 response. Recovery navigation excludes a CEO-specific link. |
| Resume file storage, parsing or viewer, outbound job boards, public applications, calendar sync, email/SMS notifications, account recovery, recruiter team invitations, user settings, configurable pipeline board, dedicated analytics workspace | No corresponding route/form/service found in this checkout | **Not implemented**. Structured profile export, internal advertisements, inline notices, portal access and six aggregate counts are the related existing capabilities. These gaps are outside the redesign. |

## 7. Functional verification results

| Evidence | Exact check | Result |
|---|---|---|
| Observed · HTTP | Anonymous GET `/`, `/Candidate`, `/Screening`, `/Interview` with redirects disabled | 302 to recruiter login with the corresponding encoded return URL. `/Panel` and `/Ceo` each returned 302 to their own login. |
| Observed · browser | Recruiter → interviewer → back to recruiter → CEO. Read headings, accessible labels, navigation and control bounds. | Three forms presented their expected role, identity input, password and submit control. Recruiter email had initial focus. No submission occurred. See section 18. |
| Observed · HTTP | `/Authentications/Index`, `/Panel/Login`, `/Ceo/Login`, `/css/site.css`, `/js/site.js`, `/assets/Recruit%20Pro.png` | 200 for each. `/Dashboard/Status?code=404` returned 404. No fault was triggered to test the production exception pipeline. |
| Observed · asset | `/templates/Candidate_Import_Sample.xlsx` and local ZIP/XML header inspection | HTTP 200, 6,524 bytes. Three XML row elements, 86 header cells including all six required headers. No sample-person values reproduced. |
| Observed · database | Existing review instance, explicit read-only transaction. Inspected schema, constraints and aggregate counts only. | 32 base tables, 2 views, 32 candidates, 2 applications, 2 interviews, 0 CEO accounts and 0 interviewers with a populated password hash. |
| Observed · pure C# | Loaded the existing review assembly into memory. Six marks 10, 10, 15, 5, 5 and 5. Application 125 with remarks “Sample import”, tests ID ≥ 125 and remarks contains “other”. | Total 50. All returned false, any returned true. Invalid mode was rejected. 60 registered fields. No application host or data access was needed for these checks. |
| Observed · pure C# | Synthetic Recruiter jobs 1 Jan–1 Apr and 1 Mar–1 Jun 2026 with keyword `recruit`. Tested `Difference` separately. | Merged result 5 months. 1 Jan–1 Feb 2026 returned one month. **31 Jan–1 Mar 2025 returned 0 years, 1 month, −2 days**. Reproduce using `ExperienceCalculator.cs` lines 9–32. |
| Prior run · authenticated | Recruiter login followed by `/`, `/Candidate`, `/Advertisement`, `/Position`, `/Position/Details/1`, `/Advertisement/Details/1`, `/Interview`, `/Interviewer`, `/Attendance`, `/Evaluation`, `/Experience`, `/LegacyImport`, `/Audit`, `/Screening` | All returned 200 on the current source build against the prepared review database. This predates the audit. Most of these are entry states with no selected record. |

**Additional cutoff test.** With the same two dated jobs and keyword above but `asOf` changed to 1 Feb 2026, the calculator returned two periods and **five months** again. A single open-ended job starting 1 Jan 2026 returned one month as of 1 Feb. This establishes how end dates are treated. It does not establish the intended hiring policy.

**Why the audit stopped before submitting a form.** [AuditTrail.cs](Business%20Logic%20Layer/AuditTrail.cs#L33) records POSTs except `Screening/Filter`, as well as exports, portal profiles, candidate details and the audit viewer. Even a login attempt can write an audit row. Upload previews also stage files. The audit used anonymous read paths, in-memory synthetic inputs and aggregate SQL. No role credentials, session material, applicant data, test workbooks or standalone images were saved.

## 8. Current UI/UX assessment

**Visual language.** The application already has a coherent palette. A `#191B30` sidebar, `#4338CA` primary actions, `#F4F5F9` canvas, white surfaces and `#1C2035` body text support a restrained recruitment tool. DM Sans body text is 16px at the default root size. Syne headings range from roughly 26–38px for H1 and 22–31px for H2. Most recruiter pages start at H2, while dashboard and CEO views start at H1. The visual weight of large titles and repeated bordered surfaces competes with record names and decision states.

**Composition.** `site.css` defines 8/12/20px radii, two shadow levels, a 15.5rem sidebar, sticky top bar and 1,600px maximum content width. `Dashboard.css` auto-fits up to three statistic columns and shows six 44px icon tiles plus an action card. Inline SVGs are used for most navigation entries. Legacy import and the log have text-only links. A menu glyph, inline SVG and plain “x” controls mix three interaction styles.

**Interaction quality.** Keyboard focus outlines, Escape and focus restoration in navigation, accessible region wrappers, native confirm dialogs, server alerts and the screening progress bar are useful foundations. More attention is needed where a single control affects hidden records, where the whole page reloads after one row changes, and where server success has a narrower meaning than the message.

**Source inventory.** Across 46 Razor documents, literal source occurrences include 52 form tags, 72 button tags, 116 anchors, 137 inputs, 35 selects, 13 textareas, 25 tables, 15 confirmation attributes and one shared dialog. Counts include conditional branches, hidden inputs, template and script strings and repeated partial definitions. A single template row may render hundreds of controls. There are 99 `style=` occurrences, three candidate import style blocks and four inline script blocks. This makes common density, spacing and feedback changes difficult to predict.

**Contrast spot checks.** Calculated from the declared sRGB values on white. Indigo primary text or a white label on indigo is about 7.90:1. The control border `#C6CCDA` is 1.61:1, and warning text `#B36B00` in import views is 4.18:1. Improve the default control boundary and small warning text. These measurements cover the specified pairs only.

## 9. Identified issues and priorities

**Critical** means potential wrong-record or consequential decision error. **High** means likely interruption, misleading feedback or lost work. **Medium** means repeated friction or accessibility cost. **Low** means a localized consistency issue. Except for explicit runtime evidence in section 7, these are source-based findings and predicted user impacts.

| ID · priority | Current behavior and evidence | Recommendation and acceptance signal |
|---|---|---|
| 01 · Critical | An interviewer sees “Final save completed” after an empty 200. The server only finalizes existing rows marked Recommended or NotRecommended. A pending or unentered row can still prevent CEO review. [Panel view](Views/Panel/Index.cshtml#L75) · [FinalizePanelSheet](Data%20Access%20Layer/InterviewDAL.cs#L316) | State how many locally visible recommendations are pending before confirming. After a successful response say the request completed. Only assert exact persisted counts if the server supplies them. Test zero eligible rows. |
| 02 · Critical | The 13-column panel grid separates a name from six inputs and a recommendation. Inputs are named by technical field alone. One “Saved” message may follow a different row's failure. [Panel view](Views/Panel/Index.cshtml#L14) · [queue](Views/Panel/Index.cshtml#L64) | Pin or repeat candidate identity for each group, provide candidate-specific labels and independent save/error indicators. A failure must remain visible after another row saves. |
| 03 · Critical | CEO decision and reversal confirmations are generic. The selected candidate and transition are outside the dialog. A reversal changes the roster outcome and hiring date and records the reason in the action log. [CEO view](Views/Ceo/Index.cshtml#L94) · [CeoDAL](Data%20Access%20Layer/CeoDAL.cs#L190) | Include candidate, application and old → new state in the confirmation. Explain the reason will be logged. Confirming must submit exactly one original form with `expectedDecision`. |
| 04 · High | The shortlist count comes from the server. Quick search and eligibility buttons hide DOM rows only. Calling-sheet export takes advanced filters, roster and Eligible only, which defaults to checked. [Screening view](Views/Screening/Index.cshtml#L66) · [export](Controllers/ScreeningController.cs#L107) | Distinguish “visible here” from “included in export”. Show selected interview and rules beside Export. A user searching for one person must know that other records can be exported. |
| 05 · High | HR decisions post one row and redirect. Poll completion calls `location.reload()`. In-progress comments elsewhere, local filters and scroll position can disappear. [SetEligibility](Controllers/ScreeningController.cs#L134) · [poller](wwwroot/js/site.js#L344) | Track unsaved controls in memory, prompt or defer refresh and restore safe view context. Verify two edited rows plus an arriving completion event. |
| 06 · High | Every eligible candidate is initially selected for a new interview. Search changes visibility only. Select-all operates on visible rows while the summary counts the whole set. [InterviewForm](Views/Interview/InterviewForm.cshtml#L37) · [selection JS](wwwroot/js/site.js#L135) | Keep the existing default. Show total, visible and selected outside the filter. Summarize all invitees before submission. Apply similar disclosure to attendance saves. |
| 07 · High | Candidate education and work rows depend on placeholders, repeated fixed widths and an immediate “x”. The DAL replaces the entire child set. [CandidateForm](Views/Candidate/CandidateForm.cshtml#L102) · [UpdateCandidate](Data%20Access%20Layer/CandidateDAL.cs#L321) | Give rows visible labels, row-specific removal and an undo opportunity before submission. Verify unchanged children survive a one-field edit and a validation redisplay. |
| 08 · High | Recruiter marks require Present. The interviewer route checks assignment and roster membership. Its view does not show attendance. Recruiter save also distinguishes draft vs final differently. [Evaluation](Controllers/EvaluationController.cs#L80) · [Panel](Controllers/PanelController.cs#L113) | Explain each role's actual rule and state in context. Show a link to attendance for the recruiter. Any change to permission or presence requirements needs a business decision. |
| 09 · High | Evaluation counts and averages include drafts. CEO eligibility specifically requires unanimous final recommendations and complete scores. Recruiter marks table omits draft/final status. [InterviewDAL](Data%20Access%20Layer/InterviewDAL.cs#L72) · [CeoDAL](Data%20Access%20Layer/CeoDAL.cs#L10) | Label the average's population. Expose each available evaluation status and the difference between evaluated and ready for CEO. Avoid guessing eligibility from rank. |
| 10 · High | A blacklisted profile's edit form also offers Active/Inactive. Profile update writes `candidate.status`. Application blocking checks both status and `blacklisted_candidates`. [CandidateForm](Views/Candidate/CandidateForm.cshtml#L84) · [blacklist check](Data%20Access%20Layer/CandidateImportDAL.cs#L140) | Explain the dedicated restoration workflow and surface the current limitation. Backend reconciliation for already-divergent records is a separate decision. |
| 11 · High | Candidate and legacy import both use preview/commit language, but one can partially succeed and remember degree aliases, while the other commits a validated batch. The candidate Confirm button precedes row details. [ImportPreview](Views/Candidate/ImportPreview.cshtml#L128) · [LegacyImporter](Business%20Logic%20Layer/LegacyImporter.cs#L22) | Show what will change, which rows will be skipped and which choices persist. Place the final action after or beside the review summary. Include limits and retry guidance. |
| 12 · High | A blank legacy evaluation status defaults to Final in the importer. The database guide discusses reviewing historical blank statuses before they qualify. [Importer](Business%20Logic%20Layer/LegacyImporter.cs#L432) · [guide](Database/README.md) | Explain the current default when preparing a workbook. Decide policy separately. Test a blank cell with a positive recommendation and compare with pre-existing NULL status. |
| 13 · High | **Reproduced** negative day component on a short-month boundary. The calculator borrows the previous month's length once. [ExperienceCalculator](Business%20Logic%20Layer/ExperienceCalculator.cs#L9) | Flag anomalous durations for review. Agree calendar semantics and correct the calculation only in an approved backend task. Do not silently clamp or recalculate it in JS. |
| 14 · High | Desktop navigation starts hidden every fresh render. The sticky top bar highlights Sign out. Dashboard “Back” returns to login. Candidate links from attendance go back to interview details, and links from evaluation omit the source context. [Layout](Views/Shared/_Layout.cshtml#L114) · [back link](Views/Shared/_BackLink.cshtml) · [JS](wwwroot/js/site.js#L8) | Show grouped desktop navigation and explicit parent destinations. Retain a single reachable sign-out action. Test list → detail → return at all widths. |
| 15 · High | **Reproduced** the same five-month total when the selected “As of” date was moved to 1 Feb 2026. The calculator uses that date for a missing end only. The second job starts in March. Screening also calls this helper for totals. [Calculator](Business%20Logic%20Layer/ExperienceCalculator.cs#L33) · [filter](Business%20Logic%20Layer/ScreeningFilters.cs#L90) · [screening evidence](Business%20Logic%20Layer/AdvertisementScreening.cs#L114) | Explain the current meaning of the date. Confirm whether all durations should stop at the requested date. Treat any cutoff correction and assessment of past decisions as a separate business task. |
| 16 · Medium | “Total Applicants” counts applications. “Open Advertisements” checks expiry only. “Shortlisted” counts eligible application rows. [DashboardDAL](Data%20Access%20Layer/DashboardDAL.cs#L15) | Use Applications, Unexpired advertisements and Eligible applications. Avoid implying unique people, active publication or conversion rates. |
| 17 · Medium | Even when Ollama is disabled or criteria are empty, Run is disabled only by an unfinished progress object. A prerequisite failure consumes a postback. [Screening view](Views/Screening/Index.cshtml#L23) | Show the blocker beside Run using available model values with a route to edit criteria. Preserve the service's server-side checks. |
| 18 · Medium | Position qualifications expose a manual filter and Ctrl-click hint while Tom Select builds its own search. The manual filter hides original option nodes. [PositionForm](Views/Position/PositionForm.cshtml#L100) | Use one search surface for enhanced mode and a working native fallback. Verify multiselect restoration after errors. |
| 19 · Medium | Nineteen regions share the label “Results table”. Attendance selects lack row-specific names. Repeated action links and danger confirmations often omit identity. [Attendance](Views/Attendance/Index.cshtml#L55) · [profile](Views/Shared/_CandidateProfileDetails.cshtml#L26) | Associate regions with visible headings and name controls with candidate or record context. Test keyboard traversal, screen-reader landmarks and cancellation focus. |
| 20 · Medium | Import warnings and control borders have weak contrast. Repeated local style blocks override shared spacing. The 34px small button leaves little room for touch. [Styles](wwwroot/css/site.css#L212) · [preview](Views/Candidate/ImportPreview.cshtml#L15) | Move common tokens to shared CSS, strengthen boundaries and use larger touch targets. Check error, hover, focused, disabled and selected states individually. |
| 21 · Medium | Full record collections are filtered after loading. Candidate list fetches phone numbers for each row. The panel loads assignment/evaluations in loops. [CandidateDAL](Data%20Access%20Layer/CandidateDAL.cs#L30) · [Panel](Controllers/PanelController.cs#L61) | Measure before adding more data. Prioritize scanability and render existing data once. True paging and batched data reads are backend work. |
| 22 · Medium | Validation sometimes returns a populated form, sometimes redirects and some generic errors end with a trailing colon. The meaningful city warning is nested in success feedback. [Position](Controllers/PositionController.cs#L49) · [Interview](Controllers/InterviewController.cs#L120) | Use error summaries, visible field hints and focus management. Keep existing server messages. Retaining values across redirects may require separate server support. |
| 23 · Low | Mixed singular/plural navigation, Login/Sign in, Close/Closed, inconsistent icon presence and a missing CEO recovery link create small detours. [Position form](Views/Position/PositionForm.cshtml#L90) · [status](Views/Dashboard/Status.cshtml) | Standardize display labels, keep underlying values and add the existing CEO route to role recovery. |

## 10. Frontend architecture

### Shared rendering and behavior

| File under `Views/` unless stated | Contract to preserve |
|---|---|
| `_ViewStart.cshtml`, `_ViewImports.cshtml` | Default `_Layout`, namespaces and MVC tag helpers. `Authentications/Index` is standalone. |
| `Shared/_Layout.cshtml` | 12 module destinations, current controller indication, logo, Menu, Close, scrim, Sign out POST, back link, alerts, body, confirmation and optional Styles/Scripts sections. |
| `Shared/_PanelLayout.cshtml` | Interviewer, CEO and status shell, `LoginPage` styling switch, confirmation dialog, optional Scripts. Alerts are included by individual views where needed. No recruiter sidebar. |
| `Shared/_BackLink.cshtml` | Reads `BackController`, `BackAction`, `BackLabel`, `BackRoute`, then uses controller/action defaults. Candidate detail reads `screeningAdvertisementId` or `sourceInterviewId` directly from query. |
| `Shared/_Alerts.cshtml`, `_ConfirmDialog.cshtml` | Success/Warning/Error TempData with status/alert roles and optional dismissal. Dialog uses `method=dialog`, Cancel autofocus, Confirm, Escape, submitter-aware `requestSubmit` and a special button-click branch for Final save. |
| `Shared/_CandidateProfileDetails.cshtml` | Shared demographics and five history tables. `ReadOnlyCandidate` suppresses recruiter actions and internal links for both portal profiles. Preserve all existing scope checks and conditional rendering. |
| `Shared/_CandidateSearch.cshtml` | Search label, controlled list ID and derived `-empty` live region. Name, application ID and CNIC including contiguous 13 digits. Used by attendance, evaluation, panel and CEO. |
| `Shared/_SelectionTable.cshtml` and `Models/SelectionTable.cs` | Caller-supplied field name, selected rows, matching-only checkbox, mixed state, sticky header, count, keyboard-accessible scrolling and empty message. |
| `Screening/_FilterRow.cshtml` | Field/group metadata, type-aware operator, value and Remove. JS creates indexed names. Preserving names through deletion/reordering is essential. |
| `Shared/_ValidationScriptsPartial.cshtml`, `Shared/_Layout.cshtml.css` | Validation library references and older scoped scaffold CSS. No active partial reference or scoped bundle link found in the current shells. Do not assume either controls current validation or colors. |

**JavaScript responsibilities.** [site.js](wwwroot/js/site.js) lines 1–54 handle responsive nav, scrim, `inert`, Escape, focus return and history restoration. Lines 56–117 handle dismissal, confirmations and removing an empty list search from the URL. Lines 120–199 handle matching-row selection and local shortlist filtering. Lines 201–275 enhance `select[data-searchable]`, place a body-mounted dropdown and initialize or destroy dynamically added controls. Lines 276–330 reindex filters, switch types, disable redundant values and cap the rule count. Lines 332–385 poll progress. The remaining code applies in-page candidate search.

**Local scripts.** Candidate form clones a qualification template and builds experience markup. Position form creates experience rows and hides unmatched native options. Import preview toggles the “new qualification” block. Panel index owns score validation, serialization, save queue and finalization. Preserve control names, form ownership, `data-*` selectors, token fields, button types and event order when extracting these scripts.

**View-to-DAL coupling.** AdvertisementForm reads positions. PositionForm and CandidateForm read qualifications. InterviewForm reads advertisements, CEO accounts and panel options. InterviewDetails reads the assigned CEO's name. InterviewerForm reads CEO access. The shared profile loads advertisements in the recruiter apply branch. Preserve the conditions for these reads. Avoid duplicating partials solely to make separate desktop and mobile layouts.

## 11. Backend architecture

- [Program.cs](Program.cs) builds MVC, antiforgery, audit, authorization, rate limiting, typed HTTP integration, scoped screening services and the singleton hosted worker. It enables HTTPS redirection, production exception handling and HSTS, status re-execution, content type, frame and referrer headers, and anonymous static assets.
- **Controller responsibilities** include model assembly, manual `IFormCollection` parsing, enum/date/number checks, TempData, redirects, role-specific queries, workbook responses and uploads. The application has no separate controller tree for a public REST API.
- **Business Logic Layer** includes `PasswordHasher`, `PanelCredentials`, `UserExtensions` and `AuditTrail` for identity and activity. `CandidateExcelImporter`, `DegreeMatcher`, `DegreeClassifier`, `LegacyWorkbook` and `LegacyImporter` process data. `ExcelExporter` and `RecruitmentReports` construct reports. `ExperienceCalculator`, `ScreeningEngine`, `ScreeningFilters`, `AdvertisementScreening`, `ScreeningRuns` and `OllamaClient` cover calculation, filtering and reviews. The main Run action queues model reviews. A call to `ScreeningEngine.CalculateAge` in filters is distinct from the older `EvaluateAdvertisement` helper, which has no traced controller entry point.
- **Data Access Layer** contains `AdvertisementDAL`, `ApplicationDAL`, `CandidateDAL`, `CandidateImportDAL`, `CeoDAL`, `DashboardDAL`, `InterviewDAL`, `InterviewerDAL`, `PositionDAL`, `QualificationDAL` and `RecruiterDAL`. [SqlHelper.cs](SqlHelper.cs) exposes connections, parameters, queries, mutations and insert IDs, including transaction overloads. Panel assignment also uses a controller SQL read. Some business services run queries directly.
- **Data consistency** depends on transactions for child collection replacement, evaluation/score pairs, decision and attendance updates. Interview locks coordinate panel and CEO writes. Duplicate checks, database constraints and ownership checks remain authoritative. Audit failures outside a business transaction are logged by the filter. Several business changes record their audit event in the transaction and mark it handled.

### Identity boundaries

| Context | Authority | Verification and failure path |
|---|---|---|
| Recruiter | Default cookie scheme, authenticated `recruiter_id` claim, fallback policy | Email trimmed and matched case-insensitively to exactly one recruiter. Current hash verification or one-time migration of an accepted legacy plain value. Local `returnUrl` allowed. First registration requires configured `RecruiterSetup:Key` and an empty recruiter table under a named lock. |
| Interviewer | `PanelCookie` scheme, `RecruitPro.Panel` cookie, `Panel` policy, `interviewer_id` | Full name and password, unique match, stored credential version checked on requests. Must be assigned to the initial panel and distinct from the assigned CEO. Roster membership checked for profiles and scores. |
| CEO | `CeoCookie` scheme, `RecruitPro.Ceo` cookie, `CEO` policy, `ceo_id` | Full name and password plus enabled CEO account and credential version. Interview assignment and eligible-candidate query constrain access. Own role-specific sign out. |

All three cookies have eight-hour sliding expiration. Authentication redirects are normal browser behavior. The sign-in limiter is 10 requests per remote IP per minute on the annotated login and registration actions, with HTTP 429 on exhaustion. Recruiter registration and portal passwords require 12–128 characters. Recruiter login accepts existing credentials up to 512 characters. `PasswordHasher.cs` uses PBKDF2-SHA256, 600,000 iterations, random salt and fixed-time verification. `PanelCredentials` rejects ambiguous matches and more than ten candidate credentials. Browser code must never simulate a role switch by changing client state.

## 12. API integration inventory

The following **94 action methods** include 20 explicit GETs, 29 actions used as GETs without an explicit verb attribute (marked `GET*`), and 45 POSTs. Create/Edit and portal Login appear twice where separate actions share a route. Paths follow `/{controller=Dashboard}/{action=Index}/{id?}`. Use tag helpers to generate actual URLs. The route value `id` can occupy the last segment. Other GET inputs normally appear in the query string.

**Access** uses R for recruiter, P for assigned panel member, C for assigned CEO and Public for anonymous access. Public setup still has a key and first-account check. Inputs are C# binding names and nullable types or named groups expanded below. Every ordinary POST retains the anti-forgery token. Form posts are URL-encoded by default. Both uploads and Fetch/FormData saves use multipart. MVC can return a 200 form with errors, a 302 and a notice, a status document, or an attachment. Check the resulting state before indicating success.

### Advertisement

[AdvertisementController.cs](Controllers/AdvertisementController.cs) · AdvertisementDAL, PositionDAL, ApplicationDAL and InterviewDAL

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Advertisement/Index](Controllers/AdvertisementController.cs#L11) | R | `string? search` | List with positions, search preserved |
| [GET\* /Advertisement/Details](Controllers/AdvertisementController.cs#L18) | R | `int id` | AdvertisementDetails with applications and interviews or 404 |
| [GET\* /Advertisement/Create](Controllers/AdvertisementController.cs#L28) | R | — | Blank AdvertisementForm |
| [POST /Advertisement/Create](Controllers/AdvertisementController.cs#L35) | R | `Advertisement fields (Create)` | Redirect Index or redisplay form |
| [GET\* /Advertisement/Edit](Controllers/AdvertisementController.cs#L62) | R | `int id` | AdvertisementForm or 404 |
| [POST /Advertisement/Edit](Controllers/AdvertisementController.cs#L73) | R | `Advertisement fields (Edit)` | Redirect Index or redisplay form |
| [POST /Advertisement/Delete](Controllers/AdvertisementController.cs#L103) | R | `int id` | Redirect Index with outcome or dependency error |
| [GET /Advertisement/ExportApplicants](Controllers/AdvertisementController.cs#L124) | R | `int id` | Applicants XLSX or 404 |
| [GET\* /Advertisement/Export](Controllers/AdvertisementController.cs#L137) | R | `string? search` | Advertisements XLSX using the list query |

### Attendance

[AttendanceController.cs](Controllers/AttendanceController.cs) · InterviewDAL and ExcelExporter

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Attendance/Index](Controllers/AttendanceController.cs#L12) | R | `int? interviewId` | Interview selector, optional roster or 404 |
| [GET /Attendance/Export](Controllers/AttendanceController.cs#L28) | R | `int interviewId` | Attendance XLSX or 404 |
| [POST /Attendance/Save](Controllers/AttendanceController.cs#L40) | R | `Attendance fields` | Redirect selected interview, 400 for row mismatch or 404 |

### Audit

[AuditController.cs](Controllers/AuditController.cs) · AuditTrail.Read

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /Audit/Index](Controllers/AuditController.cs#L10) | R | `string? role, long? before` | Up to 100 descending entries, invalid role clears filter |

### Authentications

[AuthenticationsController.cs](Controllers/AuthenticationsController.cs) · RecruiterDAL and PasswordHasher

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /Authentications/Index](Controllers/AuthenticationsController.cs#L20) | Public | `string? returnUrl` | Recruiter login, first registration or setup required |
| [POST /Authentications/Login](Controllers/AuthenticationsController.cs#L29) | Public | `string? email, string password, string? returnUrl` | Local return destination or dashboard, invalid → Index |
| [POST /Authentications/Register](Controllers/AuthenticationsController.cs#L64) | Public | `string username, string email, string password, string confirm_password, string? setupKey` | Dashboard on creation, otherwise Index with feedback |
| [POST /Authentications/Logout](Controllers/AuthenticationsController.cs#L100) | R | — | Sign out recruiter → Index |

### Candidate

[CandidateController.cs](Controllers/CandidateController.cs) · CandidateDAL, CandidateImportDAL, ApplicationDAL, CandidateExcelImporter and RecruitmentReports

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Candidate/Index](Controllers/CandidateController.cs#L17) | R | `string? search` | Filtered list with contact data |
| [GET\* /Candidate/Details](Controllers/CandidateController.cs#L24) | R | `string id` | CandidateDetails or 404, see return context below |
| [GET\* /Candidate/Create](Controllers/CandidateController.cs#L38) | R | — | Blank CandidateForm |
| [POST /Candidate/Create](Controllers/CandidateController.cs#L45) | R | `Candidate fields (Create)` | Redirect Index or redisplay form |
| [GET\* /Candidate/Edit](Controllers/CandidateController.cs#L69) | R | `string id` | CandidateForm with read-only CNIC or 404 |
| [POST /Candidate/Edit](Controllers/CandidateController.cs#L81) | R | `Candidate fields (Edit)` | Redirect Details or redisplay form |
| [POST /Candidate/Delete](Controllers/CandidateController.cs#L108) | R | `string id` | Redirect Index with outcome |
| [POST /Candidate/Blacklist](Controllers/CandidateController.cs#L129) | R | `string id, string reason` | Redirect Details with reason validation or outcome |
| [POST /Candidate/RemoveBlacklist](Controllers/CandidateController.cs#L150) | R | `string id` | Redirect Details with outcome |
| [POST /Candidate/Apply](Controllers/CandidateController.cs#L166) | R | `string id, int advertisementId` | Redirect Details with duplicate or blocked checks |
| [GET /Candidate/ExportDetails](Controllers/CandidateController.cs#L184) | R | `string id` | Candidate-details.xlsx or 404 |
| [GET\* /Candidate/Export](Controllers/CandidateController.cs#L191) | R | `string? search` | Candidates.xlsx using the list query |
| [GET /Candidate/Import](Controllers/CandidateController.cs#L379) | R | `int? advertisementId` | Import form and advertisement options |
| [POST /Candidate/ImportPreview](Controllers/CandidateController.cs#L388) | R | `advertisementId, excelFile (file)` | ImportPreview or Import with error |
| [POST /Candidate/ImportConfirm](Controllers/CandidateController.cs#L448) | R | `int advertisementId, string token, string[]? degreeKeys, string[]? degreeChoices, string[]? newNames, string[]? newLevels, string[]? newAreas` | ImportResult or Import for stale/reused upload |

### CEO

[CeoController.cs](Controllers/CeoController.cs) · PanelCredentials, CeoDAL, CandidateDAL and RecruitmentReports

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /Ceo/Login](Controllers/CeoController.cs#L21) | Public | — | CEO login document |
| [POST /Ceo/Login](Controllers/CeoController.cs#L24) | Public | `string? name, string? password` | Redirect Index or redisplay login |
| [POST /Ceo/Logout](Controllers/CeoController.cs#L43) | C | — | Sign out CEO → Login |
| [GET /Ceo/Index](Controllers/CeoController.cs#L50) | C | `int? interviewId` | Assigned interviews and optional eligible list or 403 |
| [GET /Ceo/Profile](Controllers/CeoController.cs#L67) | C | `int interviewId, int applicationId` | Read-only Profile or 403 |
| [GET /Ceo/ExportProfile](Controllers/CeoController.cs#L77) | C | `int interviewId, int applicationId` | Candidate-profile.xlsx or 403 |
| [POST /Ceo/UpdateRemarks](Controllers/CeoController.cs#L85) | C | `int interviewId, int applicationId, string? remarks` | Redirect selected interview, 400 or 403 |
| [POST /Ceo/ChangeDecision](Controllers/CeoController.cs#L98) | C | `int interviewId, int applicationId, string? expectedDecision, string? reason` | Redirect selected interview with success or conflict notice, 400 or 403 |
| [POST /Ceo/Decision](Controllers/CeoController.cs#L126) | C | `int interviewId, int applicationId, string? decision, string? comments` | Redirect selected interview with outcome, 400 or 403 |

### Dashboard

[DashboardController.cs](Controllers/DashboardController.cs) · DashboardDAL and status handling

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Dashboard/Index](Controllers/DashboardController.cs#L9) | R | — | DashboardStats document, also / |
| [GET\* /Dashboard/Error](Controllers/DashboardController.cs#L18) | Public | — | Status view for exception with 500 |
| [GET\* /Dashboard/Status](Controllers/DashboardController.cs#L27) | Public | `int code` | Status document with requested supported code, else 404 |

### Evaluation

[EvaluationController.cs](Controllers/EvaluationController.cs) · InterviewDAL, CeoDAL and RecruitmentReports

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Evaluation/Index](Controllers/EvaluationController.cs#L12) | R | `int? interviewId` | Selector or ranked roster, 404 for unknown interview |
| [GET /Evaluation/Export](Controllers/EvaluationController.cs#L33) | R | `int interviewId, string? cnic` | Interview or candidate evaluations XLSX, 404 if missing |
| [GET\* /Evaluation/Evaluate](Controllers/EvaluationController.cs#L41) | R | `int interviewId, string cnic, int? interviewerId` | EvaluationForm, marks and CEO context, or 404 |
| [POST /Evaluation/Save](Controllers/EvaluationController.cs#L66) | R | `Evaluation fields` | Redirect Evaluate, validation or lock feedback |
| [POST /Evaluation/DeleteEvaluation](Controllers/EvaluationController.cs#L129) | R | `int evaluationId, int interviewId, string cnic` | Redirect Evaluate with outcome |

### Experience

[ExperienceController.cs](Controllers/ExperienceController.cs) · CandidateDAL and ExperienceCalculator

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Experience/Index](Controllers/ExperienceController.cs#L11) | R | `string? cnic, string? keyword, DateTime? asOf, DateTime? manualStart, DateTime? manualEnd` | Candidate periods and/or quick calculation, 404 for missing candidate |

### Interview

[InterviewController.cs](Controllers/InterviewController.cs) · InterviewDAL, InterviewerDAL and CeoDAL

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Interview/Index](Controllers/InterviewController.cs#L11) | R | `string? search` | Filtered schedule |
| [GET\* /Interview/Details](Controllers/InterviewController.cs#L18) | R | `int id` | InterviewDetails, roster and addable list or 404 |
| [GET\* /Interview/Create](Controllers/InterviewController.cs#L30) | R | `int? advertisementId` | InterviewForm, selection or scheduling step |
| [POST /Interview/Create](Controllers/InterviewController.cs#L42) | R | `Interview fields (Create)` | Redirect Details or redisplay with selections |
| [GET\* /Interview/Edit](Controllers/InterviewController.cs#L96) | R | `int id` | Edit form or 404 |
| [POST /Interview/Edit](Controllers/InterviewController.cs#L107) | R | `Interview fields (Edit)` | Redirect Details or Edit on error |
| [POST /Interview/AddCandidates](Controllers/InterviewController.cs#L147) | R | `int id, int[]? applicationIds` | Redirect Details or 404 |
| [POST /Interview/RemoveCandidate](Controllers/InterviewController.cs#L168) | R | `int id, string cnic` | Redirect Details with outcome |
| [POST /Interview/Delete](Controllers/InterviewController.cs#L188) | R | `int id` | Redirect Index with outcome |

### Interviewer

[InterviewerController.cs](Controllers/InterviewerController.cs) · InterviewerDAL, PasswordHasher and CeoDAL

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Interviewer/Index](Controllers/InterviewerController.cs#L13) | R | — | Directory with contacts |
| [GET\* /Interviewer/Create](Controllers/InterviewerController.cs#L19) | R | — | Blank InterviewerForm |
| [POST /Interviewer/Create](Controllers/InterviewerController.cs#L26) | R | `Interviewer fields (Create)` | Redirect Index or redisplay form |
| [GET\* /Interviewer/Edit](Controllers/InterviewerController.cs#L49) | R | `int id` | InterviewerForm with portal controls or 404 |
| [POST /Interviewer/Edit](Controllers/InterviewerController.cs#L60) | R | `Interviewer fields (Edit)` | Redirect Index or redisplay form |
| [POST /Interviewer/SetPanelPassword](Controllers/InterviewerController.cs#L87) | R | `int id, string? panelPassword` | Redirect Edit with outcome or 404 |
| [POST /Interviewer/SetCeoAccess](Controllers/InterviewerController.cs#L101) | R | `int id, bool enabled` | Redirect Edit with access outcome or 404 |
| [POST /Interviewer/Delete](Controllers/InterviewerController.cs#L112) | R | `int id` | Redirect Index, CEO and panel safeguards |

### Legacy import

[LegacyImportController.cs](Controllers/LegacyImportController.cs) · LegacyWorkbook, LegacyImporter and recruiter-scoped data protection

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /LegacyImport/Index](Controllers/LegacyImportController.cs#L18) | R | — | Empty LegacyImportResult |
| [GET /LegacyImport/Template](Controllers/LegacyImportController.cs#L21) | R | `string? sheet` | Combined or individual template XLSX, invalid sheet 404 |
| [POST /LegacyImport/Preview](Controllers/LegacyImportController.cs#L29) | R | `workbookFile (file)` | Index with issues, preview counts and conditional token |
| [POST /LegacyImport/Commit](Controllers/LegacyImportController.cs#L71) | R | `string? token` | Index with committed or failed batch result |

### Panel

[PanelController.cs](Controllers/PanelController.cs) · PanelCredentials, SqlHelper, InterviewDAL, CandidateDAL and RecruitmentReports

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /Panel/Login](Controllers/PanelController.cs#L32) | Public | — | Interviewer login document |
| [POST /Panel/Login](Controllers/PanelController.cs#L35) | Public | `string? name, string? password` | Redirect Index or redisplay login |
| [POST /Panel/Logout](Controllers/PanelController.cs#L54) | P | — | Sign out interviewer → Login |
| [GET /Panel/Index](Controllers/PanelController.cs#L61) | P | `int? interviewId` | Assigned interviews and editable roster or 403 |
| [GET /Panel/Profile](Controllers/PanelController.cs#L84) | P | `int interviewId, string cnic` | Read-only Profile, 403 or 404 |
| [GET /Panel/Export](Controllers/PanelController.cs#L95) | P | `int interviewId` | Own evaluations XLSX, 403 or 404 |
| [GET /Panel/ExportProfile](Controllers/PanelController.cs#L104) | P | `int interviewId, string cnic` | Candidate-profile.xlsx, 403 or 404 |
| [POST /Panel/Save](Controllers/PanelController.cs#L113) | P | `interview_id, cnic, score.<mark> ×6, remarks, comments?` | Empty 200, 400, 403 or 409 text for lock/conflict |
| [POST /Panel/FinalizeSheet](Controllers/PanelController.cs#L144) | P | `int interviewId` | Empty 200 or 403, no changed-row count |

### Position

[PositionController.cs](Controllers/PositionController.cs) · PositionDAL, QualificationDAL and ExcelExporter

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET\* /Position/Index](Controllers/PositionController.cs#L13) | R | `string? search` | Filtered job list |
| [GET\* /Position/Details](Controllers/PositionController.cs#L20) | R | `int id` | PositionDetails with requirements or 404 |
| [GET\* /Position/Create](Controllers/PositionController.cs#L30) | R | — | Blank PositionForm |
| [POST /Position/Create](Controllers/PositionController.cs#L37) | R | `Position fields (Create)` | Redirect Index or redisplay form |
| [GET\* /Position/Edit](Controllers/PositionController.cs#L63) | R | `int id` | PositionForm with children or 404 |
| [POST /Position/Edit](Controllers/PositionController.cs#L74) | R | `Position fields (Edit)` | Redirect Index or redisplay form |
| [POST /Position/Delete](Controllers/PositionController.cs#L103) | R | `int id` | Redirect Index with outcome or dependency error |
| [GET\* /Position/Export](Controllers/PositionController.cs#L123) | R | `string? search` | Positions.xlsx using the list query |

### Screening

[ScreeningController.cs](Controllers/ScreeningController.cs) · AdvertisementDAL, ApplicationDAL, ScreeningFilters, ScreeningRuns, AdvertisementScreening and RecruitmentReports

| Method and path | Access | Inputs | Response and branch |
|---|---|---|---|
| [GET /Screening/Index](Controllers/ScreeningController.cs#L13) | R | `int? advertisementId, Guid? runId` | ScreeningViewModel, optional owner progress or 404 |
| [POST /Screening/Filter](Controllers/ScreeningController.cs#L17) | R | `advertisementId, Match, Filters[i].*` | Index HTML with matching rows or validation feedback, missing ad 404 |
| [GET /Screening/Progress](Controllers/ScreeningController.cs#L68) | R | `Guid id` | Owner-specific JSON or 404 |
| [POST /Screening/Run](Controllers/ScreeningController.cs#L75) | R | `int advertisementId` | Redirect Index with ad and optional run ID, or 404 |
| [POST /Screening/ExportCallingSheet](Controllers/ScreeningController.cs#L107) | R | `advertisementId, interviewId?, eligibleOnly, Match, Filters[i].*` | Calling-sheet XLSX, invalid filters redirect, mismatched roster 404 |
| [POST /Screening/SetEligibility](Controllers/ScreeningController.cs#L134) | R | `int applicationId, int advertisementId, int eligibility, string? comments` | Redirect Index with ad and validation or audit outcome |

### Binding and validation details

These are existing request keys. Preserve spelling, array order, type, multiplicity, submit button overrides and the generated `__RequestVerificationToken`. For manual parsing, the server may drop a blank row or supply a default even if the current browser marks a control as required. Keep server-side checks authoritative.

| Form | Submitted fields and notable checks |
|---|---|
| Position | `position_id` on edit, `title`, `department`, `description`, `gender`, `responsibilities`, `domicile`, `locations`, `starting-salary`, `maximum-salary`, `minimum-age`, `maximum-age`, `scale`, `status`, `remarks`, repeated `qualification_ids` and parallel `experience_years` / `experience_area`. Title and department required, ordered salaries, minimum ≥18, maximum ≤65 and greater than minimum when both present. Experience 0–50. Slash, comma or line-separated locations resolve against city records for Pakistan. Unmatched names can be skipped. |
| Advertisement | `advertisement_id` on edit, positive `position_id`, `posted_date`, strictly later `expiry_date`, required `ipl`, `remarks` and `hiring_criteria`. Retain line breaks in criteria. |
| Candidate | `cnic` is a 13-digit identity normalized to a hyphenated string. It remains submitted on edit. Preserve `name`, `father_name`, `gender`, `domicile`, `religion`, `dob`, `email`, `cells`, `disability`, `address`, `last_salary`, `expected_salary`, `status`, `comments`. Names, domicile, religion, address, Male/Female, valid nonfuture birth date and valid email required. Check CNIC on create and email ownership on both paths. Nonnegative pay. Phone strings retain leading zeros. |
| Candidate children | Align `qual_institute`, `qual_degree`, `qual_title`, `qual_start`, `qual_end`, `qual_percentage`, `qual_division`. Separately align `exp_designation`, `exp_organization`, `exp_start`, `exp_end`. Blank institute or designation skips that row. Start required, end optional and strictly later. Percentage 0–100, division First/Second/Third. Employer required for each job. |
| Profile actions | `id` is the candidate CNIC. Block requires a nonblank `reason`. Apply uses `advertisementId` and checks blacklist and duplicate applications. In Details, the view reads `screeningAdvertisementId` before `sourceInterviewId` to choose its back link. Both are optional. |
| Interviewer | `interviewer_id` on edit, `name`, `cnic`, `gender`, `designation`, `department`, `organization`, `hiring_date`, `cells`. Name, valid identity and gender, designation, department, organization and date are required. Separate POSTs for `panelPassword` and `enabled`. CEO enablement depends on an existing password hash. |
| Interview | Choose `advertisementId` by GET, then submit `advertisement_id` on create, `interview_id` on edit, `interview_date`, `ceo_id`, optional `ceo_interview_date` at or after that time, repeated `interviewer_ids` with at least one member and no CEO overlap. Create limits selected `application_ids` to eligible records. The details page adds using `applicationIds` and removes by `cnic`, both with `id`. Do not introduce a new mandatory candidate count. |
| Attendance | `interview_id` and equally sized repeated `cnic`, `initial_status` and `status`. Each status must belong to the enum. The controller calculates changes, passes changed entries to the DAL and reports the saved count or no changes. |
| Recruiter evaluation | `interview_id`, `interviewer_id`, `cnic`, `remarks`, `comments` and six marks named below. Present roster member required. Pending maps to Draft, other valid recommendations to Final. Invalid recommendation falls back to DecisionPending. Edit uses the selected interviewer. Delete has its own evaluation ID. |
| Interviewer evaluation | `interview_id`, `cnic`, exactly one of each `score.`-prefixed mark, `remarks` and `comments` up to 1,000 characters. The authenticated principal supplies interviewer ID. Changes queue draft saves. Finalize retries outstanding changes and posts `interviewId`. Existing recommendations 16/17 can become Final. No saved count is returned. |
| CEO | `interviewId` and `applicationId` identify a row. Initial `decision` must be Hired or Rejected. `comments` and separate `remarks` are each limited to 1,000. Change requires the current `expectedDecision` and trimmed `reason` of 1–160 characters. Owned persisted decisions can be reversed. A historical roster status can be displayed without the same editable record. |
| Audit | `role` accepts Recruiter, Interviewer, CEO or Anonymous. Invalid values clear the filter. `before` is an exclusive audit ID cursor. The server orders by descending ID and limits results to 100. Keep the no-store response. |

**Mark binding.** Every score is an integer with minimum zero. Recruiter inputs use the names in the first column. Prefix each with `score.` on the panel, for example `score.qualification_marks`.

| Field | Maximum | Field | Maximum |
|---|---:|---|---:|
| `qualification_marks` | 10 | `experience_marks` | 10 |
| `administrative_marks` | 15 | `general_knowledge_marks` | 5 |
| `physical_appearance_marks` | 5 | `communication_marks` | 5 |

**Search semantics.** List `search` is a trimmed server-side filter. Positions match exact ID or title, department, description or remarks. Advertisements match exact ID or position title, IPL, remarks or hiring criteria. Candidates match name, CNIC, email, domicile or phone. Interviews match exact ID, position title or `dd-MMM-yyyy` date text. A different in-page search matches name, application ID or CNIC in already-rendered rows. Keep the distinction visible.

### Screening and model integration

1. `Filter` binds `Match` equal to `all` or `any` plus zero to 20 consecutive `Filters[i].Field`, `Filters[i].Operator` and `Filters[i].Value` groups. [ScreeningFilters.cs](Business%20Logic%20Layer/ScreeningFilters.cs) defines 60 fields. Text accepts `contains` or `equals`, dates and numbers accept inclusive `minimum`, `maximum` or `equals`. `missing` and `present` need no value. Other values are limited to 300 characters, with invariant decimals and `yyyy-MM-dd` dates. In All mode, conditions within one repeated group must match the same related record. Validation errors return HTML with feedback.
2. `ExportCallingSheet` uses the same form via an external submitter. It also takes an optional `interviewId` and a checked-by-default `eligibleOnly`. A visible-only search, local status selection and unsaved HR controls do not enter that request. `SetEligibility` posts its own row, requires a defined eligibility code and limits `comments` to 500 characters.
3. `Run` queues pending applications for one ad subject to configuration, criteria and availability. A repeated start by the same owner can recover the active job. A different owner is blocked while that ad is running. [ScreeningRuns.cs](Business%20Logic%20Layer/ScreeningRuns.cs) has one reader, up to 40 active jobs, and prunes completed entries after an hour. A restart loses in-memory progress.
4. `GET /Screening/Progress?id={guid}` returns owner-scoped JSON. Fields are `phase` (queued, running, complete, error), `total`, `processed`, `saved`, `failed`, `skipped`, `message` and computed `finished`. The client normally checks every 1.2 seconds, backs off to 3 seconds on failure, stops after four consecutive errors, handles sign-in redirects/401 and 404, and reloads on completion.
5. [OllamaClient.cs](Business%20Logic%20Layer/OllamaClient.cs) sends server-side `POST /api/chat` JSON with `model`, `stream=false`, zero temperature, system/user `messages` and optional `format`. On format rejection it can retry schema → JSON → unspecified. A configured key supplies a bearer header. Settings in the project specify enabled, `http://localhost:11434`, `qwen2.5:0.5b` and 300 seconds. Defaults in code when absent include disabled, `qwen2.5:7b` and 90 seconds. Review configuration disables it.
6. The service reads `message.content`. [AdvertisementScreening.cs](Business%20Logic%20Layer/AdvertisementScreening.cs) expects assessments with criterion, status (met, not_met, insufficient_evidence), source and quote. The screening request sends `advertisementHiringCriteria`, `evidenceAsOf` and `applicantRecords` including education, employers, dates and a calculated total. The evidence date is the earlier of expiry and today. The code verifies quotes, computes numeric minimum experience checks, and treats unsupported claims as insufficient evidence. Incomplete coverage adds a review requirement. The result is Criteria met, Criteria not met or Review needed. Saved JSON is tied to a criteria hash. Pending state and unchanged criteria protect the write. HR retains the decision. The optional degree classifier sends the degree title with qualification, area and level choices, validates suggested IDs and can fall back to manual mapping. No live inference or external transmission was made for this audit.

<details>
<summary>All 60 filter field keys by group and type</summary>

| Record group | Text | Number | Date |
|---|---|---|---|
| Candidate profile | `name`, `cnic`, `fatherName`, `gender`, `domicile`, `religion`, `email`, `disability`, `address`, `status`, `comments` | `lastSalary`, `expectedSalary` | `dob` |
| Phone numbers | `phone` | — | — |
| Calculated totals | — | `age`, `experienceYears` | — |
| Selected application | `eligibility`, `remarks`, `hrComment` | `applicationId`, `advertisementId` | `applied` |
| Intelligent Screening | `ollamaResult` | — | — |
| Blacklist history | `blacklistReason` | — | `blacklistDate` |
| Application history | `historyAd`, `historyRemarks`, `historyDecision`, `historyHrComment` | — | `historyApplied` |
| Qualifications | `degreeTitle`, `degree`, `degreeLevel`, `degreeArea`, `institute`, `division` | `percentage` | `qualificationStart`, `qualificationEnd` |
| Work experience | `designation`, `organization` | — | `experienceStart`, `experienceEnd` |
| Interview history | `attendance`, `interviewDecision` | `interviewId` | `interviewDate`, `hiringDate` |
| Evaluation history | `evaluator`, `evaluationStatus`, `recommendation`, `evaluationComments` | `totalMarks`, `qualificationMarks`, `experienceMarks`, `administrativeMarks`, `knowledgeMarks`, `appearanceMarks`, `communicationMarks` | — |

</details>

### Workbook contracts and failure paths

- **Common.** Both upload forms use multipart POST, `.xlsx`, 10 MiB file limit, 11 MiB request ceiling, at most 2,000 ZIP entries, 64 MiB expanded and 5,000 data rows. Oversized requests can fail before MVC. Each confirmation claims a temporary file with a processing suffix. Do not resubmit a token after a network interruption until the user has checked the result.
- **Candidate.** `excelFile` plus `advertisementId`. [CandidateExcelImporter.cs](Business%20Logic%20Layer/CandidateExcelImporter.cs) scans the first sheet's first ten rows for the CNIC header. Required columns cover name, father name, gender, CNIC, date of birth and email. Preview distinguishes duplicates, existing candidates, blocked records and row issues. For an existing person, the importer can add an application while leaving the profile intact. Unrecognized eligibility falls back to PendingReview with a warning. The scoped GUID resolves under `%TEMP%/RecruitProImports` for the owner and ad. Later previews clean up files older than a day. This is opportunistic cleanup. Confirm aligns `degreeKeys`, `degreeChoices`, `newNames`, `newLevels` and `newAreas`. Choices are an existing ID, `0` for title only, `-1` to skip, or `new` to create. Positive mappings can persist as aliases before per-row commits. A partial success is possible.
- **Legacy.** `workbookFile` uses complete or individual templates with exact headers in [LegacyWorkbook.cs](Business%20Logic%20Layer/LegacyWorkbook.cs#L15). The 11 data sheets are Positions, Advertisements, Interviewers, Candidates, Qualifications, Experience, Applications, Interviews, Panel members, Interview candidates and Evaluations. Use stable keys, `id:123` for existing IDs and text CNICs for people. A recruiter-bound, protected token expires after 30 minutes. Files stage under `%TEMP%/RecruitProLegacyImports`. [LegacyImporter.cs](Business%20Logic%20Layer/LegacyImporter.cs) revalidates the batch in a serializable transaction before commit. Explain skipped and failed lines separately.
- **Downloads.** The response is an XLSX attachment with MIME `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`. List exports follow the server's last search. Applicant and attendance exports use their parent record. [RecruitmentReports.cs](Business%20Logic%20Layer/RecruitmentReports.cs) produces calling sheets, evaluation summaries with marks and recruiter-only CEO decision sheet, and six profile sheets (Profile, Applications, Interviews, Qualifications, Experience, Panel evaluations). Panel evaluation export restricts marks to the signed-in interviewer. Portal profile export is a separate, broader workbook after authorization. Explain its scope at the download link.
- **Failure handling.** Treat validation returned as HTML, redirects with TempData, rejected anti-forgery requests, sign-in redirects, 400, 403, 404, 409 and 429 as distinct cases. Preserve the ordinary browser flow for downloads. A Fetch handler must check redirects and content type before reading JSON, and accept a successful empty body on panel actions. Status re-execution can replace an empty error with HTML.

## 13. Database analysis

**Observed locally.** A read-only transaction identified 32 base tables and two views in the MySQL review schema. It returned 32 candidate records, two applications and two interviews. No CEO or password-enabled interviewer was available. These counts describe a small test environment. They cannot establish throughput or production readiness.

### Relationship map

| Domain | Keys, relationships and interface implications |
|---|---|
| Requisitions | A recruiter owns advertisement and interview references. A position can have many advertisements, experience requirements, city links and degree links. `position_city` references `cities.id`. `degree` references `qualification.id`. States and countries form the location hierarchy. |
| People | Candidate identity is CNIC. Phones, qualifications and experience have separate rows. Qualification links can be null while `degree_title` retains the supplied text. `qualification_alias` relates imported strings to canonical qualifications. Distinguish a missing classification from missing education. |
| Applications | `application_id` identifies one candidate's application for one advertisement. The same person can appear on multiple ads. Eligibility and HR comments belong here. A blacklist row references the person and acting recruiter. The dashboard counts distinct CNICs across the block list and blacklisted profile statuses. |
| Interviews | `interview` belongs to an advertisement. `candidate_interview` carries the CNIC, application, attendance, decision and hire date. `interview_interviewer` identifies panel assignments. Directory phone numbers are separate child records. |
| Scores | The observed foreign keys connect evaluations to the roster by interview and CNIC, to the panel by interview and interviewer, and to the marks by `evaluation_score_id`. A recommendation and a Draft/Final state are separate fields. Neither is the hiring decision. |
| CEO | `ceo_account` identifies an enabled interviewer. `interview_ceo` has one assignment per interview. `ceo_evaluation` has a composite primary key of interview and application. The SQL in [CeoDAL.cs](Data%20Access%20Layer/CeoDAL.cs#L10) tests complete, final, unanimously recommended scores from distinct initial panel members. A roster decision can be a fallback. |
| Operational records | `action_audit` stores actor, target, outcome and UTC event time. `legacy_import_keys` maps entity plus stable key to record ID. The upgrade tables use application relationships without corresponding foreign keys in the supplied scripts. Preserve server ownership and consistency checks. |

**Lookup contract.** Display labels can be clarified. Retain the exact enum bindings and numeric values used in SQL and form processing.

| Enum | Stored values |
|---|---|
| GenderType | Male 1, Female 2, Both 3 (position) |
| PositionStatus | Open 4, Closed 5, OnHold 6 |
| CandidateStatus | Active 7, Inactive 8, Blacklisted 9 |
| ApplicationEligibility | Eligible 10, InEligible 11, PendingReview 12. Application reads can map NULL to PendingReview. |
| AttendanceStatus | Present 13, Absent 14, Excused 15 |
| EvaluationRemarks | Recommended 16, NotRecommended 17, DecisionPending 18 |

<details>
<summary>Observed schema index · all 34 objects and their columns</summary>

| Object | Columns in observed order |
|---|---|
| `action_audit` | `audit_id`, `occurred_at_utc`, `actor_role`, `actor_id`, `actor_name`, `action_name`, `outcome`, `target` |
| `advertisement` | `advertisement_id`, `position_id`, `recruiter_id`, `posted_date`, `expiry_date`, `ipl`, `status`, `remarks`, `hiring_criteria` |
| `application` | `application_id`, `advertisement_id`, `cnic`, `applied_date`, `remarks`, `eligibility`, `comments_from_hr`, `screening_review_json` |
| `blacklisted_candidates` | `blacklist_id`, `cnic`, `reason`, `blacklisted_by`, `blacklist_date` |
| `candidate` | `cnic`, `name`, `father_name`, `gender`, `domicile`, `religion`, `dob`, `email`, `disability`, `address`, `last_salary`, `expected_salary`, `status`, `comments` |
| `candidate_cell` | `cnic`, `cell_number` |
| `candidate_experience` | `cand_exp_id`, `cnic`, `designation`, `organization`, `start_date`, `end_date` |
| `candidate_interview` | `interview_id`, `cnic`, `application_id`, `attendance_status`, `status`, `hiring_date` |
| `candidate_qualification` | `cand_qual_id`, `cnic`, `institute`, `start_date`, `end_date`, `percentage`, `division`, `qualification`, `degree_title` |
| `ceo_account` | `interviewer_id` |
| `ceo_evaluation` | `interview_id`, `application_id`, `interviewer_id`, `decision`, `comments`, `decided_at_utc` |
| `cities` | `id`, `name`, `stateId` |
| `countries` | `id`, `name` |
| `degree_area` | `id`, `name` |
| `evaluation_score` | `evaluation_score_id`, `qualification_marks`, `experience_marks`, `administrative_marks`, `general_knowledge_marks`, `physical_appearance_marks`, `communication_marks` |
| `experience` | `experience_id`, `position_id`, `experience_years`, `experience_area` |
| `interview` | `interview_id`, `advertisement_id`, `recruiter_id`, `interview_date` |
| `interview_ceo` | `interview_id`, `interviewer_id`, `final_interview_date` |
| `interview_evaluation` | `evaluation_id`, `interview_id`, `cnic`, `interviewer_id`, `evaluation_score_id`, `remarks`, `comments`, `status` |
| `interview_interviewer` | `interview_id`, `interviewer_id` |
| `interviewer` | `interviewer_id`, `name`, `cnic`, `gender`, `designation`, `department`, `organization`, `hiring_date`, `panel_password_hash` |
| `interviewer_cell` | `interviewer_id`, `cell_number` |
| `job_position` | `position_id`, `title`, `department`, `description`, `gender`, `responsibilities`, `domicile`, `starting_salary`, `maximum_salary`, `scale`, `minimum_age`, `maximum_age`, `status`, `remarks` |
| `legacy_import_keys` | `entity`, `legacy_key`, `record_id` |
| `lookup` | `lookup_id`, `lookup_type`, `lookup_value` |
| `position_location` | `position_id`, `position_city` |
| `position_qualification` | `id`, `position_id`, `degree` |
| `qualification` | `id`, `level_id`, `area_id`, `name` |
| `qualification_alias` | `alias_key`, `qualification_id` |
| `qualification_area` (view) | `id`, `name` |
| `qualification_level` | `id`, `name` |
| `qualifications_details` (view) | `id`, `Qualification`, `Qualification_Level`, `Qualification_Area` |
| `recruiter` | `recruiter_id`, `username`, `password_hash`, `email` |
| `states` | `id`, `name`, `countryId` |

</details>

**Schema provenance matters.** [Screening and panel](Database/2026-12-screening-and-panel.sql) adds review JSON and password hashes. [Legacy import](Database/2026-12-legacy-import.sql) adds reusable keys. [CEO and audit](Database/2026-12-ceo-evaluation-and-audit.sql) adds the assignment, entitlement, decision and log tables. These are incremental upgrades. The review setup also supplied advertisement remarks, criteria and Draft status default, nullable qualification mapping and degree title, aliases and the two qualification views. The repository alone does not demonstrate a clean installation of that base schema. Confirm target parity in a separate deployment review. No SQL changes are proposed for the redesign.

## 14. Backend preservation strategy

**Contract freeze for a future frontend release.** Limit the proposed change set to the relevant `Views/**/*.cshtml`, `wwwroot/css/site.css`, `wwwroot/css/Dashboard.css` and `wwwroot/js/site.js`. Reuse the existing assets. Keep `Program.cs`, controllers, models, DAL, business services, SQL, environment configuration, package graph, workbook templates and generated files outside the change set.

1. Record rendered HTML inputs and outgoing requests from an approved, isolated fixture before editing. Compare names, values, repetition, empty strings, selected options, submitter, method, content type, anti-forgery presence, redirect target and file response after each change. Replace token values and personal data with placeholders in evidence.
2. Keep the MVC model and ViewBag/ViewData contracts, tag helpers, URL generation, TempData consumption and role-specific layouts. Retain hidden IDs and read-only branches exactly. Never let a CSS-only hide stand in for an authorization check.
3. Use one physical control set per record. For mobile, reflow the same controls. Preserve order and form ownership through add/remove, validation errors, select enhancement and filtered selection. Leave nulls distinct from zero and Pending distinct from Final.
4. Treat only the server response as evidence of persistence. Keep writes user initiated, serialize existing panel saves, distinguish lost connection from rejection, and verify locked rows after a decision. Preserve active work before redirects. Avoid storing candidate data in browser storage.
5. Make each surface independently reversible through a frontend-only release. Restore its prior templates and matching CSS/JS together if any role, scope, submitted field or persisted outcome changes. A rollback must never replay a submission or modify the database.

### Separate decisions outside a visual redesign

| Need | Frontend-only option after approval | What would require separate permission and why |
|---|---|---|
| Panel completion | Identify pending choices and failed local saves. State that eligible recommendations were submitted for finalization. | Authoritative counts, persisted per-row receipts or an all-or-nothing Finalize action require a different response or transaction. |
| Eligibility and attendance | Explain the current role rules and label averages including drafts. | Enforcing the same attendance policy for both roles, excluding drafts from rank or changing CEO qualification changes business logic. |
| Data consistency | Indicate the dedicated blacklist action, calendar anomaly and legacy default. | Reconcile divergent records, change import defaults or repair calendar arithmetic and cutoff handling only after policy and data-impact review. |
| Search, reporting and navigation | Describe scope honestly, reuse existing return parameters, and protect unsaved values in the current page. | Server paging, exporting exactly the locally visible set, durable saved filters, new aggregates or server-preserved failed POST state require server support. |
| Operations | Show existing prerequisite and failure messages. | Durable jobs, alternate model behavior, extra audit events, schema alignment or changes to the fields exposed in authorized profile workbooks require separate ownership. |

## 15. Proposed redesign direction

**Optimize for accurate decisions during repetitive work.** A recruiter should be able to open an advertisement, distinguish people from applications, read the evidence, save an HR decision and assemble an interview without losing the selected record. A panel member should see whose score is being edited even at the far edge of the sheet. A CEO should be able to explain which decision will change before confirming it.

| Reference and principle | Apply in Recruit Pro | Boundary |
|---|---|---|
| [Linear's sidebar organization](https://linear.app/docs/favorites) keeps frequently used destinations close. | Use a persistent desktop sidebar, fixed item order, current-page marker and predictable back link. | Retain the current destinations. No favorites service is needed. |
| [Attio's table views](https://attio.com/help/reference/managing-your-data/views/create-and-manage-table-views) bring fields and filters into the table workflow. | Lead with record identity, secondary identifier and state. Keep active filters and export scope beside the rows. | Use current search and selection behavior. No new saved views or bulk edits. |
| [Ashby's recruitment workflow documentation](https://docs.ashbyhq.com/ashby-agents) distinguishes interviews, stages, evidence and scorecards. | Show application, roster, evaluation and decision context at the point of work. Preserve separate role surfaces. | Reuse actual eligibility and decision data. Avoid inventing pipeline stages or automatic hiring judgments. |
| [Stripe's dashboard search](https://docs.stripe.com/dashboard/search) makes record type and date scope explicit. | Name each count's unit and time window, distinguish filtered from total records, and keep numeric columns aligned. | Use existing aggregate data. The available counts do not establish trends or a cohort conversion funnel. |

**Proposed navigation order** uses the same 12 destinations. Keep Dashboard first. Group Positions, Advertisements, Candidates and Screening under Recruitment. Group Interviews, Attendance, Evaluations and Interviewers under Interviews. Place Experience, Legacy data import and Action log under Tools. Preserve portal-specific controls for interviewers and CEOs. Show sign-out as a quieter header action.

**Proposed dashboard reading order** starts with open positions, unexpired advertisements and upcoming interviews. Follow with application volume, eligible application count and distinct blacklisted candidates. Show the three existing create links in one compact action area. Adjacent numbers with explicit definitions are sufficient here. Use a determinate progress bar only where screening provides a real denominator. Avoid trend arrows, decorative charts and a funnel assembled from unrelated totals.

**Decision language** should name the unit and effect. A shortlist can say “4 visible of 18 matching applications” and “Export uses advanced filters and Eligible only.” A panel message can say “Draft saved for this candidate” or “Finalization request completed. Pending recommendations stay open.” A CEO confirmation can say “Change [candidate], application [ID], from Hired to Rejected?” These are illustrative labels, with real values provided by existing authorized data.

## 16. Page-by-page redesign recommendations

**Proposal.** This review covers all 33 active page templates and one unused scaffold. Create and Edit share templates where the application does. The priority reflects the potential impact on that page. Numbers refer to section 9. File links point to existing templates. The proposals use the CSS, JavaScript and shared components from section 10. Roles, binding details, controller paths and error responses follow sections 11–12.

[Access and dashboard](#access-overview-and-recovery) · [Positions and ads](#positions-and-advertisements) · [Candidates and imports](#candidate-records-and-workbooks) · [Screening and interviews](#screening-scheduling-and-recruiter-evaluation) · [Portals](#interviewer-and-ceo-portals) · [Log and error handling](#audit-and-inactive-template)

### Access, overview and recovery

#### Recruiter access · Medium · 20, 23

[Views/Authentications/Index.cshtml](Views/Authentications/Index.cshtml)

- **Current.** The branded card presents email/password, two unequal alternate-role links and conditional first-run setup or key-required guidance.
- **Proposed layout and interaction.** Lead with the current role, labels, a single Sign in button and a quiet equal-width portal link group. Keep password confirmation, setup key and field limits only in the first-run branch. Lead failed attempts with the existing message.
- **Responsive result.** Use a fluid single column with at least 16px input text and scrollable setup fields. Keep the logo modest so the action stays in reach.
- **Preserve.** Authentications Login, Register, local returnUrl, conditional dashboard link, standalone shell and _Alerts.

#### Dashboard · High · 14, 16

[Views/Dashboard/Index.cshtml](Views/Dashboard/Index.cshtml)

- **Current.** Six equally weighted KPI cards and three bright creation buttons obscure differences in scope. The default back link suggests leaving the workspace.
- **Proposed layout and interaction.** Group six numbers as described in section 15. Put definitions directly below labels. Keep Add position, Add advertisement and Add candidate together. Treat Dashboard as the root in the header.
- **Responsive result.** Use three, two, then one statistic per row. Let tabular numerals and short labels carry the overview, with no decorative icon tiles competing for attention.
- **Preserve.** DashboardDAL.GetStats, DashboardStats, the three Create GETs and wwwroot/css/Dashboard.css.

#### Request status · Low · 23

[Views/Dashboard/Status.cshtml](Views/Dashboard/Status.cshtml)

- **Current.** A concise alert covers verification, permission, missing record, verb, size and rate failures. Recovery has only two role destinations.
- **Proposed layout and interaction.** Show one reason, one safe next step and links to the existing recruiter, interviewer and CEO entry points. Keep rate-limit and file-size guidance distinct. Never repeat the failed POST.
- **Responsive result.** Stack links below a short, high-contrast message. Give long or translated text room to wrap.
- **Preserve.** Dashboard.Status, actual HTTP status, _PanelLayout and the existing role challenges.

### Positions and advertisements

#### Positions list · Medium · 19, 21, 23

[Views/Position/Index.cshtml](Views/Position/Index.cshtml)

- **Current.** Descriptions and remarks stretch rows. Repeated View, Edit and red Delete controls compete with Add and Search.
- **Proposed layout and interaction.** Lead with linked title, ID, department and status. Keep long text available through wrapping or disclosure. Group search with export of the applied query, retain legacy import, and confirm Delete by title and ID.
- **Responsive result.** Pin identity only where it fits. At narrow widths put actions below the title and retain named table scrolling for comparison. Aim for short, even rows.
- **Preserve.** Position.Index(search), Details, Create, Edit, Delete(id), Export(search), LegacyImport.Index.

#### Position details · Low · 23

[Views/Position/PositionDetails.cshtml](Views/Position/PositionDetails.cshtml)

- **Current.** A flat grid presents age, salary, long prose, geography and prerequisites with similar emphasis. Missing ranges render as dashes.
- **Proposed layout and interaction.** Put status and department alongside the title and Edit. Group salary, scale, age and geography, then separate narrative responsibilities from qualification and experience lists. Name missing bounds clearly.
- **Responsive result.** Collapse paired facts into a description list and wrap location and degree names. A readable role brief should fit without sideways scrolling.
- **Preserve.** Position.Details(id), PositionDAL, Qualifications, Experiences, _locations and _provinces.

#### Position create and edit · High · 07, 18, 22

[Views/Position/PositionForm.cshtml](Views/Position/PositionForm.cshtml)

- **Current.** A long form mixes manual qualification filtering, multi-select instructions, city text and dynamically added years/area controls.
- **Proposed layout and interaction.** Group identity, description, pay and age, locations, then qualifications and experience. Use one accessible enhanced search with native fallback, labeled row removal and an example of city delimiters. Keep Save and Cancel at the end. Bring skipped-city feedback into view.
- **Responsive result.** Pair ranges on wide screens and stack on mobile. Keep every year and area visibly grouped inside a fieldset with its own removal action.
- **Preserve.** Position.Create/Edit, QualificationDAL, hyphenated range fields, repeated arrays, inline row script and Tom Select.

#### Advertisement list · Medium · 19, 21

[Views/Advertisement/Index.cshtml](Views/Advertisement/Index.cshtml)

- **Current.** Four actions per row plus criteria and remarks make expiry dates hard to scan. An Import button repeats at full emphasis.
- **Proposed layout and interaction.** Pair ad ID with position. Align posted and expiry dates. Let criteria expand in place. Prioritize Add, keep Export and legacy import near search, and group View, Edit, candidate Import and confirmed Delete by row.
- **Responsive result.** Keep position, ID and dates together. Wrap secondary actions and use a bounded criteria column for a compact posting register.
- **Preserve.** Advertisement.Index/Export(search), Details, Create, Edit, Delete, Candidate.Import(advertisementId), LegacyImport.Index.

#### Advertisement workspace · High · 04, 14, 19

[Views/Advertisement/AdvertisementDetails.cshtml](Views/Advertisement/AdvertisementDetails.cshtml)

- **Current.** Screening, Import and Schedule Interview are equally prominent. Other actions, criteria, interview links and the applicant table span the page.
- **Proposed layout and interaction.** Anchor the position link, advertisement ID, dates and Edit above criteria. Lead with Screening. Keep Import and Schedule adjacent. Put Export applicants beside the named applicant table, separate from View profile and individual Export profile.
- **Responsive result.** Stack the ad summary, interview links and applicant region. Keep each application ID and candidate name visible alongside status for a clear handoff.
- **Preserve.** Advertisement.Details and ExportApplicants, Position.Details, ApplicationDAL, InterviewDAL, Candidate.Details/ExportDetails and ad-scoped links.

#### Advertisement create and edit · Medium · 17, 22

[Views/Advertisement/AdvertisementForm.cshtml](Views/Advertisement/AdvertisementForm.cshtml)

- **Current.** Position, required IPL, dates, remarks and hiring criteria are captured together. The effect of criteria appears downstream.
- **Proposed layout and interaction.** Lead with position and IPL, group posted and expiry as a range, then give hiring criteria a wide labeled text area and explain its screening use. Keep internal remarks separate. Place the strict date rule beside the range and retain Save/Cancel.
- **Responsive result.** Stack the dates with persistent labels. Give criteria the full line length and let the enhanced position dropdown fit the viewport.
- **Preserve.** Advertisement.Create/Edit, PositionDAL lookup, position_id, advertisement_id and hiring_criteria.

### Candidate records and workbooks

#### Candidate directory · High · 14, 19, 21

[Views/Candidate/Index.cshtml](Views/Candidate/Index.cshtml)

- **Current.** Eight columns and four actions per person compete with two primary add/import buttons. Search does not explain its coverage.
- **Proposed layout and interaction.** Lead with name, CNIC and text status. Keep contact, email and domicile aligned. Make Add primary, distinguish candidate and legacy imports, and label list Export with the applied search. Place profile Export next to View, with Edit and named Delete secondary.
- **Responsive result.** Let contact fields wrap, place the toolbar above results and keep an accessible action group per person. The directory should support quick identification without emphasizing every button.
- **Preserve.** Candidate.Index/Export(search), Details, ExportDetails, Create, Edit, Delete(id), Import and LegacyImport.

#### Recruiter profile · High · 10, 14, 19

[Views/Candidate/CandidateDetails.cshtml](Views/Candidate/CandidateDetails.cshtml)

- **Current.** A header and five history tables separate the person from application and interview context. Blacklist controls are far from the status.
- **Proposed layout and interaction.** Show identity, current profile status, source destination and Edit first. Make Export and Experience secondary. Give each history a named heading. Place Apply with applications and isolate Blacklist or Remove with the reason and candidate-specific confirmation.
- **Responsive result.** Use one column of grouped facts and section links on narrow screens. Keep each comparison table locally scrollable and distinguish a missing history from a filtered list.
- **Preserve.** Candidate.Details, ExportDetails, Apply, Blacklist, RemoveBlacklist, _CandidateProfileDetails, Experience.Index, source query and ad lookup.

#### Candidate create and edit · High · 07, 10, 22

[Views/Candidate/CandidateForm.cshtml](Views/Candidate/CandidateForm.cshtml)

- **Current.** Long personal and compensation fields lead into rows with placeholder labels and immediate removal. A profile status edit can be confused with lifting a block.
- **Proposed layout and interaction.** Use compact identity, contact, compensation/status, education and work fieldsets. Explain the restore action separately. Label institute, title, degree, periods, employer and percentage for every row. Keep Add controls with their groups, confirm or allow undo of removal and focus the first error.
- **Responsive result.** Use two columns for short fields and one labeled block per qualification or job on phones. Preserve the editable sequence and one clear Save/Cancel footer.
- **Preserve.** Candidate.Create/Edit, CandidateDAL replacement writes, QualificationDAL lookup, readonly CNIC, inline template, aligned child arrays and Tom Select.

#### Candidate upload · High · 11, 20

[Views/Candidate/Import.cshtml](Views/Candidate/Import.cshtml)

- **Current.** The upload form precedes detailed format guidance and the sample. A wrong destination affects every valid row.
- **Proposed layout and interaction.** Put the selected advertisement and sample link before the file picker. State extension, size, header and row limits with the existing field. Explain preview and subsequent per-row commit. Keep Preview and Cancel distinct.
- **Responsive result.** Stack the picker, filename, errors and preview action. Long filenames should wrap in a simple vertical sequence.
- **Preserve.** Candidate.Import and ImportPreview, advertisementId, excelFile, multipart, Candidate_Import_Sample.xlsx.

#### Candidate import review · High · 07, 11, 20

[Views/Candidate/ImportPreview.cshtml](Views/Candidate/ImportPreview.cshtml)

- **Current.** Mapping unmatched degrees, suggestions and a wide row report compete. Confirm appears before row detail.
- **Proposed layout and interaction.** Place the file and destination above counts, then degree decisions and errors by row. Label existing, title-only, skip and new choices. Explain saved aliases. Show name, level and area for New without breaking array alignment. End with count-specific Confirm and Cancel.
- **Responsive result.** Show each mapping as a labeled group. Keep source degree and frequency together. Wrap row notes and reserve space below the report for a clear decision.
- **Preserve.** Candidate.ImportConfirm, token, scoped ad, degreeKeys and aligned arrays, DegreeMatcher, optional DegreeClassifier, CandidateImportDAL.

#### Candidate import result · High · 11, 20

[Views/Candidate/ImportResult.cshtml](Views/Candidate/ImportResult.cshtml)

- **Current.** A neutral “Import finished” and five totals can conceal warnings or skipped rows below navigation.
- **Proposed layout and interaction.** Lead with new people and existing links, followed by already applied, duplicate and failed counts. Show problem row, identity and next correction together. Keep View candidates and Import another file, preserving the ad on retry.
- **Responsive result.** Use paired count labels and values, then a single issue list with wrapping notes. Indicate partial completion in words.
- **Preserve.** Candidate.ImportConfirm → ImportReport and ImportOutcome, Index and Import(advertisementId).

#### Legacy workbook import · High · 11, 12

[Views/LegacyImport/Index.cshtml](Views/LegacyImport/Index.cshtml)

- **Current.** Downloads, upload, preview issues and commit share one page. The all-or-nothing behavior and blank evaluation default are consequential.
- **Proposed layout and interaction.** Present a single sequence of complete or individual templates, keyed relationship guidance, upload, preview totals and issue rows, then conditional Commit. Explain expiry, default Final and separate password setup for imported interviewers. Identify the batch in confirmation.
- **Responsive result.** Stack sections, wrap sheet purposes and preserve source row numbers. Make the visible step and remaining blockers unambiguous.
- **Preserve.** LegacyImport.Template(sheet), Preview, Commit, LegacyWorkbook.Sheets, timed token, serializable LegacyImporter and stable keys.

#### Experience calculator · High · 13, 15, 22

[Views/Experience/Index.cshtml](Views/Experience/Index.cshtml)

- **Current.** The candidate calculation and two-date calculation share generic buttons. The second GET retains asOf alone from the first. A negative day result is reproducible.
- **Proposed layout and interaction.** Give candidate, optional keyword and as-of date a labeled group. Show merged total first, then dated periods and profile export. Separate quick dates with a specific Calculate interval action. Explain that As of fills missing end dates. Flag a negative component for review and retain the server value.
- **Responsive result.** Stack fields and move total above the period table. Preserve readable dates, missing end-date meaning and two visually distinct results.
- **Preserve.** Experience.Index GET parameters, CandidateDAL, ExperienceCalculator, Candidate.ExportDetails. Calendar repair is separate.

### Screening, scheduling and recruiter evaluation

#### Screening and HR decisions · High · 04, 05, 17

[Views/Screening/Index.cshtml](Views/Screening/Index.cshtml)

- **Current.** The ad selector, Run, criteria, progress, advanced rules, local search, four quick filters, export settings, evidence and row saves compete on one page.
- **Proposed layout and interaction.** Arrange ad and criteria with Edit and Run first. Show configuration blockers and progress inline. Keep Match, Add, Remove, Apply and Clear in one filter section. Place calling-sheet settings beside the export and label its scope. Keep local counts, profile/export, evidence, eligibility, HR comment and Save with each application. Protect dirty rows from a refresh.
- **Responsive result.** Keep candidate identity above the evidence and decision controls. Stack rules one per group and display progress without covering the active row. Aim for a readable review queue.
- **Preserve.** Screening.Index, Filter, Run, Progress, ExportCallingSheet, SetEligibility, _FilterRow, shortlistFilters form ownership, site.js, application and advertisement IDs.

#### Interview register · Medium · 14, 19

[Views/Interview/Index.cshtml](Views/Interview/Index.cshtml)

- **Current.** The list exposes position, parent ad, date and roster count. Search gives no date-format hint and Delete sits beside routine actions.
- **Proposed layout and interaction.** Prioritize Schedule interview. Pair date/time with position and ID. Keep roster count and parent ad clear. Describe ID, title and date search. Place Interviewers and legacy import in the toolbar, with View, Edit and named Delete in each row.
- **Responsive result.** Keep date and role on the first line and wrap the metadata and actions. The register should be legible without a new calendar view.
- **Preserve.** Interview.Index(search), Create, Details, Edit, Delete, Interviewer.Index, LegacyImport.Index.

#### Schedule or edit interview · High · 06, 22

[Views/Interview/InterviewForm.cshtml](Views/Interview/InterviewForm.cshtml)

- **Current.** A GET step selects the advertisement. Two selection surfaces and CEO requirements follow. Candidates hidden by search can remain selected.
- **Proposed layout and interaction.** Keep Continue in the first form. Then display the advertisement, date/time, initial panel, CEO and optional final date, and eligible roster on create. Distinguish visible selection from total, retain defaults, show the current CEO setup link when needed, and summarize before Schedule or Save. Keep Cancel visible.
- **Responsive result.** Stack timed fields and place each search above its selection group. Use named sticky headers and totals outside the scroll area so selection scope stays visible.
- **Preserve.** Interview.Create GET and POST, Edit, AdvertisementDAL, InterviewDAL, CeoDAL.Accounts, _SelectionTable, interviewer_ids and application_ids.

#### Interview details · High · 06, 09, 19

[Views/Interview/InterviewDetails.cshtml](Views/Interview/InterviewDetails.cshtml)

- **Current.** Attendance, Evaluation, export and Edit precede roster, remove actions and a separate eligible-candidate picker. Averages can be misread as final.
- **Proposed layout and interaction.** Show interview number, linked ad, date, initial panel and CEO as a compact header. Group Attendance and Evaluation as the next tasks. Label Export evaluations, keep Edit distinct and put profile/export and named Remove on each roster row. Separate Add selected from the roster.
- **Responsive result.** Place interview context above the roster and the add group below it. Display selection totals outside the table and preserve long names.
- **Preserve.** Interview.Details, AddCandidates(id, applicationIds), RemoveCandidate(id, cnic), CeoDAL, Attendance and Evaluation links, _SelectionTable.

#### Interviewer directory · Medium · 19, 23

[Views/Interviewer/Index.cshtml](Views/Interviewer/Index.cshtml)

- **Current.** Name, identity, organization, role and phones span eight columns. Edit also leads to access administration, which the label obscures.
- **Proposed layout and interaction.** Lead with name and designation, group organization and department, then contact and CNIC. Describe the Edit destination. Keep Add interviewer primary with Interviews and legacy import secondary. Identify the person in Delete confirmation.
- **Responsive result.** Wrap affiliation and contact data below a stable name. Keep destructive actions visually quiet. Avoid adding an unsupported search or access status.
- **Preserve.** Interviewer.Index, Create, Edit, Delete and existing CEO/assignment protection, Interview.Index and LegacyImport.Index.

#### Interviewer record and access · High · 14, 22

[Views/Interviewer/InterviewerForm.cshtml](Views/Interviewer/InterviewerForm.cshtml)

- **Current.** Profile Save, portal password and CEO permission are distinct forms. Users can misunderstand which action saves which change.
- **Proposed layout and interaction.** Use labeled personal, employment and contact fields with Save/Cancel. On edit, separate password reset and CEO login access, each with its own explanation, submit action and target identity. Clarify password-dependent access and session impact.
- **Responsive result.** Stack independent sections with full-width fields. Keep each button beside its own inputs. The visual separation must match the three POSTs.
- **Preserve.** Interviewer.Create/Edit, SetPanelPassword, SetCeoAccess, CeoDAL.IsAccount, credential version and enabled flag.

#### Attendance · High · 06, 08, 19

[Views/Attendance/Index.cshtml](Views/Attendance/Index.cshtml)

- **Current.** The interview selector, local search, profile links, export and attendance controls use one roster. Hidden changes remain part of Save.
- **Proposed layout and interaction.** Show selected interview and Export attendance above the roster. Label each select with its candidate, mark changes in text, and name the total changed across all filters on Save. Distinguish no changes, no roster and no matches.
- **Responsive result.** Keep identity, status and profile/export actions within one readable group. Allow a footer only if it cannot cover focused controls.
- **Preserve.** Attendance.Index, Export, Save, sourceInterviewId, _CandidateSearch, aligned initial and new states, InterviewDAL.UpdateAttendance.

#### Evaluation ranking · High · 08, 09

[Views/Evaluation/Index.cshtml](Views/Evaluation/Index.cshtml)

- **Current.** Rank, HR eligibility, presence, evaluation count, mean and decision sit together. Draft-inclusive averages look definitive.
- **Proposed layout and interaction.** Keep interview selection, Show and legacy import visible. Label the score denominator and draft inclusion. Put profile/export with identity. Separate attendance and HR eligibility from the hiring decision. Retain conditional Evaluate or View evaluations and explain the locked state.
- **Responsive result.** Keep rank and identity together with the mean and decision close by. Let the named table scroll for remaining columns. Separate interview export from individual export.
- **Preserve.** Evaluation.Index and Export, Candidate.Details/ExportDetails, _CandidateSearch, InterviewDAL aggregate, ceo_final flag.

#### Recruiter score entry · High · 08, 09, 22

[Views/Evaluation/EvaluationForm.cshtml](Views/Evaluation/EvaluationForm.cshtml)

- **Current.** Historical marks, two downloads, Edit and Delete sit near a second score form. The state saved depends on recommendation and presence.
- **Proposed layout and interaction.** Start with candidate, interview and any CEO decision lock. Group recorded marks by interviewer with supplied status. Distinguish profile from candidate-evaluation exports. Label every maximum, recommendation, comments and the resulting save state. Keep Delete bound to the original evaluation.
- **Responsive result.** Use a two-column marks grid and a full-width recommendation/comments area. On phones keep one interviewer and one active form in reading order.
- **Preserve.** Evaluation.Evaluate, Save, DeleteEvaluation, Export and Candidate.ExportDetails, existing score lookup, attendance and lock checks.

### Interviewer and CEO portals

#### Interviewer access · Medium · 20, 23

[Views/Panel/Login.cshtml](Views/Panel/Login.cshtml)

- **Current.** The role and credential explanation are visible. At 320px the explanation takes several lines and the form sits low.
- **Proposed layout and interaction.** Keep Back to recruiter, role, full-name guidance and password in a common login layout. Standardize Sign in wording and place any server response near the fields.
- **Responsive result.** Reduce vertical padding on short screens. Keep label text distinct from input values and the submit action easy to reach.
- **Preserve.** Panel.Login GET/POST, PanelCredentials, PanelCookie, _PanelLayout and _Alerts.

#### Interviewer score sheet · Critical · 01, 02, 08

[Views/Panel/Index.cshtml](Views/Panel/Index.cshtml)

- **Current.** Interview auto-selection, profile links, local search, own export, six marks and a single save message serve a wide editable grid. Final save can leave rows pending.
- **Proposed layout and interaction.** Keep assigned interview, back link and Sign out clear. Put identity, profile and total beside marks. Use candidate-specific labels, recommendation, comments and per-row changed/saving/saved/failed/locked text. Retain queued writes. Explain pending rows in the Final save dialog. Keep Export my evaluations distinct.
- **Responsive result.** At large widths pin identity and headings within the region. At narrow widths reflow each existing row into one labeled score group. The score and owner must remain visible together.
- **Preserve.** Panel.Index, Profile, Export, Save and FinalizeSheet, _CandidateSearch, _ConfirmDialog, inline queue, data-cnic, score prefix and CEO locks.

#### Interviewer profile · High · 02, 14, 19

[Views/Panel/Profile.cshtml](Views/Panel/Profile.cshtml)

- **Current.** The shared history is long. Returning to an interview can displace the prior candidate and a profile export is broader than an own-score export.
- **Proposed layout and interaction.** Show Back to evaluation, interview context and candidate identity first. Mark the page read-only, label the workbook scope and give qualifications, jobs and application history distinct headings. Preserve the absence of recruiter actions.
- **Responsive result.** Keep a compact back link at the top, wrap identity and use named history regions. The result should read as interview reference material.
- **Preserve.** Panel.Profile and ExportProfile use interviewId plus cnic, roster and assignment checks, ReadOnlyCandidate and _CandidateProfileDetails.

#### CEO access · Medium · 20, 23

[Views/Ceo/Login.cshtml](Views/Ceo/Login.cshtml)

- **Current.** The longer heading wraps and reduces usable form width at 320px. Role-specific guidance is important because credentials are shared with the interviewer directory.
- **Proposed layout and interaction.** Use a concise role title, full-name and password labels, Back to recruiter and a consistent Sign in button. Keep CEO-specific guidance and failure feedback.
- **Responsive result.** Keep the form fluid. Let a long heading wrap without extra card padding or clipping. Small screens should remain vertically scrollable.
- **Preserve.** Ceo.Login GET/POST, PanelCredentials, CEO entitlement, CeoCookie, _PanelLayout and _Alerts.

#### CEO evaluation and decision · Critical · 03, 09

[Views/Ceo/Index.cshtml](Views/Ceo/Index.cshtml)

- **Current.** Repeated candidate blocks show panel averages and decisions. Notes, reason and reversal controls can sit close together. Generic confirmation omits identity.
- **Proposed layout and interaction.** Keep assigned interview picker, View candidates, local search, back link and Sign out. Lead each candidate with name, application ID, panel count and View full profile. Emphasize total alongside component averages. Separate first decision, Save remarks and reasoned reversal. Confirm identity and transition, retain UTC time and historical read-only state.
- **Responsive result.** Use a compact score grid above one column of labeled actions. Keep a visible decision badge and repeat identity inside the dialog. A reversal must be visually distinct.
- **Preserve.** Ceo.Index, Profile, Decision, UpdateRemarks, ChangeDecision, CeoDAL.EligibleSql, _CandidateSearch, expectedDecision and audit reason.

#### CEO profile · High · 03, 14, 19

[Views/Ceo/Profile.cshtml](Views/Ceo/Profile.cshtml)

- **Current.** The common read-only profile can separate supporting history from the application being decided.
- **Proposed layout and interaction.** Show Back to CEO evaluation with selected interview, candidate identity and application ID, then the authorized profile export. Use visible headings for each evidence group. Keep decisions on the existing CEO evaluation page.
- **Responsive result.** Stack application context ahead of history. Wrap long values and provide one named region per wide table. Make the return destination explicit.
- **Preserve.** Ceo.Profile and ExportProfile require interviewId plus applicationId, filtered CEO query, ReadOnlyCandidate and _CandidateProfileDetails.

### Audit and inactive template

#### Action log · Medium · 19, 21

[Views/Audit/Index.cshtml](Views/Audit/Index.cshtml)

- **Current.** Role filtering and Latest/Older links drive a six-column table. Timestamps, targets and account names can make rows wide.
- **Proposed layout and interaction.** Lead with role, Apply filter and UTC explanation. Align action, outcome and target, pair actor with role and keep cursor links together. Distinguish empty results and preserve the active role on both links.
- **Responsive result.** Use tabular timestamps and wrap targets. At narrow widths keep time, actor and outcome identifiable in the same scroll region.
- **Preserve.** Audit.Index(role, before), AuditTrail.Read, 100-row limit, no-store and audited reads.

#### Unused exception scaffold · Low · 23

[Views/Shared/Error.cshtml](Views/Shared/Error.cshtml)

- **Current.** Default development instructions and optional request ID remain in the template. No active controller path was located.
- **Proposed layout and interaction.** Leave it inactive. If restored separately, align its title, safe explanation and request ID with the status page. Keep developer guidance out of user recovery.
- **Responsive result.** Allow the identifier to wrap in a short error block. No active navigation changes are needed.
- **Preserve.** ErrorViewModel only. Retain the current Dashboard.Status error path.

### Supporting files shared across pages

The remaining 12 Razor files are layouts, imports or partials. Keep `_ViewStart` and `_ViewImports` stable. Apply navigation, action placement and heading structure in `_Layout` and `_PanelLayout`. Refine destination labels in `_BackLink`, severity and dismissal in `_Alerts`, and identity plus action copy in `_ConfirmDialog`. Give `_CandidateProfileDetails` named history regions, `_CandidateSearch` clear local scope, `_SelectionTable` visible and hidden selection totals, and `_FilterRow` persistent field labels. Leave `_ValidationScriptsPartial` inactive unless its dependency path is separately verified. Changes to shared files require checks across every caller, especially both read-only profiles.

## 17. Recommended design system

**Proposal for Razor, native HTML, Tom Select and the current stylesheets.** Reuse the existing custom-property names where possible. Introduce no UI framework or additional hosted dependency. A predictable heading, toolbar, table and feedback pattern matters more here than visual novelty.

### Color, type and rhythm

| Semantic use | Proposed colors | Contrast or use |
|---|---|---|
| Canvas, raised content, subtle header | `#F4F5F9`, `#FFFFFF`, `#F1F3F7` | Use a white working surface with quiet row dividers. |
| Navigation, primary and secondary text | `#191B30`, `#1C2035`, `#51596F` | Text on white 16.06:1 and 6.98:1. Preserve the navy brand anchor. |
| Primary, hover, secondary | `#4338CA`, `#3730A3`, white with `#1C2035` text | White on primary 7.90:1 and hover 9.93:1. One prominent action per task group. |
| Divider, interactive boundary, focus | `#E2E5ED`, `#747F96`, `#1D4ED8` | Control boundary on white 4.02:1. Use a white gap and visible outer focus ring. |
| Positive | `#116342` on `#EAF7F0` | 6.60:1. Eligible, Present or saved. Name the actual state. |
| Attention | `#854D0E` on `#FFF6DD` | 6.35:1. Pending, warnings and unsaved work. |
| Error or restricted | `#A32020` on `#FFF0EF` | 6.81:1. Invalid, save failed, blocked. Use `#B42318` only for a deliberate destructive button. |
| Information and neutral | `#2546A4` on `#EDF3FF`, `#51596F` on `#F1F3F7` | 7.57:1 and 6.28:1. In progress, inactive, locked or unavailable. Use words to distinguish. |

Contrast values are calculated for the stated pairs. For future acceptance, target at least 4.5:1 for ordinary text and 3:1 for meaningful control boundaries. Recheck actual computed colors, opacity and adjacent surfaces. Keep eligibility, recommendation and employment decisions explicitly labeled even when colors coincide.

- **Type.** Use the loaded DM Sans with system fallback for work screens. Reserve Syne for a limited brand treatment. Use one H1 at 24/32px and weight 700, section H2 at 18/26 and 600, group H3 at 16/24 and 600, body at 16/24 and 400, tables at 14/20 and 400–500, labels at 14/20 and 600 and metadata at 13/18 and 500. Set in rem. Use tabular numerals for IDs, money, marks and times. Keep names and long notes readable under font fallback.
- **Spacing.** Use a 4px step with 4, 8, 12, 16, 20, 24, 32 and 48px values. Use 8px between label and input, 16px between fields, 24px between groups and 24–32px desktop gutters. Use 16px mobile gutters. Keep ordinary forms near 48rem, long text near 70 characters per line and data tables as wide as their workspace.
- **Shape and depth.** Use 4px for status labels, 6px for fields and buttons, 8px for panels and 12px for dialogs. Use a single 1px surface divider. Keep work surfaces flat. Reserve soft shadows such as `0 8px 24px #191B301A` for popovers and dialogs. Use 16–20px inline SVGs with consistent weight. Hide decorative icons from assistive technology and name icon-only actions.

### Component behavior

| Pattern | Appearance and interaction contract |
|---|---|
| Shell and local navigation | Show the current destination with a marker, weight and `aria-current`. Use a 15–15.5rem sidebar when space allows. Keep the parent link separate from Sign out. On mobile retain the scrim, Escape, inert content, focus return and accurate `aria-expanded`. |
| Header and toolbar | Use one page title, record context, state, primary action and a wrapping secondary group. Give search a visible scope, retain the last submitted value and place local counts by local filters. |
| Buttons and links | Use 40px routine controls, 36px compact desktop buttons and at least 44px targets on touch layouts. Use links for navigation and buttons for commands. Underline text links on focus and hover. Keep danger styling for actions with consequences. Preserve submitter name, value and form action. |
| Inputs, ranges and text areas | Use a visible label, required or optional guidance, one short hint and an error attached with `aria-describedby`. Show units and valid ranges. Treat CNIC and phone as text. Use labels above 40–44px controls and 16px touch input text. A read-only submitted field must remain part of form data. |
| Selects and dynamic fields | Keep native select semantics underneath Tom Select, searchable only where already appropriate. Test keyboard typing, clear, Escape, multi-selection, dropdown placement, add/remove and validation restoration. Destroy enhanced controls before discarding rows. Name removal by row. |
| Tables and selection | Prefer 44–48px data rows, 12–16px horizontal padding and quieter headers. Pair primary identity with secondary ID. Align numbers right, text left. Use header scope, caption or named region, local scroll cues, focusable overflow, sticky identity if it fits and a clear mixed checkbox. No cosmetic sort arrows on static columns. |
| Cards and histories | Reserve a bordered panel for a distinct task or record. Prefer headings and definition lists within it. Use ordinary table sections for repeat data. Keep accessible plain-language empty states and leave full notes reachable. |
| Confirmation and feedback | Use the existing native dialog, candidate or batch context, specific action verb, safe initial Cancel, Escape and focus restoration. Avoid nested forms. Keep server alerts visible. Announce progress or successful saves politely, errors urgently, and avoid announcements on every keystroke. |
| Pending, empty and failed actions | Distinguish initial selection, empty database, zero filter matches, unavailable prerequisite, locked state and network failure. Show an appropriate existing action such as Choose interview, Clear filters or Edit advertisement. Keep a failed row marked until that row succeeds. Never imply persistence from a spinner. |
| Interaction and motion | Use a light hover surface, a solid selected marker, a 2–3px focus ring with 2px separation and persistent labels. Explain unavailable actions next to the control. Use 120–160ms color and opacity changes. Honor reduced motion. Avoid layout animation during scoring and automatic disappearance of errors. |

## 18. Responsive design assessment

### Observed browser evidence

The three public sign-in pages were inspected at 320 × 568. The recruiter page was also measured at four larger sizes. The three anonymous mobile captures were displayed during the browser review. This single-file audit records the measurements and visual observations. It contains no embedded screenshots or separate image files. No authenticated applicant records were captured.

| Page and viewport in CSS pixels | Measured form | Observed result |
|---|---|---|
| Recruiter · 1440 × 900 desktop | x 538, y 337, width 364 | Centered white card, ample empty space. No horizontal overflow. |
| Recruiter · 1280 × 720 laptop | x 458, y 247, width 364 | Same width and hierarchy, less vertical margin. |
| Recruiter · 768 × 1024 tablet | x 201, y 399, width 367 | Centered single column with substantial vertical whitespace. |
| Recruiter · 390 × 844 phone | x 33, y 305, width 324 | Card contracts without horizontal overflow. |
| Recruiter · 320 × 568 phone | x 33, y 167, width 254 | Logo, email with visible initial focus, password, Login and two unequal outlined portal links fit. |
| Interviewer · 320 × 568 | width 254, y 295 | Back link, wordmark, single-line heading and three lines of explanation push the form lower. |
| CEO · 320 × 568 | width 239, y 322 | Two-line heading. Page height 569px for 568px viewport, triggering a scrollbar. Content and scroll width both 305px. No horizontal clipping observed. |

Recruiter fields measured roughly 43px high with 15.2px input text and a 40px button. The heading reduced from 30.4px to 24px. These observations support keeping a fluid auth column and making the alternate destinations consistent. The one-pixel CEO overflow is a minor density issue. The protected score sheet presents a much larger predicted risk.

### Source-based assessment of protected screens

- [site.css](wwwroot/css/site.css#L270) gives ordinary tables a 28rem minimum (448px at a 16px root) and the shortlist 51rem (816px). The 13 score headers have 90px minimum widths each, with an additional 145px minimum for comments and a 130px first body cell. The header widths alone imply roughly 1,170px before other constraints. A 1,280px laptop with a visible 248px sidebar leaves only 1,032px before gutters. Keep wide editing surfaces usable when navigation opens.
- Selection panels already use a sticky head and 320px vertical limit. At widths up to 480px the selection table minimum becomes 19rem and panel selection 25rem. Even a 19rem table can exceed a 320px phone's inner area. Nested scrolling is especially difficult when select dropdowns and keyboards open.
- At 820px the navigation becomes a drawer. [site.js](wwwroot/js/site.js#L8) matches this threshold and returns focus when closing. The screening rule layout has four tracks, two at 660px and one at 420px. Dashboard CSS adapts at 480px. Inline widths, repeated controls and long unbroken identifiers still need visual tests.

### Recommended breakpoints and release checks

| Range | Intended treatment | Required check |
|---|---|---|
| ≥1280px desktop | Visible navigation, constrained forms, wide lists, three metric columns. | At 1440 and 1920 confirm active context, stable actions and no stretched narrative lines. |
| 1024–1279px laptop | Collapsible navigation, two-column short fields, compact toolbar, horizontal scroll only inside comparison regions. | At 1024 and 1280 × 720 keep identity, totals and save status visible. |
| 821–1023px compact | Allow collapsed desktop navigation and prioritize the current record. Stack page actions when needed. | Cross 820/821px and rotate a tablet. Check focus, menu state and dropdown alignment. |
| 481–820px tablet | Retain the current drawer. Stack complex forms and adapt each scoring group to the available container. | Check 768px portrait, 660/661px filter switch, keyboard access and overlay dismissal. |
| 320–480px phone | Single reading column, full-width search/actions when necessary and 44px touch controls. Keep both fields of each pair clearly named. | Check 320, 390, 420/421 and 480/481px, zoom, long names, validation and touch keyboards. No page-wide sideways scrolling or covered submit controls. |

Keep CSS and `matchMedia` synchronized if the navigation threshold ever changes. At every width preserve one set of form controls, visible focus and a useful reading order. Verify 200% zoom and narrow reflow separately from resizing a desktop browser.

## 19. Implementation roadmap

**Future work only.** Approval is the entry gate. Sequence by reversibility and decision risk. Address urgent wording and confirmation risks early, then change complex layouts after those behaviors have a baseline. File paths below are relative to the project. A folder refers to the specific templates listed in section 16.

| Phase and objective | Pages, components and likely files | Dependencies and compatibility risk | Validation and completion gate |
|---|---|---|---|
| 0 · Record the baseline | Review all current templates, `Program.cs`, controllers, `Views/Shared`, imports, `site.js` and CSS. No product edits. | Obtain an approved isolated fixture, usable .NET 10 build, role accounts and representative synthetic records. Audited reads and imports can mutate state. | Run section 21 on the unchanged application. Record known failures, request shapes, states and supported viewports. Finish when each high-risk route has an owner and expected outcome. |
| 1 · Make consequential actions explicit | Narrow copy and context changes in `Views/Panel/Index.cshtml`, `Views/Ceo/Index.cshtml`, `Views/Screening/Index.cshtml`, `Views/Shared/_ConfirmDialog.cshtml` and `wwwroot/js/site.js`. | Phase 0. Preserve Final save's special click branch, the original submitter and each row ID. Risk of duplicate or mismatched submission. | Test pending/failed saves, CEO cancel, first choice, reversal and export scope. Finish when users know which candidate and transition they are confirming and no message claims an unverified count. |
| 2 · Establish the visual foundation | `wwwroot/css/site.css`, `wwwroot/css/Dashboard.css`, `wwwroot/js/site.js`, `Views/Shared` layouts, alerts and back link, `Views/Dashboard`, `Views/Authentications`, Panel and CEO Login. | Phases 0–1. Shared overrides affect all views. Standalone recruiter access has its own asset wiring. Keep policy and message ownership unchanged. | Check every role's shell, login branch, sign-out, menu, Escape, back links, session redirects and six count definitions. Finish when keyboard and viewport checks pass and no portal exposes recruiter links. |
| 3 · Make records easy to find | Index and detail files in `Views/Position`, `Views/Advertisement`, `Views/Candidate`, `Views/Interview`, `Views/Interviewer`, plus `Views/Audit`, `Views/Experience`, `_CandidateProfileDetails` and both portal profiles. | Phase 2. Risk of exposing recruiter actions, losing a query, exporting a broader record set or multiplying DAL reads. | Compare list, empty, long text, search, paging, profile and export results. Finish with identical authorized records and destinations, consistent toolbar order and distinct regional names. |
| 4 · Protect form edits and imports | PositionForm, AdvertisementForm, CandidateForm, InterviewerForm, three `Views/Candidate/Import*.cshtml` files, `Views/LegacyImport/Index.cshtml` and Tom Select/row behavior in `site.js`. | Phase 3. Form ownership, repeated names, selected IDs and single-use tokens are critical. Access controls are independent of profile save. | Diff submitted pairs, validation redisplay, child collections, password/access actions and workbook outcomes. Finish only after partial import, batch rollback and retry scenarios match baseline. |
| 5 · Clarify screening and interview preparation | `Views/Screening`, `Views/Interview/InterviewForm.cshtml`, InterviewDetails roster, `Views/Attendance`, `_FilterRow`, `_SelectionTable`, `_CandidateSearch` and progress JS. | Phases 1, 3 and 4. Risk from hidden selections, disabled values, reindexing, asynchronous refresh and cross-form export. | Test matched records, active/inactive jobs, dirty edits, roster selection and attendance deltas. Finish when exported and selected IDs match the described scope and no background refresh silently drops work. |
| 6 · Refine scoring and hiring | `Views/Evaluation`, `Views/Panel/Index.cshtml`, `Views/Ceo/Index.cshtml`, shared profile, dialog, search and score styles. | Phases 1–5. Highest risk from row identity, draft queue, locking, recommendation semantics, actor and concurrency. | Rehearse multiple panel members and CEO decisions. Compare individual marks and resulting states. Finish when all critical scenarios pass at narrow and wide widths, including conflicts and stale tabs. |
| 7 · Validate the release | All affected Razor, CSS and JS files. Compare the proposed release with the approved baseline. | Prior phases, role sign-off, known backend exceptions recorded separately. Risk of mixed cached assets or accidental generated/configuration changes. | Run the full regression matrix and review the file diff. Release matched frontend assets together. Proceed only with no new critical or high failures, no backend diff and a tested frontend rollback. |

Keep each phase reviewable as a small set of related changes. The first broad visual review should include the dashboard, candidate directory and a read-only profile at laptop and phone widths. This covers count semantics, density, text wrapping and role boundaries before any large editing workflow is rebuilt.

## 20. Technical risks

| Priority | Risk and trigger | Prevention and stop condition |
|---|---|---|
| Critical | A reflow duplicates controls or pairs a candidate's identity with another person's marks, decision or attendance. | Preserve one DOM instance per control. Compare ordered keys, values and resulting rows. Stop on any extra or mismatched ID. |
| Critical | A shared component renders a recruiter form inside a portal or treats a login redirect as a successful Fetch. | Preserve server-rendered role flags and existing authorization. Stop on unauthorized content, absence of a lock or a false save notice. |
| Critical | Rapid edits, stalled saves or decision reversal race with a later response. | Test two users, interrupted requests and stale expected state. Surface conflicts. Never retry a hiring decision automatically. |
| High | An edited profile silently loses child records, or a staged import is replayed. | Test removal in the middle of several rows and round-trip all children. Use fresh previews after expiry. Stop on unconfirmed data loss or extra writes. |
| High | Reporting displays a local subset while exporting the wider server set. | State scope in the UI and compare exact workbook membership, including role-specific worksheets. Treat a data-scope mismatch as release blocking. |
| High | Review-only schema additions, missing SDK or stale generated Razor assets conceal a deployment issue. | Independently verify a clean supported build and schema parity before release. Keep generated, SQL and config changes outside design work. |
| High | A temporary file, profile download, source configuration, audit reason or screenshot exposes applicant or account data. | Use synthetic fixtures. Avoid saving request tokens, raw files, credentials, free-text notes or production identifiers in design evidence. Preserve server data flow and export guards. |
| Medium | Cosmetic changes create extra database reads, costly tables or clipping in body-mounted dropdowns. | Compare request and query counts with equivalent data. Reuse existing DOM, test long lists and anchored overlays, and defer query redesign. |
| Medium | External font loading, versioned local assets, inline styles or browser history change spacing and interaction order. | Test font fallback, reload, Back/Forward and cache refresh. Ensure script hooks remain valid with compact layouts. |

## 21. Testing strategy

**Performed checks are in section 7.** Everything below is a proposed regression suite for a separately approved environment. No test files were created. Use current browser tools and an isolated database fixture first. Automated coverage can follow through a separately approved test project.

### Baseline and comparison method

1. Use a disposable copy with synthetic data, a recruiter, at least two initial panel members, an enabled CEO, an unassigned interviewer and an unrelated interview. Prepare identical names with distinct IDs, one person with two applications, multiple degrees and overlapping jobs, a blocked person, pending and final rows, and a historical decision. Keep external model traffic disabled unless a controlled test integration is specifically approved.
2. Exercise each section 12 action on baseline and candidate versions. For comparable data start from equivalent fixture states. Compare method, URL, binding keys, ordered repeated values, antiforgery presence, status, redirect, model error, TempData, persisted fields and audit count. Ignore generated tokens, timestamps and workbook metadata only where expected. Check that cancelled actions issue zero writes and confirmed actions issue exactly the intended writes.
3. Capture visual baselines for all section 16 cases, including empty, populated, validation, in-progress, error, read-only and long-text branches. Use non-sensitive fixtures and the same device dimensions. An approved visual difference still needs a functional comparison.

### Regression matrix

| Test and priority | Exercise | Required result |
|---|---|---|
| T01 · Critical · access | Anonymous deep links, first-run disabled and enabled, correct and incorrect sign-in, local return URL, expiry, sign-out, changed portal password and revoked CEO access. | Correct role challenge, no protected data on failure, accurate 429 feedback, valid token checks and role-specific logout. No duplicate audit events. |
| T02 · High · shell and overview | Open and close the menu, rotate, press Escape, use keyboard and browser Back. Compare metrics with fixtures containing past and future records and repeated applications. | Focus returns, destinations match, six numbers have the right units. Count applications independently of people. |
| T03 · High · positions and ads | Search, create, edit, validate ranges and dates, choose multiple degrees, add and remove experience, enter matched/unmatched cities and multiline criteria, cancel and confirm deletion. | Submitted names and bound values match. Invalid edits report the current validation. Linked-record protections and city warnings remain visible. |
| T04 · Critical · candidate integrity | Exercise CNIC formatting and leading zeros, duplicate email, future DOB, percentage limits, first/middle/last child changes, missing anchors, redisplay, Apply twice, blacklist with and without reason and restore. | No unrelated child is changed or lost. Block and duplicate behavior matches baseline. Record any pre-existing status discrepancy separately. |
| T05 · High · candidate import | Sample headers, malformed file, wrong ad, limit boundaries, existing, duplicate and blocked people, four mapping choices, disabled classifier, partial validity, expired or consumed token. | Preview has the right counts and no business commit. Confirm matches the degree array and row decisions. Verify aliases, links and no unintended retry. |
| T06 · High · legacy import | Complete and individual templates, missing columns, invalid references, stable keys, repeated upload, existing rows, blank evaluation status, preview failure, expired token and commit-time error. | Preserve the documented importer default, skipped records and per-line details. Failed batch leaves no partially committed business rows. |
| T07 · High · search and calling sheet | Test All/Any, same-child conditions, missing/present, number/date limits, 20/21 rows, middle deletion and filter clearing. Combine quick search, eligibility buttons, Eligible only and a selected interview. | Advanced predicates and export membership match the server rules. Visible count, matched count and download scope remain distinct. |
| T08 · High · screening worker and HR | Missing criteria, disabled model, active job collision, queued/running/complete/error phases, 401, 404, four poll failures, changed criteria, HR decision during review, 500/501-character comment and a second unsaved row. | No automatic HR decision, stale review overwrite or fabricated progress. Feedback is owner-specific. Unsaved changes remain visible or the user chooses whether to leave. |
| T09 · Critical · interview roster | Create via ad and direct entry, empty CEO list, CEO on panel, invalid final date, filtered select-all, deselect, edit, add and remove. Include two applications for the same person. | Eligible application IDs, default selections, header mixed state, selected count, panel, CEO and date/time match the intended records. No invisible surprise additions. |
| T10 · Critical · attendance and recruiter scores | Change visible and hidden statuses, no-op save, Present/Absent, min/max marks and one past each limit, pending and recommended saves, Edit, Delete, CEO lock. | Only changed attendance rows persist. Check six values and total out of 50, draft/final meaning, rank and aggregate population. Locked outcomes remain locked. |
| T11 · Critical · panel queue | Use identical names on adjacent rows. Edit quickly, fail one save, save another, retry, leave during a pending save, expire session, finalize with pending rows and test a concurrent CEO lock. | Per-row context survives reflow. Each mark occurs once. Failed saves remain visible. No premature completion message. Finalization affects only supported existing rows. |
| T12 · Critical · CEO | Missing, draft, dissenting, incomplete and unanimous panel sets. Verify visibility, profile/export, Hire, Reject, remarks, 160/161-character reason, cancel, concurrent stale reversal and historical roster decision. | Only the server-qualified subset appears. Each confirmation identifies one candidate. A stale change is rejected. Decision, roster, hire date, audit entry and lock states remain consistent. |
| T13 · Critical · downloads and profiles | Compare filtered lists, ad applicants, calling sheet, attendance, recruiter and own panel evaluations and every role's profile. Check unrelated assignments with synthetic fixtures. | Same authorized record IDs, sheet names, headers, data types, totals, filenames and MIME. Portal read-only markup excludes recruiter operations. No unapproved expansion of scope. |
| T14 · High · calculation and log | Overlapping, adjacent, keyword-filtered and open periods, leap dates, 31 Jan–1 Mar 2025, end dates beyond a 1 Feb 2026 cutoff, manual dates, >100 log rows, role filter, next older page and latest. | Reproduce and track the known calendar failure separately. No UI arithmetic substitution. UTC, exclusive cursor, role and event order match. |
| T15 · High · usability | Keyboard-only review, screen reader with tables and dynamic rows, zoom, reduced motion, fallback fonts, long names and empty states in current Edge/Chrome, Firefox and mobile browsers. | Every command is reachable, labeled, visible on focus and cancelable where applicable. Live messages identify their action. Table navigation and dialogs retain context. |
| T16 · Medium · performance | Compare small and representative large synthetic rosters on the same machine. Record median and slowest load over five runs, query count, DOM size, filter latency, save queue delays and network failures. | Investigate regressions and prevent added per-row queries, duplicate POSTs or polling loops. Agree measurable budgets from baseline before release. |

**User acceptance tasks.** Ask a recruiter to identify how many applications will be downloaded after a local search and to schedule only the intended roster. Ask an interviewer to recover a failed row and explain what remains pending. Ask the CEO to cancel a reversal and identify the current decision. Measure completion, errors, backtracking and confidence against the baseline. A mistaken identity, unintended write or misleading success message blocks release.

## 22. Final recommendations

1. **Approve the workflow and preservation plan before visual implementation.** Begin with controlled test data and decision-critical confirmations. Keep the existing backend, database, role boundaries, workbook formats and validation intact.
2. **Review the shell, dashboard and candidate list as the first visual set.** Confirm navigation visibility, numerical definitions, accessible table density and the distinction between people and applications. Reuse those patterns in forms and portals.
3. **Treat scope and persistence as design requirements.** Identify the destination of every import, the scope of every export, the owner of every score and the state of every saved decision. Let existing server responses define what the interface may promise.
4. **Track separate decisions explicitly.** Calendar arithmetic and cutoff handling, blacklist reconciliation, historical import defaults, policy differences, durable progress, authoritative finalization counts and schema parity need their own review. None has been changed during this audit.

**Handoff.** This document is the sole audit deliverable. Evidence is limited to the inspected commit, anonymous browser and HTTP checks, prior authenticated page loads, read-only local schema inspection and isolated calculations. Authenticated write flows, live model inference, protected-page visual behavior and production performance remain open verification items. No implementation has begun.

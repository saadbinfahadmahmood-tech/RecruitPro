# Responsive screening table

Base: RecruitPro-Criteria-Status-HR-Updated.zip. No database migrations or changes to the Ollama prompt, worker, or eligibility logic were made.

The four separate main screening fields are Ollama Status (report availability: Screened, Older, Pending), Ollama Remarks (stored evidence summary), HR Decision (eligible/ineligible/pending), and HR Remarks (editable multiline comments). ID, candidate name, and profile actions remain. The recruiter-entered Met/Not met assessment is preserved inside HR Decision as an expandable control. Ollama does not issue an overall applicant eligibility verdict. The AI status is derived from the stored report, not a new database field.

At widths of 960px or below the table switches to labelled candidate cards, with a single column at 520px or below. On larger screens, a compact fixed-layout table is used, with horizontal scrolling as a fallback. The remarks textarea and Save row button are associated with the decision form via the HTML form attribute. The JavaScript reads form.elements and tracks external associated controls, including disabling during saves. AJAX updates replace only the AI evidence cells while preserving HR draft changes.

Existing sorting, filters, pause/resume, confirmation dialogs, eligibility and HR assessment persistence, and Save All are retained. No new database column is needed if prior migrations are applied. Restore your local connection string and rebuild in Visual Studio. Local changes after the base release must be merged.

Validation: JavaScript syntax, Chromium fixture tests for responsive cards, desktop table, separate remarks, individual and bulk saves, conflicts, filters, live reports, and pause/resume. Browser tests use simulated backend responses, not a running ASP.NET server. Live .NET compilation, MySQL integration and Ollama responses remain untested.

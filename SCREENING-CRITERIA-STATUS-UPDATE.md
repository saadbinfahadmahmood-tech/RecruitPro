# Screening criteria status update

Based on Screening Report V4, including multi-level sorting.

- Added a dedicated saved Criteria status (HR) column: Met, Not met, Needs review, Pending.
- Renamed AI report status and AI-assisted remarks columns to distinguish report completion from recruiter assessment.
- The HR assessment filter, row controls and summary use the same labels. The saved chip updates only after a successful save, without refreshing.
- Existing application.hr_criteria_review stores the criteria hash and HR assessment; application.screening_review_json stores the evidence report and AI-assisted factual remarks. No additional migration is needed if previous migrations have been applied. Pending is represented by the absence of a current assessment/report.
- Ollama continues to retrieve evidence references; the C# service constructs remarks from verified database records. This release does not implement an AI-generated overall Met/Not met hiring verdict.
- Existing UI, sorting, dialogs, pause/resume, and batch saving are retained.

Restore your local connection string, build with your project's .NET SDK and verify against a backup database. Browser tests simulate backend responses, not live MySQL or Ollama.

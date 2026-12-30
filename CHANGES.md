# Recruit Pro - what was added

Same structure as Position: Controllers (IFormCollection + validation) -> Data Access Layer (static DAL, DataTable/foreach, no LINQ) -> Views (upperbox/lowerbox, form-element).

| Area | Pages |
|---|---|
| Positions | Edit, Details, Search, Export, qualifications, experience rows, cities (position_location) |
| Advertisements | Create, Edit, Details (applications + interviews), Delete, Search, Export |
| Candidates | Add, Edit, Details, Delete, Blacklist / Remove, Apply to ad, Search, Export |
| Intelligent Screening | /Screening - age (on closing date), gender, domicile, degree, experience; save + manual override |
| Interviews | /Interview, /Interviewer - schedule, panel, add/remove candidates |
| Attendance | /Attendance - Present / Absent / Excused |
| Evaluation | /Evaluation - 6 marks (50 total) per interviewer, ranking, Hired / Rejected / Pending |
| Experience Calculator | /Experience - overlaps counted once, keyword filter, quick date calculator |
| Dashboard | live counts + working Quick Actions |
| Login | cookie login on recruiter table; first run creates the first account |

No database changes are needed.

## Import (Candidate > Import against an advertisement)
Three optional application columns, matched by header name (case, spaces and symbols ignored):
- `Eligibility` (also `Eligible`, `Eligibility Status`) -> application.eligibility. Eligible / Ineligible (Not Eligible) / Pending Review; Yes/No also accepted. Blank or missing = Pending Review (as before). Unrecognised text = Pending Review + a warning in the preview.
- `Remarks` -> application.remarks (was already imported; Diary No / Ex-service / Govt. servant child text is still added in front of it).
- `Comments from HR` (also `HR Comments`, `Comments By HR`, `HR Remarks`) -> application.comments_from_hr. Blank or missing = empty.
The preview table now shows an Eligibility column.

- Responsive screening table: see SCREENING-RESPONSIVE-TABLE-UPDATE.md.

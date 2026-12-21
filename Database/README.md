# Screening and interviewer login upgrade

Run `2026-12-screening-and-panel.sql` once against your existing database. The migration adds storage for Ollama reviews and interviewer password hashes.

Interviewer accounts sign in with their full name and existing portal password. Set or reset a password under **Interviewers → Edit → Portal access**. Existing interviewer sessions are invalidated when the password changes.

For an empty database, configure `RecruiterSetup__Key` with an operator-only setup key before creating the first recruiter. Existing recruiters sign in with the email address on their account and their current password. Each recruiter needs a unique email address. If two portal accounts have the same full name, set distinct passwords so the portal can identify the correct account.

Configure `ConnectionStrings__DefaultConnection` for the existing database. For Ollama, set `Ollama__Enabled=true` and configure `Ollama__BaseUrl` and `Ollama__Model`. Enter the requirements in the advertisement’s **Hiring criteria** field. The screening page shows the model’s evidence and preserves the recruiter’s final eligibility decision.

## Legacy data import

Run `2026-12-legacy-import.sql` once to create the legacy key table. Open **Menu → Legacy data import** and download the combined workbook or an individual worksheet template.

Use a stable `Key` when creating a position, advertisement, interviewer, interview, qualification, or experience record. Reference that key in related rows, or write `id:123` for a record already in Recruit Pro. Candidate rows and related records use CNIC. For evaluations, include the candidate on the interview roster and assign the interviewer to its panel first. The combined workbook can include those relationships and resolves them automatically.

Preview checks the rows and references. Commit reruns validation and saves the workbook as a transaction. Existing records are skipped. Imported interviewers can sign in after a recruiter sets their portal password.

## CEO evaluation and action log

Back up the existing database, then apply `2026-12-ceo-evaluation-and-audit.sql` after the two upgrades above. Publish the updated app with your existing connection settings.

1. In **Interviewers → Edit**, set a portal password for the CEO's interviewer record and select **Enable CEO login**. Use the CEO’s full name and portal password on the separate CEO sign-in screen at `/Ceo/Login`.
2. In **Interviews**, assign the CEO and select at least one different person for the initial panel. With one enabled CEO, the scheduling form preselects that person. Set the optional CEO interview date if it is known. Edit existing or historically imported interviews to assign the CEO where a final review is still required.
3. Initial panel members save their own scores and use **Final save** to submit their recommendations. A missing, pending, draft, or negative evaluation keeps that candidate out of the CEO queue. Historical records entered with a blank evaluation status must be reviewed and saved or finalized before they qualify.
4. The CEO opens an assigned interview, checks the profile and six panel averages, and records a final decision and optional notes. **Hire** updates that candidate's interview outcome and hiring date. **Do not hire** records **Rejected**. The CEO can revise the remarks after saving. The app locks the final decision and underlying panel scores. Existing historical hiring decisions are preserved.
5. Recruiters can open **Menu → Action log** to see the authenticated actor, action, outcome, UTC time, and available record IDs. The log begins with this update. It does not record passwords, form comments, or workbook contents.

Candidate profiles are read-only in the interviewer and CEO portals. Interviewers can open candidates on their assigned roster. CEOs can open unanimously recommended candidates in their assigned interviews. Both roles can view the same candidate profile fields and history as recruiters. Access also applies to profile downloads.

Candidate search is available in recruiter attendance, recruiter evaluations, interviewer evaluations, and CEO evaluations. Enter a name, CNIC, or application ID. The action log describes changes in plain English and records eligibility transitions and attendance updates.

# Screening and interviewer login upgrade

Run `2026-12-screening-and-panel.sql` once against your existing database. The migration adds storage for Ollama reviews and interviewer password hashes.

Interviewer accounts sign in with their interviewer ID and a password. In **Interviewers → Edit**, set a password under **Interviewer portal access**. The ID is shown on the same page and in the interviewers list. Existing interviewer sessions are invalidated when the password changes.

For an empty database, configure `RecruiterSetup__Key` with an operator-only setup key before creating the first recruiter. Existing recruiter accounts can sign in with their current password.

Configure `ConnectionStrings__DefaultConnection` for the existing database. For Ollama, set `Ollama__Enabled=true` and configure `Ollama__BaseUrl` and `Ollama__Model`. Enter the requirements in the advertisement’s **Hiring criteria** field. The screening page shows the model’s evidence and preserves the recruiter’s final eligibility decision.

## Legacy data import

Run `2026-12-legacy-import.sql` once to create the legacy key table. Open **Menu → Legacy data import** and download the combined workbook or an individual worksheet template.

Use a stable `Key` when creating a position, advertisement, interviewer, interview, qualification, or experience record. Reference that key in related rows, or write `id:123` for a record already in Recruit Pro. Candidate rows and related records use CNIC. For evaluations, include the candidate on the interview roster and assign the interviewer to its panel first. The combined workbook can include those relationships and resolves them automatically.

Preview checks the rows and references. Commit reruns validation and saves the workbook as a transaction. Existing records are skipped. Imported interviewers can sign in after a recruiter sets their portal password.

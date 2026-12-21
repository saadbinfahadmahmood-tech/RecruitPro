# Recruit Pro upgrade

Open `Recruit Pro.slnx` with the .NET 10 SDK. Keep your existing MySQL database and apply the [screening and interviewer login migration](Database/README.md). Set the database connection string using environment configuration or local user secrets.

To enable Ollama, set `Ollama__Enabled=true`, point `Ollama__BaseUrl` to your Ollama server, and install the configured model. The default model is `qwen2.5:7b`. In **Intelligent Screening**, select an advertisement, confirm its hiring criteria, and select **Run Intelligent Screening**. Progress shows applications checked, reviews saved, failures, and records skipped. Ollama compares the criteria against documented qualifications and work history. Reviews appear separately from original application remarks and the HR eligibility decision. Candidate imports copy application remarks only from the **Remarks** column.

At `/Panel/Login`, interviewers sign in with their full name and the password set by a recruiter. Scores save automatically. **Final save** submits the current scores and marks them final. Editing a finalized score reopens it as a draft.

In **Intelligent Screening**, choose the advertisement or a scheduled interview and export the calling sheet. Use the **Eligible only** checkbox and the advanced candidate filters to select which records appear. In **Evaluation**, select an interview to see totals by HR eligibility and download the candidate and panel results.

For historical records, open **Menu → Legacy data import**. Download the combined workbook or individual templates, then preview and commit. See [Legacy data import](Database/README.md#legacy-data-import) for the database migration and record references.

For the separate CEO stage and recruiter action log, follow the [CEO evaluation and action log setup](Database/README.md#ceo-evaluation-and-action-log). Run the new database migration before starting this version.

Recruiters now sign in with their saved email address. Interviewers and CEOs use their saved full name. Existing passwords still work. If you already applied the CEO evaluation and audit migration, this update requires no additional database script.

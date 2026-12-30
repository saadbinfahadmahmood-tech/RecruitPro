# RecruitPro screening and UX revision

Based on the supplied RecruitPro-main(1).zip (December 23 snapshot). Existing interview, CEO, audit, import and reporting modules are retained. No new database column or migration is introduced by this revision. Existing screening/panel and CEO/audit migrations must already be applied (see Database/README.md). Back up the database and original project before upgrading.

## Setup

1. Extract the ZIP and open `Recruit Pro.slnx` in Visual Studio with .NET 10 SDK.
2. Set your existing MySQL connection string in appsettings.json or user secrets. The previously embedded database password was replaced with a placeholder. Do not commit credentials.
3. The original `qwen2.5:0.5b` setting is retained so existing installations do not unexpectedly fail. Optionally `ollama pull qwen2.5:3b` or `ollama pull qwen2.5:7b` and set `Ollama:Model` to the installed tag. Start Ollama if it is not already running.
4. Run the app, choose an advertisement, and run screening for pending eligibility records. Existing pending reviews can be rerun; reviewed eligible/ineligible applications are not overwritten. Older saved review formats remain readable until rerun.
5. The bundled font binary is omitted; copy your original `wwwroot/fonts/dm-sans-latin-wght-normal.woff2` locally if desired, otherwise the browser uses the system fallback.

## Screening contract

`AdvertisementScreening.cs` constructs a JSON payload with the original advertisement criteria, stable IDs for newline/semicolon-separated criteria, cutoff date and qualification/employment records. It does not send direct candidate identity fields or original documents. Criteria with multiple requirements in one line remain grouped; write one requirement per line for more precise evidence mapping. The model returns criterion IDs and a list of source IDs. The server accepts only known IDs and renders the original record text. Related evidence is not proof of meeting a requirement. Missing completion dates are explicitly flagged; total experience is not role-specific. The UI also displays all available records so a recruiter can inspect them even if the model returns no related sources. No model result changes eligibility. Non-job-related or unavailable fields are not supplied as candidate evidence. Free-text fields may contain unexpected personal information; review data and keep Ollama local.

The old exact-quote checks and all-text coverage check caused valid paraphrases to be rejected. The old status logic also converted most not_met responses to insufficient_evidence. New reviews use related_evidence or insufficient_evidence only, with HR responsible for the decision. The experience calculator caps completed employment at the as-of date before merging intervals. Manual date difference calculation remains unchanged.

## UX and API

- Quick search and status tabs filter committed eligibility locally. Bulk buttons stage decisions for currently visible rows only; a confirmation shows the count. The filter remains stable while drafting, so a row does not disappear until saved.
- Save all commits every dirty row in the loaded shortlist, including rows hidden by quick filters. Row Save remains available. Discard restores committed values. Advanced filter changes require saving or discarding drafts first. Clear all filters restores the full advertisement and resets search/status tabs.
- POST /Screening/SaveDecisions accepts a JSON batch of up to 5,000 distinct application IDs with advertisement ID, new eligibility/comment and expected old eligibility/comment. It uses the existing recruiter authorization and antiforgery token. The DAL uses a transaction, row locks, advertisement scoping, stale-edit checks, blacklist checks before marking eligible, parameterized SQL and per-row audit records. If any row fails, the transaction is not committed. The UI retains drafts on error.
- Advanced filters, save actions, screening start and latest review loading use fetch rather than top-level page navigation. Review loading changes evidence cells only, preserving HR drafts and current filters. If an advanced filter depends on AI result or saved eligibility, reapply it to recompute membership. Changing advertisement, opening profiles, other module navigation and downloads still use their normal behavior.
- Export continues to use committed decisions and submitted advanced filters, not unsaved drafts or quick filters. Sidebar defaults closed in the recruiter layout; menu and close controls toggle it. CSS adds responsive save controls, draft highlighting, and reduced-motion-aware transitions.

## Verification

`node --check wwwroot/js/site.js` passed. A Chromium fixture using the actual JS and simulated server responses passed: sidebar default/toggle, search, visible-only bulk staging, saving hidden drafts, batch payload, saved status badge, conflict retaining edits, discard, and AJAX clear filters. See `tests/screening_ui_fixture.py` (requires Python Playwright and Chromium; set CHROMIUM_PATH if needed). This is not a live ASP.NET/MySQL/Ollama integration test.

.NET SDK, live MySQL and Ollama are not available in the editing environment. Build and test in Visual Studio before deployment. Suggested checks: rerun pending review with missing degree end date and synonymous job title; verify no fabricated source IDs; check model timeout/invalid JSON; save 2 rows and confirm audit entries; try an invalid or blacklisted row in a batch and confirm rollback; simulate concurrent edits; check search and filters while screening runs; verify mobile layout and export. Existing app functionality outside screening was not comprehensively retested.

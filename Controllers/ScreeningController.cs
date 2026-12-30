using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ScreeningController(AdvertisementScreening screening, ScreeningRuns runs) : Controller
{
    [HttpGet]
    public IActionResult Index(int? advertisementId, Guid? runId) =>
        ShowScreening(advertisementId, new ScreeningFilterRequest(), runId);

    [HttpPost]
    public IActionResult Filter(int advertisementId, ScreeningFilterRequest filter) => ShowScreening(advertisementId, filter);

    private IActionResult ShowScreening(int? advertisementId, ScreeningFilterRequest filter, Guid? runId = null)
    {
        var model = new ScreeningViewModel
        {
            Advertisements = AdvertisementDAL.GetAdvertisementsForDropdown(),
            Filter = filter,
            OllamaEnabled = screening.Enabled
        };
        if (advertisementId is not > 0) return View("Index", model);

        var advertisement = AdvertisementDAL.GetAdvertisementByID(advertisementId.Value);
        if (advertisement == null) return NotFound();
        model.Advertisement = advertisement;
        if (runId is Guid id && runs.Get(RecruiterId, id, advertisement.advertisement_id) is { } progress)
        {
            model.RunId = id;
            model.RunProgress = progress;
        }
        else if (runs.GetActive(RecruiterId, advertisement.advertisement_id) is { } active)
        {
            model.RunId = active.Id;
            model.RunProgress = active.Progress;
        }
        else if (runId.HasValue)
        {
            TempData["Warning"] = "This screening run is no longer available. Any reviews already saved are shown below.";
        }
        model.Interviews = InterviewDAL.GetInterviewsByAdvertisementID(advertisementId.Value);
        var applications = ApplicationDAL.GetApplicationsByAdvertisementID(advertisementId.Value);
        model.ApplicationCount = applications.Count;

        Func<Application, bool> matches;
        try
        {
            matches = ScreeningFilters.CreatePredicate(filter, advertisement.expiry_date, (advertisement.hiring_criteria ?? "").Trim());
        }
        catch (ArgumentException error)
        {
            TempData["Error"] = error.Message;
            matches = _ => false;
        }

        List<Application> ordered;
        try { ordered = ScreeningFilters.Sort(applications.Where(matches), filter, advertisement.expiry_date, (advertisement.hiring_criteria ?? "").Trim()); }
        catch (ArgumentException error) { TempData["Error"] = error.Message; ordered = []; }
        model.Rows = ordered.Select(application => new ScreeningRow
        {
            application = application,
            reasons = application.remarks ?? "",
            Review = AdvertisementScreening.Read(application.screening_review_json, (advertisement.hiring_criteria ?? "").Trim())
        }).ToList();
        return View("Index", model);
    }

    private string RecruiterId => User.FindFirst("recruiter_id")!.Value;

    [HttpGet]
    public IActionResult Progress(Guid id)
    {
        var progress = runs.Get(RecruiterId, id);
        return progress == null ? NotFound() : Json(progress);
    }

    [HttpPost]
    public IActionResult Pause(Guid id, bool paused)
    {
        var progress = runs.SetPaused(RecruiterId, id, paused);
        return progress == null ? NotFound() : Json(progress);
    }

    [HttpPost]
    public IActionResult Run(int advertisementId, bool rerun = false)
    {
        var advertisement = AdvertisementDAL.GetAdvertisementByID(advertisementId);
        if (advertisement == null) return NotFound();

        if (!screening.Enabled)
            TempData["Error"] = "Intelligent Screening is disabled. Enable Ollama in the app settings to run it.";
        else if (string.IsNullOrWhiteSpace(advertisement.hiring_criteria))
            TempData["Warning"] = "Add hiring criteria to this advertisement before running Intelligent Screening.";
        else if (!ApplicationDAL.HasScreeningReviewColumn())
            TempData["Error"] = "Apply Database/2026-12-screening-and-panel.sql before running Intelligent Screening.";
        else
        {
            var pending = ApplicationDAL.GetApplicationsByAdvertisementID(advertisementId)
                .Where(a => a.eligibility is null or ApplicationEligibility.PendingReview)
                .Where(a => rerun || AdvertisementScreening.Read(a.screening_review_json, (advertisement.hiring_criteria ?? "").Trim())?.Version != ScreeningReview.CurrentVersion)
                .Select(a => new Application
                {
                    application_id = a.application_id, advertisement_id = a.advertisement_id, cnic = a.cnic
                }).ToList();

            if (pending.Count == 0)
                TempData["Warning"] = "No pending applications need a new screening report. Select rescreen to replace existing reports.";
            else if (runs.TryStart(RecruiterId, advertisement, pending, out var runId, out var error))
                return RedirectToAction(nameof(Index), new { advertisementId, runId });
            else
                TempData["Warning"] = error;
        }

        return RedirectToAction(nameof(Index), new { advertisementId });
    }

    [HttpPost]
    public IActionResult ExportCallingSheet(int advertisementId, int? interviewId, bool eligibleOnly, ScreeningFilterRequest filter)
    {
        var advertisement = AdvertisementDAL.GetAdvertisementByID(advertisementId);
        if (advertisement == null) return NotFound();
        var interview = interviewId.HasValue ? InterviewDAL.GetInterviewByID(interviewId.Value) : null;
        if (interviewId.HasValue && (interview == null || interview.advertisement_id != advertisementId)) return NotFound();

        Func<Application, bool> matches;
        try
        {
            matches = ScreeningFilters.CreatePredicate(filter, advertisement.expiry_date, (advertisement.hiring_criteria ?? "").Trim());
        }
        catch (ArgumentException error)
        {
            TempData["Error"] = error.Message;
            return RedirectToAction(nameof(Index), new { advertisementId });
        }

        var included = interview?.CandidatesInterviews.Select(candidate => candidate.application_id).ToHashSet();
        var applications = ApplicationDAL.GetApplicationsByAdvertisementID(advertisementId)
            .Where(item => (included == null || included.Contains(item.application_id)) &&
                (!eligibleOnly || item.eligibility == ApplicationEligibility.Eligible) && matches(item));
        return File(RecruitmentReports.CallingSheet(advertisement, interview, applications), ExcelExporter.ContentType,
            $"Calling-sheet-{advertisementId}.xlsx");
    }

    [HttpPost]
    public IActionResult SaveDecisions([FromBody] ScreeningDecisionBatch? batch)
    {
        if (!ModelState.IsValid || batch?.Edits is not { Count: > 0 and <= 5000 } edits || batch.AdvertisementId <= 0 ||
            edits.Any(e => e == null || e.ApplicationId <= 0 || !Enum.IsDefined(typeof(ApplicationEligibility), e.Eligibility) ||
                !Enum.IsDefined(typeof(ApplicationEligibility), e.ExpectedEligibility) || e.Comments?.Length > 500 || e.ExpectedComments?.Length > 500) ||
            edits.Select(e => e.ApplicationId).Distinct().Count() != edits.Count)
            return BadRequest(new { message = "Invalid decisions. Select up to 5,000 distinct applications and use comments of at most 500 characters." });
        var error = ApplicationDAL.SaveDecisions(batch.AdvertisementId, edits, User);
        if (error != null) return Conflict(new { message = error });
        AuditTrail.MarkRecorded(HttpContext);
        return Json(new { saved = edits.Count });
    }

    [HttpPost]
    public IActionResult SetEligibility(int applicationId, int advertisementId, int eligibility, string? comments, string? criteriaAssessment = null, string? expectedCriteriaReview = null, string? criteriaHash = null)
    {
        if (!Enum.IsDefined(typeof(ApplicationEligibility), eligibility) || comments?.Length > 500)
        {
            TempData["Error"] = "Choose a valid decision and keep the HR comment within 500 characters.";
        }
        else if (ApplicationDAL.SaveDecisions(advertisementId, [new ScreeningDecisionEdit(applicationId, eligibility, comments, -1, null, criteriaAssessment, expectedCriteriaReview, criteriaHash)], User) != null)
        {
            TempData["Error"] = "Application not found or the decision violates a business rule.";
        }
        else
        {
            AuditTrail.MarkRecorded(HttpContext);
            TempData["Success"] = "Eligibility updated.";
        }
        return RedirectToAction(nameof(Index), new { advertisementId });
    }
}

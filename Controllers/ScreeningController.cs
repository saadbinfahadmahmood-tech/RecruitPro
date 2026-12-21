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
            matches = ScreeningFilters.CreatePredicate(filter, advertisement.expiry_date, advertisement.hiring_criteria.Trim());
        }
        catch (ArgumentException error)
        {
            TempData["Error"] = error.Message;
            matches = _ => false;
        }

        model.Rows = applications.Where(matches).Select(application => new ScreeningRow
        {
            application = application,
            reasons = application.remarks ?? "",
            Review = AdvertisementScreening.Read(application.screening_review_json, advertisement.hiring_criteria.Trim())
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
    public IActionResult Run(int advertisementId)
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
                .Select(a => new Application
                {
                    application_id = a.application_id, advertisement_id = a.advertisement_id, cnic = a.cnic
                }).ToList();

            if (pending.Count == 0)
                TempData["Warning"] = "There are no pending applications for this advertisement.";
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
            matches = ScreeningFilters.CreatePredicate(filter, advertisement.expiry_date, advertisement.hiring_criteria.Trim());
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
    public IActionResult SetEligibility(int applicationId, int advertisementId, int eligibility, string? comments)
    {
        if (!Enum.IsDefined(typeof(ApplicationEligibility), eligibility) || comments?.Length > 500)
        {
            TempData["Error"] = "Choose a valid decision and keep the HR comment within 500 characters.";
        }
        else if (!ApplicationDAL.UpdateEligibility(applicationId, advertisementId, (ApplicationEligibility)eligibility, comments, User))
        {
            TempData["Error"] = "This application was not found in the selected advertisement.";
        }
        else
        {
            AuditTrail.MarkRecorded(HttpContext);
            TempData["Success"] = "Eligibility updated.";
        }
        return RedirectToAction(nameof(Index), new { advertisementId });
    }
}

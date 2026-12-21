using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Controllers;

[Authorize(Policy = "CEO")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CeoController : Controller
{
    public const string Scheme = "CeoCookie";
    private int CeoId => int.Parse(User.FindFirst("ceo_id")!.Value);

    [AllowAnonymous, HttpGet]
    public IActionResult Login() => View();

    [AllowAnonymous, HttpPost, EnableRateLimiting("sign-in")]
    public async Task<IActionResult> Login(string? name, string? password)
    {
        if (PanelCredentials.Authenticate(name, password, ceo: true) is not { } record)
        {
            TempData["Error"] = "Invalid CEO name or password.";
            return View();
        }

        var identity = new ClaimsIdentity([
            new Claim("ceo_id", record.Id.ToString()),
            new Claim(ClaimTypes.Name, record.Name),
            new Claim("panel_credential_version", PanelCredentials.Version(record.Hash))
        ], Scheme);
        await HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity));
        AuditTrail.SignedIn(HttpContext, "CEO", record.Id.ToString(), record.Name);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(Scheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Index(int? interviewId)
    {
        var interviews = CeoDAL.Interviews(CeoId);
        if (interviewId.HasValue && !interviews.Any(interview => interview.Id == interviewId.Value))
            return StatusCode(403);
        return View(new CeoDashboard(interviews, interviewId,
            interviewId.HasValue ? CeoDAL.Candidates(interviewId.Value, CeoId) : []));
    }

    private Candidate? FindProfile(int interviewId, int applicationId)
    {
        var result = CeoDAL.Candidates(interviewId, CeoId, applicationId).SingleOrDefault();
        if (result == null) return null;
        return CandidateDAL.GetCandidateDetailsByCNIC(result.Cnic);
    }

    [HttpGet]
    public IActionResult Profile(int interviewId, int applicationId)
    {
        var candidate = FindProfile(interviewId, applicationId);
        if (candidate == null) return StatusCode(403);
        if (candidate.status == CandidateStatus.Blacklisted)
            ViewBag.BlacklistReason = CandidateDAL.GetBlacklistReason(candidate.cnic);
        return View(candidate);
    }

    [HttpGet]
    public IActionResult ExportProfile(int interviewId, int applicationId)
    {
        var candidate = FindProfile(interviewId, applicationId);
        if (candidate == null) return StatusCode(403);
        return File(RecruitmentReports.CandidateProfile(candidate), ExcelExporter.ContentType, "Candidate-profile.xlsx");
    }

    [HttpPost]
    public IActionResult UpdateRemarks(int interviewId, int applicationId, string? remarks)
    {
        if (!ModelState.IsValid || interviewId <= 0 || applicationId <= 0 || remarks?.Length > 1000)
            return BadRequest();
        if (!CeoDAL.UpdateRemarks(interviewId, CeoId, applicationId, remarks?.Trim() ?? "", User.Identity?.Name))
            return StatusCode(403);

        AuditTrail.MarkRecorded(HttpContext);
        TempData["Success"] = "CEO remarks saved.";
        return RedirectToAction(nameof(Index), new { interviewId });
    }

    [HttpPost]
    public IActionResult ChangeDecision(int interviewId, int applicationId,
    string? expectedDecision, string? reason)
    {
        reason = reason?.Trim();
        if (!ModelState.IsValid || interviewId <= 0 || applicationId <= 0 ||
            expectedDecision is not ("Hired" or "Rejected") ||
            reason is not { Length: >= 1 and <= 160 })
            return BadRequest();

        if (!CeoDAL.Interviews(CeoId).Any(interview => interview.Id == interviewId))
            return StatusCode(403);

        if (!CeoDAL.ChangeDecision(interviewId, CeoId, applicationId,
            expectedDecision, reason, User.Identity?.Name))
        {
            TempData["Error"] = "The decision could not be changed. Check the currently saved decision.";
        }
        else
        {
            AuditTrail.MarkRecorded(HttpContext);
            TempData["Success"] = "CEO hiring decision updated.";
        }

        return RedirectToAction(nameof(Index), new { interviewId });
    }


    [HttpPost]
    public IActionResult Decision(int interviewId, int applicationId, string? decision, string? comments)
    {
        if (interviewId <= 0 || applicationId <= 0 || decision is not ("Hired" or "Rejected") || comments?.Length > 1000)
            return BadRequest();
        if (!CeoDAL.Interviews(CeoId).Any(interview => interview.Id == interviewId)) return StatusCode(403);

        string? error = CeoDAL.SaveDecision(interviewId, CeoId, applicationId, decision, comments?.Trim() ?? "",
            User.Identity?.Name);
        if (error == null) TempData["Success"] = decision == "Hired" ? "Candidate marked Hired." : "Final decision saved.";
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Index), new { interviewId });
    }
}

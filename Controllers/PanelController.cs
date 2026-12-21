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

[Authorize(Policy = "Panel")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PanelController : Controller
{
    private const string Scheme = "PanelCookie";
    private int PanelId => int.Parse(User.FindFirst("interviewer_id")!.Value);

    private bool Assigned(int id) => SqlHelper.ExecuteQuery(
        """
        SELECT 1 FROM interview_interviewer pp
        LEFT JOIN interview_ceo ic ON ic.interview_id=pp.interview_id AND ic.interviewer_id=pp.interviewer_id
        WHERE pp.interview_id=@i AND pp.interviewer_id=@p AND ic.interviewer_id IS NULL;
        """,
        [SqlHelper.Param("@i", id), SqlHelper.Param("@p", PanelId)]).Rows.Count > 0;

    private bool CanViewCandidate(int interviewId, string cnic) =>
        Assigned(interviewId) && InterviewDAL.GetCandidatesByInterviewID(interviewId).Any(candidate => candidate.cnic == cnic);

    [AllowAnonymous, HttpGet]
    public IActionResult Login() => View();

    [AllowAnonymous, HttpPost, EnableRateLimiting("sign-in")]
    public async Task<IActionResult> Login(string? name, string? password)
    {
        if (PanelCredentials.Authenticate(name, password) is not { } record)
        {
            TempData["Error"] = "Invalid interviewer name or password.";
            return View();
        }

        var identity = new ClaimsIdentity([
            new Claim("interviewer_id", record.Id.ToString()),
            new Claim(ClaimTypes.Name, record.Name),
            new Claim("panel_credential_version", PanelCredentials.Version(record.Hash))
        ], Scheme);
        await HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity));
        AuditTrail.SignedIn(HttpContext, "Interviewer", record.Id.ToString(), record.Name);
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
        if (interviewId is int selected && !Assigned(selected)) return StatusCode(403);
        ViewBag.Interviews = InterviewDAL.GetAllInterviewsList().Where(item => Assigned(item.interview_id)).ToList();
        ViewBag.InterviewId = interviewId;
        var results = new List<Interview_Evaluation>();
        if (interviewId is int id)
        {
            foreach (var candidate in InterviewDAL.GetCandidatesByInterviewID(id))
            {
                var evaluation = InterviewDAL.GetEvaluationsByInterviewAndCandidate(id, candidate.cnic)
                    .FirstOrDefault(item => item.interviewer_id == PanelId) ??
                    new Interview_Evaluation { interview_id = id, cnic = candidate.cnic, remarks = EvaluationRemarks.DecisionPending };
                evaluation.interviewer_name = candidate.candidate_name;
                evaluation.application_id = candidate.application_id;
                evaluation.ceo_final = candidate.ceo_final;
                results.Add(evaluation);
            }
        }
        return View(results);
    }

    [HttpGet]
    public IActionResult Profile(int interviewId, string cnic)
    {
        if (!CanViewCandidate(interviewId, cnic)) return StatusCode(403);
        var candidate = CandidateDAL.GetCandidateDetailsByCNIC(cnic);
        if (candidate == null) return NotFound();
        if (candidate.status == CandidateStatus.Blacklisted)
            ViewBag.BlacklistReason = CandidateDAL.GetBlacklistReason(candidate.cnic);
        return View(candidate);
    }

    [HttpGet]
    public IActionResult Export(int interviewId)
    {
        if (!Assigned(interviewId)) return StatusCode(403);
        var interview = InterviewDAL.GetInterviewByID(interviewId);
        return interview == null ? NotFound() :
            File(RecruitmentReports.Evaluations(interview, interviewerId: PanelId), ExcelExporter.ContentType, $"My-evaluations-{interviewId}.xlsx");
    }

    [HttpGet]
    public IActionResult ExportProfile(int interviewId, string cnic)
    {
        if (!CanViewCandidate(interviewId, cnic)) return StatusCode(403);
        var candidate = CandidateDAL.GetCandidateDetailsByCNIC(cnic);
        if (candidate == null) return NotFound();
        return File(RecruitmentReports.CandidateProfile(candidate), ExcelExporter.ContentType, "Candidate-profile.xlsx");
    }

    [HttpPost]
    public IActionResult Save([FromForm(Name = "interview_id")] int interviewId, [FromForm] string cnic,
        [FromForm] Evaluation_Score? score, [FromForm] EvaluationRemarks remarks, [FromForm] string? comments)
    {
        if (!CanViewCandidate(interviewId, cnic)) return StatusCode(403);
        var input = Request.Form;
        if (!ModelState.IsValid || score == null || comments?.Length > 1000 ||
            new[] { "qualification_marks", "experience_marks", "administrative_marks",
                "general_knowledge_marks", "physical_appearance_marks", "communication_marks" }
                .Any(mark => !input.TryGetValue("score." + mark, out var value) || value.Count != 1 || !int.TryParse(value[0], out _)) ||
            score.qualification_marks is < 0 or > 10 || score.experience_marks is < 0 or > 10 ||
            score.administrative_marks is < 0 or > 15 || score.general_knowledge_marks is < 0 or > 5 ||
            score.physical_appearance_marks is < 0 or > 5 || score.communication_marks is < 0 or > 5 ||
            !Enum.IsDefined(remarks))
            return BadRequest();

        try
        {
            InterviewDAL.SaveEvaluation(new Interview_Evaluation
            {
                interview_id = interviewId, cnic = cnic, interviewer_id = PanelId,
                status = "Draft", remarks = remarks, comments = comments ?? "", score = score
            });
        }
        catch (InvalidOperationException error)
        {
            return Conflict(error.Message);
        }
        return Ok();
    }

    [HttpPost]
    public IActionResult FinalizeSheet(int interviewId)
    {
        if (!Assigned(interviewId)) return StatusCode(403);
        InterviewDAL.FinalizePanelSheet(interviewId, PanelId);
        return Ok();
    }
}

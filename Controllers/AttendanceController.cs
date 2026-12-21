using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Models;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using Recruit_Pro.Data_Access_Layer;

namespace Recruit_Pro.Controllers
{
    // Marks Present / Absent / Excused for every candidate of an interview
    public class AttendanceController : Controller
    {
        public IActionResult Index(int? interviewId)
        {
            ViewBag.Interviews = InterviewDAL.GetAllInterviewsList();
            Interview? interview = null;
            if (interviewId.HasValue && interviewId.Value > 0)
            {
                interview = InterviewDAL.GetInterviewByID(interviewId.Value);
                if (interview == null)
                {
                    return NotFound();
                }
            }
            return View(interview);
        }

        [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Export(int interviewId)
        {
            var interview = InterviewDAL.GetInterviewByID(interviewId);
            if (interview == null) return NotFound();
            var rows = interview.CandidatesInterviews.Select(candidate => new List<string>
                { candidate.candidate_name, candidate.cnic, candidate.application_id.ToString(),
                    RecruitmentReports.Eligibility(candidate.eligibility), candidate.attendance_status.ToString() }).ToList();
            return File(ExcelExporter.Export("Attendance", ["Candidate", "CNIC", "Application ID", "HR eligibility", "Attendance"], rows),
                ExcelExporter.ContentType, $"Attendance-{interviewId}.xlsx");
        }

        [HttpPost]
        public IActionResult Save(IFormCollection form)
        {
            int interviewId;
            int.TryParse(form["interview_id"], out interviewId);
            string[] cnics = form["cnic"].ToArray()!;
            string[] statuses = form["status"].ToArray()!;
            string[] initial = form["initial_status"].ToArray()!;
            if (InterviewDAL.GetInterviewByID(interviewId) == null) return NotFound();
            if (cnics.Length != statuses.Length || cnics.Length != initial.Length) return BadRequest();

            var changes = new Dictionary<string, AttendanceStatus>();
            for (int i = 0; i < cnics.Length; i++)
            {
                if (!Enum.TryParse<AttendanceStatus>(statuses[i], true, out var status) || !Enum.IsDefined(status))
                    return BadRequest();
                if (!int.TryParse(initial[i], out int original) || (int)status != original)
                    changes[cnics[i]] = status;
            }

            int saved = changes.Count == 0 ? 0 : InterviewDAL.UpdateAttendance(interviewId, changes, User);
            if (saved > 0) AuditTrail.MarkRecorded(HttpContext);
            TempData["Success"] = saved > 0 ? $"Updated attendance for {saved} candidate(s)." : "No attendance changes to save.";
            return RedirectToAction("Index", new { interviewId = interviewId });
        }
    }
}

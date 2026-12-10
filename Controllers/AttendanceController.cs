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
            int saved = 0;
            for (int i = 0; i < cnics.Length && i < statuses.Length; i++)
            {
                AttendanceStatus status;
                if (Enum.TryParse<AttendanceStatus>(statuses[i], true, out status) && Enum.IsDefined(typeof(AttendanceStatus), status))
                {
                    InterviewDAL.UpdateAttendance(interviewId, cnics[i] ?? "", status);
                    saved++;
                }
            }
            TempData["Success"] = "Attendance saved for " + saved + " candidate(s).";
            return RedirectToAction("Index", new { interviewId = interviewId });
        }
    }
}

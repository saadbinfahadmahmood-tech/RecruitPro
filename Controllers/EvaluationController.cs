using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Models;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using Recruit_Pro.Data_Access_Layer;

namespace Recruit_Pro.Controllers
{
    // Interview marks (out of 50) given by every interviewer of the panel, and the final decision
    public class EvaluationController : Controller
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
                // highest marks first
                interview.CandidatesInterviews.Sort(delegate (Candidate_Interview a, Candidate_Interview b)
                {
                    return b.total_marks.CompareTo(a.total_marks);
                });
            }
            return View(interview);
        }

        [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Export(int interviewId, string? cnic)
        {
            var interview = InterviewDAL.GetInterviewByID(interviewId);
            if (interview == null || (cnic != null && !interview.CandidatesInterviews.Any(candidate => candidate.cnic == cnic)))
                return NotFound();
            return File(RecruitmentReports.Evaluations(interview, cnic), ExcelExporter.ContentType, $"Evaluations-{interviewId}.xlsx");
        }

        public IActionResult Evaluate(int interviewId, string cnic, int? interviewerId)
        {
            Interview interview = InterviewDAL.GetInterviewByID(interviewId);
            if (interview == null)
            {
                return NotFound();
            }
            Candidate_Interview? candidateInterview = null;
            foreach (Candidate_Interview ci in interview.CandidatesInterviews)
            {
                if (ci.cnic == cnic) candidateInterview = ci;
            }
            if (candidateInterview == null)
            {
                return NotFound();
            }
            ViewBag.Interview = interview;
            ViewBag.Evaluations = InterviewDAL.GetEvaluationsByInterviewAndCandidate(interviewId, cnic);
            ViewBag.InterviewerId = interviewerId;
            if (candidateInterview.ceo_final)
                ViewBag.CeoDecision = CeoDAL.Decisions(interviewId).GetValueOrDefault(candidateInterview.application_id);
            return View("EvaluationForm", candidateInterview);
        }

        [HttpPost]
        public IActionResult Save(IFormCollection form)
        {
            Interview_Evaluation model = new Interview_Evaluation();
            int.TryParse(form["interview_id"], out int interviewId);
            int.TryParse(form["interviewer_id"], out int interviewerId);
            model.interview_id = interviewId;
            model.interviewer_id = interviewerId;
            model.cnic = form["cnic"].ToString();
            model.comments = form["comments"].ToString();
            EvaluationRemarks remarks;
            if (Enum.TryParse<EvaluationRemarks>(form["remarks"], true, out remarks) && Enum.IsDefined(typeof(EvaluationRemarks), remarks))
                model.remarks = remarks;
            else
                model.remarks = EvaluationRemarks.DecisionPending;
            model.status = model.remarks == EvaluationRemarks.DecisionPending ? "Draft" : "Final";

            model.score.qualification_marks = ReadMarks(form["qualification_marks"]);
            model.score.experience_marks = ReadMarks(form["experience_marks"]);
            model.score.administrative_marks = ReadMarks(form["administrative_marks"]);
            model.score.general_knowledge_marks = ReadMarks(form["general_knowledge_marks"]);
            model.score.physical_appearance_marks = ReadMarks(form["physical_appearance_marks"]);
            model.score.communication_marks = ReadMarks(form["communication_marks"]);

            // limits of the evaluation_score table
            string? error = null;
            if (interviewerId <= 0) error = "Please select the interviewer.";
            else if (model.score.qualification_marks < 0 || model.score.qualification_marks > 10) error = "Qualification marks must be between 0 and 10.";
            else if (model.score.experience_marks < 0 || model.score.experience_marks > 10) error = "Experience marks must be between 0 and 10.";
            else if (model.score.administrative_marks < 0 || model.score.administrative_marks > 15) error = "Administrative marks must be between 0 and 15.";
            else if (model.score.general_knowledge_marks < 0 || model.score.general_knowledge_marks > 5) error = "General knowledge marks must be between 0 and 5.";
            else if (model.score.physical_appearance_marks < 0 || model.score.physical_appearance_marks > 5) error = "Physical appearance marks must be between 0 and 5.";
            else if (model.score.communication_marks < 0 || model.score.communication_marks > 5) error = "Communication marks must be between 0 and 5.";

            if (error == null)
            {
                Candidate_Interview? ci = FindCandidate(interviewId, model.cnic);
                if (ci == null) error = "The candidate is not part of this interview.";
                else if (ci.attendance_status != AttendanceStatus.Present) error = "Only candidates marked Present can be evaluated. Please mark the attendance first.";
            }
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Evaluate", new { interviewId = interviewId, cnic = model.cnic, interviewerId = interviewerId });
            }

            try
            {
                InterviewDAL.SaveEvaluation(model);
                TempData["Success"] = "Evaluation saved.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving evaluation: {ex.Message}");
                TempData["Error"] = "The evaluation could not be saved. Is the interviewer part of this interview's panel?";
            }
            return RedirectToAction("Evaluate", new { interviewId = interviewId, cnic = model.cnic });
        }

        [HttpPost]
        public IActionResult DeleteEvaluation(int evaluationId, int interviewId, string cnic)
        {
            if (InterviewDAL.DeleteEvaluation(evaluationId, interviewId, cnic))
                TempData["Success"] = "Evaluation deleted.";
            else
                TempData["Error"] = "This evaluation could not be deleted. It may be locked by a final CEO decision.";
            return RedirectToAction("Evaluate", new { interviewId = interviewId, cnic = cnic });
        }

        private static int ReadMarks(string value)
        {
            int marks;
            return int.TryParse(value, out marks) ? marks : -1;
        }

        private static Candidate_Interview? FindCandidate(int interviewId, string cnic)
        {
            foreach (Candidate_Interview ci in InterviewDAL.GetCandidatesByInterviewID(interviewId))
            {
                if (ci.cnic == cnic) return ci;
            }
            return null;
        }
    }
}

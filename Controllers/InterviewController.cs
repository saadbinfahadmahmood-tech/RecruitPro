using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Business_Logic_Layer;

namespace Recruit_Pro.Controllers
{
    public class InterviewController : Controller
    {
        public IActionResult Index(string? search)
        {
            List<Interview> interviews = FilterInterviews(InterviewDAL.GetAllInterviewsList(), search);
            ViewBag.Search = search;
            return View(interviews);
        }

        public IActionResult Details(int id)
        {
            Interview interview = InterviewDAL.GetInterviewByID(id);
            if (interview == null)
            {
                return NotFound();
            }
            ViewBag.Addable = InterviewDAL.GetEligibleApplicationsNotInInterview(interview.advertisement_id, id);
            return View("InterviewDetails", interview);
        }

        // Step 1: pick the advertisement (advertisementId = 0), step 2: date, panel and candidates
        public IActionResult Create(int? advertisementId)
        {
            Interview interview = null!;
            if (advertisementId.HasValue && advertisementId.Value > 0)
            {
                interview = new Interview { advertisement_id = advertisementId.Value, interview_date = DateTime.Today.AddDays(1).AddHours(9) };
                ViewBag.Eligible = InterviewDAL.GetEligibleApplicationsNotInInterview(advertisementId.Value, 0);
            }
            return View("InterviewForm", interview);
        }

        [HttpPost]
        public IActionResult Create(IFormCollection form)
        {
            Interview model = new Interview();
            int advertisementId;
            int.TryParse(form["advertisement_id"], out advertisementId);
            model.advertisement_id = advertisementId;
            model.recruiter_id = User.RecruiterId();
            model.ceo_id = ReadCeo(form);
            var ceoDate = form["ceo_interview_date"].ToString();
            if (!string.IsNullOrWhiteSpace(ceoDate))
                model.ceo_interview_date = DateTime.TryParse(ceoDate, out DateTime finalDate) ? finalDate : DateTime.MinValue;
            DateTime date;
            if (DateTime.TryParse(form["interview_date"], out date))
                model.interview_date = date;
            List<int> interviewerIds = ReadIds(form["interviewer_ids"].ToArray()!);

            List<Application> selected = new List<Application>();
            List<Application> eligible = InterviewDAL.GetEligibleApplicationsNotInInterview(advertisementId, 0);
            List<int> applicationIds = ReadIds(form["application_ids"].ToArray()!);
            foreach (Application app in eligible)
            {
                if (applicationIds.Contains(app.application_id)) selected.Add(app);
            }

            ViewBag.SelectedPanel = interviewerIds.ToHashSet();
            ViewBag.SelectedCandidates = applicationIds.ToHashSet();
            string? error = ValidateInterview(model, interviewerIds);
            if (error != null)
            {
                TempData["Error"] = error;
                ViewBag.Eligible = eligible;
                return View("InterviewForm", model);
            }
            try
            {
                int id = InterviewDAL.InsertInterview(model, interviewerIds, selected);
                TempData["Success"] = "Interview scheduled.";
                return RedirectToAction("Details", new { id = id });
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                ViewBag.Eligible = eligible;
                return View("InterviewForm", model);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error inserting interview: {ex.Message}");
                TempData["Error"] = "The interview could not be saved:";
                ViewBag.Eligible = eligible;
                return View("InterviewForm", model);
            }
        }

        public IActionResult Edit(int id)
        {
            Interview interview = InterviewDAL.GetInterviewByID(id);
            if (interview == null)
            {
                return NotFound();
            }
            return View("InterviewForm", interview);
        }

        [HttpPost]
        public IActionResult Edit(IFormCollection form)
        {
            Interview model = new Interview();
            int id;
            int.TryParse(form["interview_id"], out id);
            model.interview_id = id;
            model.ceo_id = ReadCeo(form);
            var ceoDate = form["ceo_interview_date"].ToString();
            if (!string.IsNullOrWhiteSpace(ceoDate))
                model.ceo_interview_date = DateTime.TryParse(ceoDate, out DateTime finalDate) ? finalDate : DateTime.MinValue;
            DateTime date;
            if (DateTime.TryParse(form["interview_date"], out date))
                model.interview_date = date;
            List<int> interviewerIds = ReadIds(form["interviewer_ids"].ToArray()!);
            string? error = ValidateInterview(model, interviewerIds);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Edit", new { id = id });
            }
            try
            {
                InterviewDAL.UpdateInterview(model, interviewerIds);
                TempData["Success"] = "Interview updated.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Edit", new { id });
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error updating interview {id}: {ex.Message}");
                TempData["Error"] = "A panel member who has already evaluated candidates cannot be removed.";
                return RedirectToAction("Edit", new { id = id });
            }
            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        public IActionResult AddCandidates(int id, int[]? applicationIds)
        {
            Interview interview = InterviewDAL.GetInterviewByID(id);
            if (interview == null)
            {
                return NotFound();
            }
            List<Application> selected = new List<Application>();
            if (applicationIds != null)
            {
                foreach (Application app in InterviewDAL.GetEligibleApplicationsNotInInterview(interview.advertisement_id, id))
                {
                    if (Array.IndexOf(applicationIds, app.application_id) >= 0) selected.Add(app);
                }
            }
            InterviewDAL.AddCandidates(id, selected);
            TempData["Success"] = selected.Count + " candidate(s) added.";
            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        public IActionResult RemoveCandidate(int id, string cnic)
        {
            try
            {
                InterviewDAL.RemoveCandidate(id, cnic);
                TempData["Success"] = "Candidate removed from the interview.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error removing candidate {cnic} from interview {id}: {ex.Message}");
                TempData["Error"] = "The candidate could not be removed.";
            }
            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            try
            {
                InterviewDAL.DeleteInterview(id);
                TempData["Success"] = "Interview deleted.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error deleting interview {id}: {ex.Message}");
                TempData["Error"] = "The interview could not be deleted.";
            }
            return RedirectToAction("Index");
        }

        // ------------------------------------------------------------------ helpers

        private static List<int> ReadIds(string[] values)
        {
            List<int> ids = new List<int>();
            foreach (string value in values)
            {
                int id;
                if (int.TryParse(value, out id) && !ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        private static int? ReadCeo(IFormCollection form) =>
            int.TryParse(form["ceo_id"], out int id) && id > 0 ? id : null;

        private static string? ValidateInterview(Interview model, List<int> interviewerIds)
        {
            if (model.interview_date == DateTime.MinValue) return "Interview date and time are required.";
            if (model.ceo_interview_date < model.interview_date)
                return "The CEO interview must be scheduled at or after the initial panel interview.";
            if (!model.ceo_id.HasValue) return "Select the CEO for the final stage.";
            if (interviewerIds.Contains(model.ceo_id.Value)) return "Choose initial panel members separately from the CEO.";
            if (interviewerIds.Count == 0) return "Please select at least one interviewer for the panel.";
            return null;
        }

        private static List<Interview> FilterInterviews(List<Interview> interviews, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return interviews;
            }
            string s = search.Trim().ToLowerInvariant();
            List<Interview> result = new List<Interview>();
            foreach (Interview i in interviews)
            {
                if (i.interview_id.ToString() == s || i.position_title.ToLowerInvariant().Contains(s) || i.interview_date.ToString("dd-MMM-yyyy").ToLowerInvariant().Contains(s))
                {
                    result.Add(i);
                }
            }
            return result;
        }
    }
}

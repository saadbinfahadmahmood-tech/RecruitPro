using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Business_Logic_Layer;

namespace Recruit_Pro.Controllers
{
    public class AdvertisementController : Controller
    {
        public IActionResult Index(string? search)
        {
            List<Advertisement> advertisements = FilterAdvertisements(AdvertisementDAL.GetAllAdvertisementsList(), search);
            ViewBag.Search = search;
            return View(advertisements);
        }

        public IActionResult Details(int id)
        {
            Advertisement advertisement = AdvertisementDAL.GetAdvertisementDetailsByID(id);
            if (advertisement == null)
            {
                return NotFound();
            }
            return View("AdvertisementDetails", advertisement);
        }

        public IActionResult Create()
        {
            Advertisement advertisement = null!;
            return View("AdvertisementForm", advertisement);
        }

        [HttpPost]
        public IActionResult Create(IFormCollection form)
        {
            Advertisement model = BuildAdvertisementFromForm(form);
            model.recruiter_id = User.RecruiterId();
            int positionId;
            int.TryParse(form["position_id"], out positionId);
            string? error = ValidateAdvertisement(model, positionId);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("AdvertisementForm", model);
            }

            try
            {
                AdvertisementDAL.InsertAdvertisement(model, positionId);
                TempData["Success"] = "Advertisement added.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error inserting advertisement: {ex.Message}");
                TempData["Error"] = "The advertisement could not be saved:";
                return View("AdvertisementForm", model);
            }
            return RedirectToAction("Index");
        }

        public IActionResult Edit(int id)
        {
            Advertisement advertisement = AdvertisementDAL.GetAdvertisementByID(id);
            if (advertisement == null)
            {
                return NotFound();
            }
            return View("AdvertisementForm", advertisement);
        }

        [HttpPost]
        public IActionResult Edit(IFormCollection form)
        {
            Advertisement model = BuildAdvertisementFromForm(form);
            int id;
            int.TryParse(form["advertisement_id"], out id);
            model.advertisement_id = id;
            int positionId;
            int.TryParse(form["position_id"], out positionId);
            string? error = ValidateAdvertisement(model, positionId);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("AdvertisementForm", model);
            }

            try
            {
                AdvertisementDAL.UpdateAdvertisement(model, positionId);
                TempData["Success"] = "Advertisement updated.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating advertisement with ID {id}: {ex.Message}");
                TempData["Error"] = "The advertisement could not be updated:";
                return View("AdvertisementForm", model);
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            try
            {
                AdvertisementDAL.DeleteAdvertisement(id);
                TempData["Success"] = "Advertisement deleted.";
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error deleting advertisement with ID {id}: {ex.Message}");
                TempData["Error"] = "This advertisement already has applications or interviews, so it cannot be deleted.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deleting advertisement with ID {id}: {ex.Message}");
                TempData["Error"] = "The advertisement could not be deleted.";
            }
            return RedirectToAction("Index");
        }

        [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult ExportApplicants(int id)
        {
            if (AdvertisementDAL.GetAdvertisementByID(id) == null) return NotFound();
            var rows = ApplicationDAL.GetApplicationsByAdvertisementID(id).Select(application => new List<string>
            {
                application.application_id.ToString(), application.candidate_name, application.cnic,
                application.applied_date.ToString("yyyy-MM-dd"), RecruitmentReports.Eligibility(application.eligibility),
                application.remarks ?? "", application.comments_from_hr ?? ""
            }).ToList();
            return File(ExcelExporter.Export("Applicants", ["Application ID", "Candidate", "CNIC", "Applied", "HR eligibility", "Remarks", "HR comment"], rows),
                ExcelExporter.ContentType, $"Applicants-{id}.xlsx");
        }

        public IActionResult Export(string? search)
        {
            List<Advertisement> advertisements = FilterAdvertisements(AdvertisementDAL.GetAllAdvertisementsList(), search);
            List<string> headers = new List<string> { "ID", "Position", "IPL", "Hiring Criteria", "Posted Date", "Expiry Date", "Remarks" };
            List<List<string>> rows = new List<List<string>>();
            foreach (Advertisement a in advertisements)
            {
                rows.Add(new List<string>
                {
                    a.advertisement_id.ToString(), a.Position.title, a.ipl, a.hiring_criteria,
                    a.posted_date.ToString("dd-MMM-yyyy"), a.expiry_date.ToString("dd-MMM-yyyy"), a.remarks
                });
            }
            return File(ExcelExporter.Export("Advertisements", headers, rows), ExcelExporter.ContentType, "Advertisements.xlsx");
        }

        // ------------------------------------------------------------------ helpers

        private static List<Advertisement> FilterAdvertisements(List<Advertisement> advertisements, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return advertisements;
            }
            string s = search.Trim().ToLowerInvariant();
            List<Advertisement> result = new List<Advertisement>();
            foreach (Advertisement a in advertisements)
            {
                if (a.advertisement_id.ToString() == s || a.Position.title.ToLowerInvariant().Contains(s) || a.ipl.ToLowerInvariant().Contains(s)
                    || a.remarks.ToLowerInvariant().Contains(s) || a.hiring_criteria.ToLowerInvariant().Contains(s))
                {
                    result.Add(a);
                }
            }
            return result;
        }

        private static Advertisement BuildAdvertisementFromForm(IFormCollection form)
        {
            Advertisement model = new Advertisement();
            DateTime posted, expiry;
            if (DateTime.TryParse(form["posted_date"], out posted))
                model.posted_date = posted.Date;
            if (DateTime.TryParse(form["expiry_date"], out expiry))
                model.expiry_date = expiry.Date.AddDays(1).AddSeconds(-1); // the advertisement stays open during the whole last day
            model.ipl = form["ipl"].ToString().Trim();
            model.remarks = form["remarks"].ToString();
            model.hiring_criteria = form["hiring_criteria"].ToString();
            int positionId;
            if (int.TryParse(form["position_id"], out positionId))
                model.Position = new Position { position_id = positionId };
            return model;
        }

        private static string? ValidateAdvertisement(Advertisement model, int positionId)
        {
            if (positionId <= 0) return "Please select a position.";
            if (model.posted_date == DateTime.MinValue) return "Posted date is required.";
            if (model.expiry_date == DateTime.MinValue) return "Expiry date is required.";
            if (model.expiry_date <= model.posted_date) return "Expiry date must be after the posted date.";
            if (string.IsNullOrWhiteSpace(model.ipl)) return "IPL is required.";
            return null;
        }
    }
}

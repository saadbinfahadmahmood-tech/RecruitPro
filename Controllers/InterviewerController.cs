using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using Recruit_Pro.Data_Access_Layer;
using System.Text.RegularExpressions;
using Recruit_Pro.Business_Logic_Layer;

namespace Recruit_Pro.Controllers
{
    public class InterviewerController : Controller
    {
        public IActionResult Index()
        {
            List<Interviewer> interviewers = InterviewerDAL.GetAllInterviewersList();
            return View(interviewers);
        }

        public IActionResult Create()
        {
            Interviewer interviewer = null!;
            return View("InterviewerForm", interviewer);
        }

        [HttpPost]
        public IActionResult Create(IFormCollection form)
        {
            Interviewer model = BuildInterviewerFromForm(form);
            string? error = ValidateInterviewer(model);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("InterviewerForm", model);
            }
            try
            {
                InterviewerDAL.InsertInterviewer(model);
                TempData["Success"] = "Interviewer added.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error inserting interviewer: {ex.Message}");
                TempData["Error"] = "The interviewer could not be saved (is the CNIC already used?).";
                return View("InterviewerForm", model);
            }
            return RedirectToAction("Index");
        }

        public IActionResult Edit(int id)
        {
            Interviewer interviewer = InterviewerDAL.GetInterviewerByID(id);
            if (interviewer == null)
            {
                return NotFound();
            }
            return View("InterviewerForm", interviewer);
        }

        [HttpPost]
        public IActionResult Edit(IFormCollection form)
        {
            Interviewer model = BuildInterviewerFromForm(form);
            int id;
            int.TryParse(form["interviewer_id"], out id);
            model.interviewer_id = id;
            string? error = ValidateInterviewer(model);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("InterviewerForm", model);
            }
            try
            {
                InterviewerDAL.UpdateInterviewer(model);
                TempData["Success"] = "Interviewer updated.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating interviewer {id}: {ex.Message}");
                TempData["Error"] = "The interviewer could not be updated:";
                return View("InterviewerForm", model);
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult SetPanelPassword(int id, string? panelPassword)
        {
            if (panelPassword is null || panelPassword.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(panelPassword))
                TempData["Error"] = "Use a password between 12 and 128 characters.";
            else if (!InterviewerDAL.HasPanelPasswordColumn())
                TempData["Error"] = "Apply the interviewer login database upgrade before setting a password.";
            else if (InterviewerDAL.SetPanelPassword(id, PasswordHasher.Hash(panelPassword)) == 0)
                return NotFound();
            else
                TempData["Success"] = "Panel password updated. The interviewer can sign in using their full name.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        [HttpPost]
        public IActionResult SetCeoAccess(int id, bool enabled)
        {
            if (InterviewerDAL.GetInterviewerByID(id) == null) return NotFound();
            if (CeoDAL.SetAccount(id, enabled))
                TempData["Success"] = enabled ? "CEO login enabled." : "CEO login disabled.";
            else
                TempData["Error"] = enabled ? "Set this account's password before enabling CEO login." : "CEO login is already disabled.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            if (CeoDAL.HasAssignment(id) || CeoDAL.IsAccount(id))
            {
                TempData["Error"] = "A CEO account or assigned CEO cannot be deleted.";
                return RedirectToAction(nameof(Index));
            }
            try
            {
                InterviewerDAL.DeleteInterviewer(id);
                TempData["Success"] = "Interviewer deleted.";
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error deleting interviewer {id}: {ex.Message}");
                TempData["Error"] = "This interviewer is part of an interview panel, so it cannot be deleted.";
            }
            return RedirectToAction("Index");
        }

        private static Interviewer BuildInterviewerFromForm(IFormCollection form)
        {
            Interviewer model = new Interviewer();
            model.name = form["name"].ToString().Trim();
            string digits = Regex.Replace(form["cnic"].ToString(), "[^0-9]", "");
            model.cnic = digits.Length == 13 ? digits.Substring(0, 5) + "-" + digits.Substring(5, 7) + "-" + digits.Substring(12, 1) : form["cnic"].ToString().Trim();
            model.designation = form["designation"].ToString().Trim();
            model.department = form["department"].ToString().Trim();
            model.organization = form["organization"].ToString().Trim();
            GenderType gender;
            if (Enum.TryParse<GenderType>(form["gender"], true, out gender) && Enum.IsDefined(typeof(GenderType), gender))
                model.gender = gender;
            DateTime hiringDate;
            if (DateTime.TryParse(form["hiring_date"], out hiringDate))
                model.hiring_date = hiringDate.Date;
            string[] cells = form["cells"].ToString().Split(new char[] { '/', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string cell in cells)
            {
                string d = Regex.Replace(cell, "[^0-9]", "");
                if (d.StartsWith("92") && d.Length == 12) d = "0" + d.Substring(2);
                if (d.Length == 11 && !model.cells.Contains(d)) model.cells.Add(d);
            }
            return model;
        }

        private static string? ValidateInterviewer(Interviewer model)
        {
            if (string.IsNullOrWhiteSpace(model.name)) return "Name is required.";
            if (!Regex.IsMatch(model.cnic, @"^\d{5}-\d{7}-\d$")) return "CNIC must have 13 digits (e.g. 35202-1234567-1).";
            if (model.gender != GenderType.Male && model.gender != GenderType.Female) return "Please select the gender.";
            if (string.IsNullOrWhiteSpace(model.designation)) return "Designation is required.";
            if (string.IsNullOrWhiteSpace(model.department)) return "Department is required.";
            if (string.IsNullOrWhiteSpace(model.organization)) return "Organization is required.";
            if (model.hiring_date == DateTime.MinValue) return "Hiring date is required.";
            return null;
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Business_Logic_Layer;
using System.Data;

namespace Recruit_Pro.Controllers
{
    public class PositionController : Controller
    {
        public IActionResult Index(string? search)
        {
            List<Position> positions = FilterPositions(PositionDAL.GetAllPositionsList(), search);
            ViewBag.Search = search;
            return View(positions);
        }

        public IActionResult Details(int id)
        {
            Position position = PositionDAL.GetPositionByID(id);
            if (position == null)
            {
                return NotFound();
            }
            return View("PositionDetails", position);
        }

        public IActionResult Create()
        {
            Position position = null!;
            return View("PositionForm",position);
        }

        [HttpPost]
        public IActionResult Create(IFormCollection form) 
        {
            Position model = BuildPositionFromForm(form);
            string? error = ValidatePosition(model);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("PositionForm", model);
            }

            try
            {
                List<string> notFound = new List<string>();
                PositionDAL.InsertPosition(model, notFound);
                TempData["Success"] = "Position added." + CityWarning(notFound);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error inserting position: {ex.Message}");
                TempData["Error"] = "The position could not be saved:";
                return View("PositionForm", model);
            }

            return RedirectToAction("Index");
        }

        public IActionResult Edit(int id)
        {
            Position position = PositionDAL.GetPositionByID(id);
            if (position == null)
            {
                return NotFound();
            }
            return View("PositionForm", position);
        }

        [HttpPost]
        public IActionResult Edit(IFormCollection form)
        {
            Position model = BuildPositionFromForm(form);
            int id;
            int.TryParse(form["position_id"], out id);
            model.position_id = id;
            string? error = ValidatePosition(model);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("PositionForm", model);
            }

            try
            {
                List<string> notFound = new List<string>();
                PositionDAL.UpdatePosition(model, notFound);
                TempData["Success"] = "Position updated." + CityWarning(notFound);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating position with ID {id}: {ex.Message}");
                TempData["Error"] = "The position could not be updated:";
                return View("PositionForm", model);
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            try
            {
                PositionDAL.DeletePosition(id);
                TempData["Success"] = "Position deleted.";
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error deleting position with ID {id}: {ex.Message}");
                TempData["Error"] = "This position is used by an advertisement, so it cannot be deleted. Set its status to Closed instead.";
            }
            catch (Exception ex) 
            {
                Console.WriteLine($"Error deleting position with ID {id}: {ex.Message}");
                TempData["Error"] = "The position could not be deleted.";
            }
            return RedirectToAction("Index");
        }

        public IActionResult Export(string? search)
        {
            List<Position> positions = FilterPositions(PositionDAL.GetAllPositionsList(), search);
            List<string> headers = new List<string> { "ID", "Title", "Department", "Description", "Gender", "Domicile", "Scale", "Starting Salary", "Maximum Salary", "Minimum Age", "Maximum Age", "Status", "Remarks" };
            List<List<string>> rows = new List<List<string>>();
            foreach (Position p in positions)
            {
                rows.Add(new List<string>
                {
                    p.position_id.ToString(), p.title, p.department, p.description ?? "", p.gender.HasValue ? p.gender.Value.ToString() : "",
                    p.domicile ?? "", p.scale ?? "", p.starting_salary.HasValue ? p.starting_salary.Value.ToString() : "",
                    p.maximum_salary.HasValue ? p.maximum_salary.Value.ToString() : "", p.minimum_age.HasValue ? p.minimum_age.Value.ToString() : "",
                    p.maximum_age.HasValue ? p.maximum_age.Value.ToString() : "", p.status.ToString(), p.remarks ?? ""
                });
            }
            return File(ExcelExporter.Export("Positions", headers, rows), ExcelExporter.ContentType, "Positions.xlsx");
        }

        // ------------------------------------------------------------------ helpers

        private static List<Position> FilterPositions(List<Position> positions, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return positions;
            }
            string s = search.Trim().ToLowerInvariant();
            List<Position> result = new List<Position>();
            foreach (Position p in positions)
            {
                if (p.position_id.ToString() == s || p.title.ToLowerInvariant().Contains(s) || p.department.ToLowerInvariant().Contains(s)
                    || (p.description ?? "").ToLowerInvariant().Contains(s) || (p.remarks ?? "").ToLowerInvariant().Contains(s))
                {
                    result.Add(p);
                }
            }
            return result;
        }

        private static string CityWarning(List<string> notFound)
        {
            if (notFound.Count == 0)
            {
                return "";
            }
            return " These locations were not found in the cities list and were skipped: " + string.Join(", ", notFound) + ".";
        }

        private static Position BuildPositionFromForm(IFormCollection form)
        {
            var model = new Position();
            model.title = form["title"].ToString().Trim();
            model.department = form["department"].ToString().Trim();
            model.description = form["description"].ToString();
            model.responsibilities = form["responsibilities"].ToString();
            model.domicile = form["domicile"].ToString();
            model.scale = form["scale"].ToString();
            model.remarks = form["remarks"].ToString();

            GenderType gender;
            if (Enum.TryParse<GenderType>(form["gender"], true, out gender) && Enum.IsDefined(typeof(GenderType), gender))
                model.gender = gender;
            PositionStatus status;
            if (Enum.TryParse<PositionStatus>(form["status"], true, out status) && Enum.IsDefined(typeof(PositionStatus), status))
                model.status = status;

            if (int.TryParse(form["starting-salary"], out var s))
                model.starting_salary = s;
            if (int.TryParse(form["maximum-salary"], out var m)) 
                model.maximum_salary = m;
            if (int.TryParse(form["minimum-age"], out var minA)) 
                model.minimum_age = minA;
            if (int.TryParse(form["maximum-age"], out var maxA)) 
                model.maximum_age = maxA;

            // required degrees (multi select)
            foreach (string? value in form["qualification_ids"])
            {
                int qualificationId;
                if (int.TryParse(value, out qualificationId) && qualificationId > 0)
                {
                    model.Qualifications.Add(new Qualification { qualification_id = qualificationId });
                }
            }

            // required experience (one row = years + area)
            string[] years = form["experience_years"].ToArray()!;
            string[] areas = form["experience_area"].ToArray()!;
            for (int i = 0; i < years.Length; i++)
            {
                int y;
                if (!int.TryParse(years[i], out y))
                {
                    continue;
                }
                string area = (i < areas.Length) ? (areas[i] ?? "").Trim() : "";
                model.Experiences.Add(new Experience { experience_years = y, experience_area = area });
            }

            // cities ('/' separated)
            string[] cities = form["locations"].ToString().Split(new char[] { '/', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string city in cities)
            {
                string name = city.Trim();
                if (name.Length > 0 && !model._locations.Contains(name))
                {
                    model._locations.Add(name);
                }
            }
            return model;
        }

        // same rules as the CHECK constraints of job_position (so the user gets a message instead of a database error)
        private static string? ValidatePosition(Position model)
        {
            if (string.IsNullOrWhiteSpace(model.title)) return "Title is required.";
            if (string.IsNullOrWhiteSpace(model.department)) return "Department is required.";
            if (model.starting_salary.HasValue && model.maximum_salary.HasValue && model.starting_salary > model.maximum_salary)
                return "Starting salary cannot be greater than the maximum salary.";
            if (model.minimum_age.HasValue && model.minimum_age < 18) return "Minimum age cannot be below 18.";
            if (model.maximum_age.HasValue && model.maximum_age > 65) return "Maximum age cannot be above 65.";
            if (model.minimum_age.HasValue && model.maximum_age.HasValue && model.maximum_age <= model.minimum_age)
                return "Maximum age must be greater than the minimum age.";
            foreach (Experience e in model.Experiences)
            {
                if (e.experience_years < 0 || e.experience_years > 50) return "Experience years must be between 0 and 50.";
            }
            return null;
        }
    }
}

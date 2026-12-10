using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Business_Logic_Layer;
using MySqlConnector;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Recruit_Pro.Controllers
{
    public class CandidateController : Controller
    {
        public IActionResult Index(string? search)
        {
            List<Candidate> candidates = FilterCandidates(CandidateDAL.GetAllCandidatesList(), search);
            ViewBag.Search = search;
            return View(candidates);
        }

        public IActionResult Details(string id)
        {
            Candidate candidate = CandidateDAL.GetCandidateDetailsByCNIC(id);
            if (candidate == null)
            {
                return NotFound();
            }
            if (candidate.status == CandidateStatus.Blacklisted)
            {
                ViewBag.BlacklistReason = CandidateDAL.GetBlacklistReason(id);
            }
            return View("CandidateDetails",candidate);
        }

        public IActionResult Create()
        {
            Candidate candidate = null!;
            return View("CandidateForm", candidate);
        }

        [HttpPost]
        public IActionResult Create(IFormCollection form)
        {
            Candidate model = BuildCandidateFromForm(form);
            string? error = ValidateCandidate(model, true);
            if (error != null)
            {
                TempData["Error"] = error;
                return View("CandidateForm", model);
            }

            try
            {
                CandidateDAL.InsertCandidate(model);
                TempData["Success"] = "Candidate added.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error inserting candidate: {ex.Message}");
                TempData["Error"] = "The candidate could not be saved:";
                return View("CandidateForm", model);
            }
            return RedirectToAction("Index");
        }

        public IActionResult Edit(string id)
        {
            Candidate candidate = CandidateDAL.GetCandidateDetailsByCNIC(id);
            if (candidate == null)
            {
                return NotFound();
            }
            ViewBag.IsEdit = true;
            return View("CandidateForm", candidate);
        }

        [HttpPost]
        public IActionResult Edit(IFormCollection form)
        {
            Candidate model = BuildCandidateFromForm(form);
            string? error = ValidateCandidate(model, false);
            if (error != null)
            {
                TempData["Error"] = error;
                ViewBag.IsEdit = true;
                return View("CandidateForm", model);
            }

            try
            {
                CandidateDAL.UpdateCandidate(model);
                TempData["Success"] = "Candidate updated.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating candidate {model.cnic}: {ex.Message}");
                TempData["Error"] = "The candidate could not be updated:";
                ViewBag.IsEdit = true;
                return View("CandidateForm", model);
            }
            return RedirectToAction("Details", new { id = model.cnic });
        }

        [HttpPost]
        public IActionResult Delete(string id)
        {
            try
            {
                CandidateDAL.DeleteCandidate(id);
                TempData["Success"] = "Candidate deleted.";
            }
            catch (MySqlException ex)
            {
                Console.WriteLine($"Error deleting candidate {id}: {ex.Message}");
                TempData["Error"] = "This candidate has applications or interviews, so it cannot be deleted. Mark the candidate Inactive or Blacklisted instead.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deleting candidate {id}: {ex.Message}");
                TempData["Error"] = "The candidate could not be deleted.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Blacklist(string id, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["Error"] = "Please write the reason for blacklisting.";
                return RedirectToAction("Details", new { id = id });
            }
            try
            {
                CandidateDAL.BlacklistCandidate(id, reason.Trim(), User.RecruiterId());
                TempData["Success"] = "Candidate blacklisted.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error blacklisting candidate {id}: {ex.Message}");
                TempData["Error"] = "The candidate could not be blacklisted.";
            }
            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        public IActionResult RemoveBlacklist(string id)
        {
            try
            {
                CandidateDAL.RemoveFromBlacklist(id);
                TempData["Success"] = "Candidate removed from the blacklist.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error removing candidate {id} from blacklist: {ex.Message}");
                TempData["Error"] = "The blacklist could not be updated.";
            }
            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        public IActionResult Apply(string id, int advertisementId)
        {
            if (CandidateImportDAL.IsBlacklisted(id))
            {
                TempData["Error"] = "A blacklisted candidate cannot apply.";
            }
            else if (ApplicationDAL.InsertApplication(advertisementId, id, null))
            {
                TempData["Success"] = "Application added.";
            }
            else
            {
                TempData["Error"] = "This candidate has already applied to that advertisement.";
            }
            return RedirectToAction("Details", new { id = id });
        }

        [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult ExportDetails(string id)
        {
            var candidate = CandidateDAL.GetCandidateDetailsByCNIC(id);
            return candidate == null ? NotFound() :
                File(RecruitmentReports.CandidateProfile(candidate), ExcelExporter.ContentType, "Candidate-details.xlsx");
        }

        public IActionResult Export(string? search)
        {
            List<Candidate> candidates = FilterCandidates(CandidateDAL.GetAllCandidatesList(), search);
            List<string> headers = new List<string> { "Name", "Father Name", "CNIC", "Gender", "Domicile", "Religion", "Date of Birth", "Contact", "Email", "Address", "Last Salary", "Expected Salary", "Status" };
            List<List<string>> rows = new List<List<string>>();
            foreach (Candidate c in candidates)
            {
                rows.Add(new List<string>
                {
                    c.name, c.father_name, c.cnic, c.gender.ToString(), c.domicile, c.religion, c.dob.ToString("dd-MMM-yyyy"),
                    string.Join(", ", c.CandidateCell), c.email, c.address, c.last_salary.HasValue ? c.last_salary.Value.ToString() : "",
                    c.expected_salary.ToString(), c.status.ToString()
                });
            }
            return File(ExcelExporter.Export("Candidates", headers, rows), ExcelExporter.ContentType, "Candidates.xlsx");
        }

        // ------------------------------------------------------------------ helpers

        private static List<Candidate> FilterCandidates(List<Candidate> candidates, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return candidates;
            }
            string s = search.Trim().ToLowerInvariant();
            List<Candidate> result = new List<Candidate>();
            foreach (Candidate c in candidates)
            {
                bool match = c.name.ToLowerInvariant().Contains(s) || c.cnic.Contains(s) || c.email.ToLowerInvariant().Contains(s)
                             || c.domicile.ToLowerInvariant().Contains(s);
                foreach (string cell in c.CandidateCell)
                {
                    if (cell.Contains(s)) match = true;
                }
                if (match)
                {
                    result.Add(c);
                }
            }
            return result;
        }

        private static string? NormalizeCnic(string raw)
        {
            string digits = Regex.Replace(raw ?? "", "[^0-9]", "");
            if (digits.Length != 13) return null;
            return digits.Substring(0, 5) + "-" + digits.Substring(5, 7) + "-" + digits.Substring(12, 1);
        }

        private static string? NormalizeCell(string raw)
        {
            string d = Regex.Replace(raw ?? "", "[^0-9]", "");
            if (d.StartsWith("0092") && d.Length == 14) d = "0" + d.Substring(4);
            else if (d.StartsWith("92") && d.Length == 12) d = "0" + d.Substring(2);
            else if (d.Length == 10 && d.StartsWith("3")) d = "0" + d;
            if (d.Length == 11 && d.StartsWith("0")) return d;
            return null;
        }

        private static Candidate BuildCandidateFromForm(IFormCollection form)
        {
            Candidate model = new Candidate();
            model.cnic = NormalizeCnic(form["cnic"].ToString()) ?? form["cnic"].ToString().Trim();
            model.name = form["name"].ToString().Trim();
            model.father_name = form["father_name"].ToString().Trim();
            model.domicile = form["domicile"].ToString().Trim();
            model.religion = form["religion"].ToString().Trim();
            model.email = form["email"].ToString().Trim();
            model.disability = form["disability"].ToString().Trim();
            model.address = form["address"].ToString().Trim();
            model.comments = form["comments"].ToString();

            GenderType gender;
            if (Enum.TryParse<GenderType>(form["gender"], true, out gender) && Enum.IsDefined(typeof(GenderType), gender))
                model.gender = gender;
            CandidateStatus status;
            if (Enum.TryParse<CandidateStatus>(form["status"], true, out status) && Enum.IsDefined(typeof(CandidateStatus), status))
                model.status = status;
            else
                model.status = CandidateStatus.Active;

            DateTime dob;
            if (DateTime.TryParse(form["dob"], out dob))
                model.dob = dob.Date;
            int lastSalary, expectedSalary;
            if (int.TryParse(form["last_salary"], out lastSalary))
                model.last_salary = lastSalary;
            if (int.TryParse(form["expected_salary"], out expectedSalary))
                model.expected_salary = expectedSalary;

            // cell numbers ('/' or ',' separated)
            string[] cells = form["cells"].ToString().Split(new char[] { '/', ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string cell in cells)
            {
                string? normalized = NormalizeCell(cell);
                if (normalized != null && !model.CandidateCell.Contains(normalized))
                {
                    model.CandidateCell.Add(normalized);
                }
            }

            // qualification rows
            string[] institutes = form["qual_institute"].ToArray()!;
            string[] starts = form["qual_start"].ToArray()!;
            string[] ends = form["qual_end"].ToArray()!;
            string[] percentages = form["qual_percentage"].ToArray()!;
            string[] divisions = form["qual_division"].ToArray()!;
            string[] degrees = form["qual_degree"].ToArray()!;
            string[] titles = form["qual_title"].ToArray()!;
            for (int i = 0; i < institutes.Length; i++)
            {
                string institute = (institutes[i] ?? "").Trim();
                if (institute.Length == 0) continue; // empty row
                Candidate_Qualification q = new Candidate_Qualification();
                q.institute = institute;
                DateTime start, end;
                if (i < starts.Length && DateTime.TryParse(starts[i], out start)) q.start_date = start.Date;
                if (i < ends.Length && DateTime.TryParse(ends[i], out end)) q.end_date = end.Date;
                decimal percentage;
                if (i < percentages.Length && decimal.TryParse(percentages[i], out percentage)) q.percentage = percentage;
                q.division = (i < divisions.Length) ? divisions[i] ?? "" : "";
                q.degree_title = (i < titles.Length) ? (titles[i] ?? "").Trim() : "";
                int degreeId;
                if (i < degrees.Length && int.TryParse(degrees[i], out degreeId) && degreeId > 0)
                {
                    q.candidate_qualification = new Qualification { qualification_id = degreeId };
                }
                model.CandidateQualifications.Add(q);
            }

            // experience rows
            string[] designations = form["exp_designation"].ToArray()!;
            string[] organizations = form["exp_organization"].ToArray()!;
            string[] expStarts = form["exp_start"].ToArray()!;
            string[] expEnds = form["exp_end"].ToArray()!;
            for (int i = 0; i < designations.Length; i++)
            {
                string designation = (designations[i] ?? "").Trim();
                if (designation.Length == 0) continue;
                Candidate_Experience e = new Candidate_Experience();
                e.designation = designation;
                e.organization = (i < organizations.Length) ? (organizations[i] ?? "").Trim() : "";
                DateTime start, end;
                if (i < expStarts.Length && DateTime.TryParse(expStarts[i], out start)) e.start_date = start.Date;
                if (i < expEnds.Length && DateTime.TryParse(expEnds[i], out end)) e.end_date = end.Date;
                model.CandidateExperiences.Add(e);
            }
            return model;
        }

        // same rules as the table constraints, so the user sees a message instead of a database error
        private static string? ValidateCandidate(Candidate model, bool isNew)
        {
            if (NormalizeCnic(model.cnic) == null) return "CNIC must have 13 digits (e.g. 35202-1234567-1).";
            if (string.IsNullOrWhiteSpace(model.name)) return "Name is required.";
            if (string.IsNullOrWhiteSpace(model.father_name)) return "Father name is required.";
            if (model.gender != GenderType.Male && model.gender != GenderType.Female) return "Please select the gender.";
            if (string.IsNullOrWhiteSpace(model.domicile)) return "Domicile is required.";
            if (string.IsNullOrWhiteSpace(model.religion)) return "Religion is required.";
            if (model.dob == DateTime.MinValue || model.dob > DateTime.Today) return "Please enter a valid date of birth.";
            if (!Regex.IsMatch(model.email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return "Please enter a valid e-mail address.";
            if (string.IsNullOrWhiteSpace(model.address)) return "Address is required.";
            if (model.expected_salary < 0 || (model.last_salary.HasValue && model.last_salary < 0)) return "Salary cannot be negative.";

            if (isNew && CandidateImportDAL.CandidateExists(model.cnic)) return "A candidate with this CNIC already exists.";
            string? owner = CandidateImportDAL.GetCnicByEmail(model.email);
            if (owner != null && owner != model.cnic) return "This e-mail address already belongs to another candidate.";

            foreach (Candidate_Qualification q in model.CandidateQualifications)
            {
                if (q.start_date == DateTime.MinValue) return "Start date is required for qualification \"" + q.institute + "\".";
                if (q.end_date.HasValue && q.end_date.Value <= q.start_date) return "Qualification end date must be after its start date (" + q.institute + ").";
                if (q.percentage < 0 || q.percentage > 100) return "Percentage must be between 0 and 100 (" + q.institute + ").";
                if (q.division != "First" && q.division != "Second" && q.division != "Third") return "Division must be First, Second or Third (" + q.institute + ").";
            }
            foreach (Candidate_Experience e in model.CandidateExperiences)
            {
                if (string.IsNullOrWhiteSpace(e.organization)) return "Organization is required for experience \"" + e.designation + "\".";
                if (e.start_date == DateTime.MinValue) return "Start date is required for experience \"" + e.designation + "\".";
                if (e.end_date.HasValue && e.end_date.Value <= e.start_date) return "Experience end date must be after its start date (" + e.designation + ").";
            }
            return null;
        }

        // ------------------------------------------------------------------ Excel import

        [HttpGet]
        public IActionResult Import(int? advertisementId)
        {
            return View("Import", BuildImportForm(advertisementId ?? 0, null));
        }

        // Step 1: upload + dry run (nothing is written to the database)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(11 * 1024 * 1024)]
        public async Task<IActionResult> ImportPreview(int advertisementId, IFormFile? excelFile, [FromServices] DegreeClassifier classifier)
        {
            if (excelFile == null || excelFile.Length == 0)
                return View("Import", BuildImportForm(advertisementId, "Please choose an Excel (.xlsx) file."));
            if (Path.GetExtension(excelFile.FileName).ToLowerInvariant() != ".xlsx")
                return View("Import", BuildImportForm(advertisementId, "Only .xlsx files are supported. Open the file in Excel and use Save As > Excel Workbook (.xlsx)."));
            if (excelFile.Length > 10 * 1024 * 1024)
                return View("Import", BuildImportForm(advertisementId, "The file is larger than 10 MB."));

            if (advertisementId <= 0 || !CandidateImportDAL.GetAdvertisementsForImport().Any(ad => ad.AdvertisementId == advertisementId))
                return View("Import", BuildImportForm(advertisementId, "Choose an available advertisement."));

            try
            {
                using var zip = new ZipArchive(excelFile.OpenReadStream(), ZipArchiveMode.Read);
                if (zip.Entries.Count > 2000 || zip.Entries.Sum(entry => entry.Length) > 64L * 1024 * 1024)
                    return View("Import", BuildImportForm(advertisementId, "The expanded workbook is too large."));
            }
            catch (InvalidDataException)
            {
                return View("Import", BuildImportForm(advertisementId, "Choose a valid Excel workbook."));
            }

            CleanOldImportFiles();
            string token = Guid.NewGuid().ToString("N");
            string path = GetImportFilePath(token, advertisementId)!;
            using (FileStream fs = new FileStream(path, FileMode.Create))
            {
                excelFile.CopyTo(fs);
            }

            ImportReport report;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                report = CandidateExcelImporter.Run(fs, advertisementId, new Dictionary<string, int>(), false);
            }

            if (report.FileErrors.Count > 0)
            {
                System.IO.File.Delete(path);
                return View("Import", BuildImportForm(advertisementId, string.Join(" ", report.FileErrors)));
            }

            ImportPreviewViewModel vm = new ImportPreviewViewModel();
            vm.Token = token;
            vm.FileName = excelFile.FileName;
            vm.Report = report;
            vm.QualificationOptions = CandidateImportDAL.GetQualificationOptions();
            vm.Levels = CandidateImportDAL.GetQualificationLevels();
            vm.Areas = CandidateImportDAL.GetDegreeAreas();
            if (report.UnmappedDegrees.Count > 0 && classifier.Enabled)
            {
                vm.AiMessage = await classifier.SuggestAsync(report.UnmappedDegrees, vm.QualificationOptions, vm.Levels, vm.Areas);
            }
            return View("ImportPreview", vm);
        }

        // Step 2: re-read the stored file with the chosen degree mappings and save
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ImportConfirm(int advertisementId, string token, string[]? degreeKeys, string[]? degreeChoices, string[]? newNames, string[]? newLevels, string[]? newAreas)
        {
            string? path = GetImportFilePath(token, advertisementId);
            if (path == null || !System.IO.File.Exists(path))
                return View("Import", BuildImportForm(advertisementId, "The uploaded file has expired (or was already imported). Please upload it again."));

            string claimedPath = path + ".processing";
            try
            {
                System.IO.File.Move(path, claimedPath);
            }
            catch (IOException)
            {
                return View("Import", BuildImportForm(advertisementId, "This file has already been claimed. Upload it again if needed."));
            }

            try
            {
                Dictionary<string, int> map = new Dictionary<string, int>();
                // choice per unmatched degree: "<id>" = existing qualification, "0" = keep unclassified (title only),
                // "-1" = skip that degree, "new" = create a new qualification (name/level/area from the form)
                if (degreeKeys != null && degreeChoices != null)
                {
                    for (int i = 0; i < degreeKeys.Length && i < degreeChoices.Length; i++)
                    {
                        string choice = degreeChoices[i] ?? "0";
                        int id;
                        if (choice == "new")
                        {
                            string name = (newNames != null && i < newNames.Length ? newNames[i] : null) ?? "";
                            int level, area;
                            if (newLevels == null || i >= newLevels.Length || !int.TryParse(newLevels[i], out level)) level = 0;
                            if (newAreas == null || i >= newAreas.Length || !int.TryParse(newAreas[i], out area)) area = 0;
                            id = (name.Trim().Length > 0 && level > 0 && area > 0) ? CandidateImportDAL.CreateQualification(level, area, name.Trim()) : 0;
                        }
                        else if (!int.TryParse(choice, out id))
                        {
                            id = 0;
                        }
                        map[degreeKeys[i]] = id;
                        if (id > 0) CandidateImportDAL.SaveAlias(degreeKeys[i], id); // remembered for every future import
                    }
                }

                ImportReport report;
                using (FileStream fs = new FileStream(claimedPath, FileMode.Open, FileAccess.Read))
                {
                    report = CandidateExcelImporter.Run(fs, advertisementId, map, true);
                }
                return View("ImportResult", report);
            }
            finally
            {
                System.IO.File.Delete(claimedPath);
            }
        }

        private ImportFormViewModel BuildImportForm(int advertisementId, string? error)
        {
            ImportFormViewModel vm = new ImportFormViewModel();
            vm.Advertisements = CandidateImportDAL.GetAdvertisementsForImport();
            vm.SelectedAdvertisementId = advertisementId;
            vm.Error = error;
            return vm;
        }

        private string? GetImportFilePath(string token, int advertisementId)
        {
            Guid g;
            if (!Guid.TryParseExact(token, "N", out g)) return null; // blocks path tricks
            string dir = Path.Combine(Path.GetTempPath(), "RecruitProImports");
            Directory.CreateDirectory(dir);
            var owner = User.FindFirst("recruiter_id")?.Value;
            if (string.IsNullOrEmpty(owner) || advertisementId <= 0) return null;
            string scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(owner)));
            return Path.Combine(dir, $"{scope}-{advertisementId}-{g:N}.xlsx");
        }

        private static void CleanOldImportFiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "RecruitProImports");
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*.xlsx*"))
            {
                if (System.IO.File.GetCreationTimeUtc(file) < DateTime.UtcNow.AddDays(-1))
                {
                    try { System.IO.File.Delete(file); } catch { }
                }
            }
        }
    }
}

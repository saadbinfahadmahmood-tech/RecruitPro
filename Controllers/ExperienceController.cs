using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Models;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Business_Logic_Layer;

namespace Recruit_Pro.Controllers
{
    public class ExperienceController : Controller
    {
        // Experience of one candidate (optionally only jobs that contain a keyword) up to a date
        public IActionResult Index(string? cnic, string? keyword, DateTime? asOf, DateTime? manualStart, DateTime? manualEnd)
        {
            ExperienceCalculatorViewModel vm = new ExperienceCalculatorViewModel();
            vm.Candidates = CandidateDAL.GetAllCandidatesList();
            DateTime date = asOf.HasValue ? asOf.Value.Date : DateTime.Today;

            if (!string.IsNullOrWhiteSpace(cnic))
            {
                Candidate candidate = CandidateDAL.GetCandidateProfileByCNIC(cnic);
                if (candidate == null)
                {
                    return NotFound();
                }
                vm.Result = ExperienceCalculator.Calculate(candidate.CandidateExperiences, keyword ?? "", date);
                vm.Result.cnic = candidate.cnic;
                vm.Result.candidate_name = candidate.name;
            }

            if (manualStart.HasValue)
            {
                DateTime? end = manualEnd.HasValue ? manualEnd.Value.Date : (DateTime?)null;
                if (end.HasValue && end.Value < manualStart.Value.Date)
                {
                    TempData["Error"] = "The end date cannot be before the start date.";
                }
                else
                {
                    vm.Manual = ExperienceCalculator.MakePeriod("", "", manualStart.Value.Date, end, date);
                }
            }
            ViewBag.Cnic = cnic;
            ViewBag.Keyword = keyword;
            ViewBag.AsOf = date;
            return View(vm);
        }
    }
}

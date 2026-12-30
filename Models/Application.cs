using Recruit_Pro.Models.enums__for_handling_lookups_;
using Recruit_Pro.Models;
namespace Recruit_Pro.Models
{
    public class Application
    {
        public string? screening_review_json { get; set; }
        public string? hr_criteria_review { get; set; }
        public int application_id { get; set; }
        public int advertisement_id { get; set; }
        public string cnic { get; set; } = null!;
        public string candidate_name { get; set; } = null!;
        public DateTime applied_date { get; set; }
        public string? remarks { get; set; }
        public ApplicationEligibility? eligibility { get; set; }
        public string? comments_from_hr { get; set; } 

        public Advertisement Advertisement { get; set; } = null!; //temp
    }
}

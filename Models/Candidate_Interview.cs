using Recruit_Pro.Models.enums__for_handling_lookups_;
namespace Recruit_Pro.Models
{
    public class Candidate_Interview
    {
        public int interview_id { get; set; }
        public bool ceo_final { get; set; }
        public string cnic { get; set; } = null!;
        public string candidate_name { get; set; } = string.Empty;
        public int application_id { get; set; }
        public ApplicationEligibility? eligibility { get; set; }
        public AttendanceStatus attendance_status { get; set; } 
        public string status { get; set; } = null!;
        public DateTime? hiring_date { get; set; }
        public Interview interview { get; set; } = null!;

        public decimal total_marks { get; set; }      // average of all interviewers' totals
        public int evaluations_count { get; set; }
    }
}

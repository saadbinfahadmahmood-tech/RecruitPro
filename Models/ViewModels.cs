namespace Recruit_Pro.Models
{
    public class DashboardStats
    {
        public int active_positions { get; set; }
        public int open_advertisements { get; set; }
        public int total_applicants { get; set; }
        public int shortlisted { get; set; }
        public int interviews_scheduled { get; set; }
        public int blacklisted { get; set; }
    }

    // One line of the Intelligent Screening page
    public class ScreeningRow
    {
        public Application application { get; set; } = null!;
        public ScreeningReview? Review { get; set; }
        public bool age_ok { get; set; }
        public bool gender_ok { get; set; }
        public bool domicile_ok { get; set; }
        public bool qualification_ok { get; set; }
        public bool experience_ok { get; set; }
        public bool is_eligible { get; set; }
        public bool needs_review { get; set; }   // only the experience *area* could not be matched automatically
        public int age { get; set; }
        public double experience_years { get; set; }
        public string reasons { get; set; } = string.Empty;
    }

    public class ScreeningViewModel
    {
        public List<Advertisement> Advertisements { get; set; } = new List<Advertisement>();
        public Advertisement? Advertisement { get; set; }
        public ScreeningFilterRequest Filter { get; set; } = new();
        public int ApplicationCount { get; set; }
        public List<Interview> Interviews { get; set; } = [];
        public bool OllamaEnabled { get; set; }
        public Guid? RunId { get; set; }
        public ScreeningRunProgress? RunProgress { get; set; }
        public List<ScreeningRow> Rows { get; set; } = new List<ScreeningRow>();
    }

    public class ExperiencePeriod
    {
        public string designation { get; set; } = string.Empty;
        public string organization { get; set; } = string.Empty;
        public DateTime start_date { get; set; }
        public DateTime end_date { get; set; }
        public bool is_current { get; set; }
        public int years { get; set; }
        public int months { get; set; }
        public int days { get; set; }
    }

    public class ExperienceResult
    {
        public string cnic { get; set; } = string.Empty;
        public string candidate_name { get; set; } = string.Empty;
        public string keyword { get; set; } = string.Empty;
        public DateTime as_of { get; set; }
        public List<ExperiencePeriod> periods { get; set; } = new List<ExperiencePeriod>();
        public int total_years { get; set; }
        public int total_months { get; set; }
        public int total_days { get; set; }
    }

    public class ExperienceCalculatorViewModel
    {
        public List<Candidate> Candidates { get; set; } = new List<Candidate>();
        public ExperienceResult? Result { get; set; }
        public ExperiencePeriod? Manual { get; set; }
    }
}

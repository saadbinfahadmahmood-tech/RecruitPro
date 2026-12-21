namespace Recruit_Pro.Models
{
    public class Interview
    {
        public int interview_id { get; set; }
        public int? ceo_id { get; set; }
        public DateTime? ceo_interview_date { get; set; }
        public int advertisement_id { get; set; }
        public string recruiter_id { get; set; } = null!;
        public DateTime interview_date { get; set; }
        public string position_title { get; set; } = string.Empty;
        public int candidates_count { get; set; }
        public List<Interviewer> interviewers { get; set; } = new List<Interviewer>();
        public List<Candidate_Interview> CandidatesInterviews { get; set; } = new List<Candidate_Interview>();
        public List<Interview_Evaluation> InterviewEvaluations { get; set; } = new List<Interview_Evaluation>();
    }
}

namespace Recruit_Pro.Models
{
    public class Candidate_Qualification
    {
        public int cand_qual_id { get; set; }
        public string institute { get; set; } = null!;
        public DateTime start_date { get; set; }
        public DateTime? end_date { get; set; }
        public decimal percentage { get; set; }
        public string division { get; set; } = null!;
        public string degree_title { get; set; } = null!;
        public Qualification candidate_qualification { get; set; } = null!;

    }
}

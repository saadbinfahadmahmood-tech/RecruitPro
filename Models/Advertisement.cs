namespace Recruit_Pro.Models
{
    public class Advertisement
    {
        public int advertisement_id { get; set; }
        public string recruiter_id { get; set; } = null!;
        public DateTime posted_date { get; set; }
        public DateTime expiry_date { get; set; }
        public string ipl { get; set; } = null!;
        public string remarks { get; set; } = null!;

        public string hiring_criteria { get; set; } = null!;

        public Position Position { get; set; } = null!; // temp
        public List<Application> Applications { get; set; } = new List<Application>();
        public List<Interview> Interviews { get; set; } = new List<Interview>();
    }
}
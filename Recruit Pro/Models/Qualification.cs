namespace Recruit_Pro.Models
{
    public class Qualification
    {
        public int qualification_id { get; set; }
        public string qualification{ get; set; } = null!; // degree name 
        public int qualification_level { get; set; } 
        public string degree_area { get; set; } = null!; // field of study
        
    }
}

namespace Recruit_Pro.Models
{
    public class Qualification
    {
        public int qualification_id { get; set; }
        public string qualification{ get; set; } = null!; // degree name 
        public string qualification_level { get; set; }  = null!; 
        public string qualification_area { get; set; } = null!; // field of study
        
    }
}

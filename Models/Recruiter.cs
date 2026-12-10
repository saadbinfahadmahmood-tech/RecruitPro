namespace Recruit_Pro.Models
{
    public class Recruiter
    {
        public string recruiter_id { get; set; } = null!;
        public string username { get; set; } = null!;
        public string password { get; set; } = null!; // plain text only while typing (never stored)
        public string password_hash { get; set; } = null!;
        public string email { get; set; } = null!;
    }
}

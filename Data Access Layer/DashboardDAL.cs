using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class DashboardDAL
    {
        private static int Count(string query)
        {
            DataTable dt = SqlHelper.ExecuteQuery(query);
            return Convert.ToInt32(dt.Rows[0][0]);
        }

        public static DashboardStats GetStats()
        {
            DashboardStats stats = new DashboardStats();
            stats.active_positions = Count("SELECT COUNT(*) FROM job_position WHERE status = " + (int)PositionStatus.Open + ";");
            stats.open_advertisements = Count("SELECT COUNT(*) FROM advertisement WHERE expiry_date >= NOW();");
            stats.total_applicants = Count("SELECT COUNT(*) FROM application;");
            stats.shortlisted = Count("SELECT COUNT(*) FROM application WHERE eligibility = " + (int)ApplicationEligibility.Eligible + ";");
            stats.interviews_scheduled = Count("SELECT COUNT(*) FROM interview WHERE interview_date >= NOW();");
            stats.blacklisted = Count("SELECT COUNT(*) FROM (SELECT cnic FROM blacklisted_candidates UNION SELECT cnic FROM candidate WHERE status = " + (int)CandidateStatus.Blacklisted + ") x;");
            return stats;
        }
    }
}

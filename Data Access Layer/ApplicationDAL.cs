using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class ApplicationDAL
    {
        public static Application GetApplicationByID(int application_id)
        {
            string query = $"SELECT * FROM application WHERE application_id = @application_id;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@application_id", application_id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            DataRow dr_application = dt.Rows[0];
            
            return new Application
            {
                application_id = application_id,
                cnic = dr_application["cnic"].ToString() ?? null!,
                Advertisement = AdvertisementDAL.GetAdvertisementByID((dr_application["advertisement_id"] == DBNull.Value) ? 0 : Convert.ToInt32(dr_application["advertisement_id"])),
                applied_date = (dr_application["applied_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(dr_application["applied_date"]),
                remarks = dr_application["remarks"].ToString() ?? null!,
                eligibility = (dr_application["eligibility"] == DBNull.Value) ? ApplicationEligibility.PendingReview : (ApplicationEligibility)Convert.ToInt32(dr_application["eligibility"]),
                comments_from_hr = dr_application["comments_from_hr"].ToString() ?? null!,
            };
        }

        // Light list (candidate name included) of everybody who applied to one advertisement
        public static List<Application> GetApplicationsByAdvertisementID(int advertisement_id)
        {
            string query = "SELECT a.*, c.name FROM application a INNER JOIN candidate c ON c.cnic = a.cnic " +
                           "WHERE a.advertisement_id = @id ORDER BY a.applied_date, a.application_id;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", advertisement_id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            List<Application> applications = new List<Application>();
            foreach (DataRow row in dt.Rows)
            {
                applications.Add(new Application
                {
                    application_id = Convert.ToInt32(row["application_id"]),
                    advertisement_id = advertisement_id,
                    cnic = row["cnic"].ToString() ?? null!,
                    candidate_name = row["name"].ToString() ?? null!,
                    screening_review_json = dt.Columns.Contains("screening_review_json") ? row["screening_review_json"] as string : null,
                    applied_date = (row["applied_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(row["applied_date"]),
                    remarks = (row["remarks"] == DBNull.Value) ? "" : row["remarks"].ToString(),
                    eligibility = (row["eligibility"] == DBNull.Value) ? ApplicationEligibility.PendingReview : (ApplicationEligibility)Convert.ToInt32(row["eligibility"]),
                    comments_from_hr = (row["comments_from_hr"] == DBNull.Value) ? "" : row["comments_from_hr"].ToString()
                });
            }
            return applications;
        }

        public static int UpdateEligibility(int application_id, int advertisement_id, ApplicationEligibility eligibility, string? comments_from_hr)
        {
            string query = "UPDATE application SET eligibility = @eligibility, comments_from_hr = @comments WHERE application_id = @id AND advertisement_id = @ad;";
            MySqlParameter[] parameters = new MySqlParameter[]
            {
                new MySqlParameter("@eligibility", (int)eligibility),
                SqlHelper.Param("@comments", comments_from_hr),
                new MySqlParameter("@id", application_id),
                new MySqlParameter("@ad", advertisement_id)
            };
            return SqlHelper.ExecuteNonQuery(query, parameters);
        }

        public static int SaveScreeningReview(Application application, string criteria, string json)
        {
            const string query = """
                UPDATE application a INNER JOIN advertisement ad ON ad.advertisement_id = a.advertisement_id
                SET a.screening_review_json = @review
                WHERE a.application_id = @id AND a.advertisement_id = @ad
                    AND BINARY ad.hiring_criteria = BINARY @criteria
                    AND (a.eligibility IS NULL OR a.eligibility = @pending);
                """;
            return SqlHelper.ExecuteNonQuery(query, [
                SqlHelper.Param("@review", json), SqlHelper.Param("@id", application.application_id),
                SqlHelper.Param("@ad", application.advertisement_id), SqlHelper.Param("@criteria", criteria),
                SqlHelper.Param("@pending", (int)ApplicationEligibility.PendingReview)
            ]);
        }

        public static bool HasScreeningReviewColumn()
        {
            return SqlHelper.ExecuteQuery("""
                SELECT 1 FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'application' AND COLUMN_NAME = 'screening_review_json';
                """).Rows.Count != 0;
        }

        // Creates an application for a candidate (the same candidate cannot apply twice to one advertisement)
        public static bool InsertApplication(int advertisement_id, string cnic, string? remarks)
        {
            if (CandidateImportDAL.ApplicationExists(advertisement_id, cnic))
            {
                return false;
            }
            string query = "INSERT INTO application (advertisement_id, cnic, applied_date, remarks, eligibility) " +
                           "VALUES (@ad, @cnic, NOW(), @remarks, @eligibility);";
            MySqlParameter[] parameters = new MySqlParameter[]
            {
                new MySqlParameter("@ad", advertisement_id),
                new MySqlParameter("@cnic", cnic),
                SqlHelper.Param("@remarks", remarks),
                new MySqlParameter("@eligibility", (int)ApplicationEligibility.PendingReview)
            };
            SqlHelper.ExecuteNonQuery(query, parameters);
            return true;
        }
    }
}

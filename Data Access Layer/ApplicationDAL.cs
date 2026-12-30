using Recruit_Pro.Business_Logic_Layer;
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
                    hr_criteria_review = dt.Columns.Contains("hr_criteria_review") ? row["hr_criteria_review"] as string : null,
                    applied_date = (row["applied_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(row["applied_date"]),
                    remarks = (row["remarks"] == DBNull.Value) ? "" : row["remarks"].ToString(),
                    eligibility = (row["eligibility"] == DBNull.Value) ? ApplicationEligibility.PendingReview : (ApplicationEligibility)Convert.ToInt32(row["eligibility"]),
                    comments_from_hr = (row["comments_from_hr"] == DBNull.Value) ? "" : row["comments_from_hr"].ToString()
                });
            }
            return applications;
        }

        public static bool UpdateEligibility(int applicationId, int advertisementId, ApplicationEligibility eligibility,
            string? comment, System.Security.Claims.ClaimsPrincipal actor)
        {
            return SaveDecisions(advertisementId, [new ScreeningDecisionEdit(applicationId, (int)eligibility, comment, -1, null)], actor) == null;
        }

        // All edits and their audit records commit together, or none do.
        public static string? SaveDecisions(int advertisementId, IReadOnlyList<ScreeningDecisionEdit> edits,
            System.Security.Claims.ClaimsPrincipal actor)
        {
            using var connection = SqlHelper.OpenConnection();
            using var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
            string? criteriaHash = null;
            if (edits.Any(e => e.CriteriaAssessment != null))
            {
                using var ad = new MySqlCommand("SELECT hiring_criteria FROM advertisement WHERE advertisement_id=@ad FOR UPDATE;", connection, tx);
                ad.Parameters.AddWithValue("@ad", advertisementId);
                var criteria = ad.ExecuteScalar();
                if (criteria == null) return "Advertisement not found.";
                criteriaHash = AdvertisementScreening.CriteriaHash((criteria as string ?? "").Trim());
            }
            foreach (var edit in edits.OrderBy(e => e.ApplicationId))
            {
                using var lookup = new MySqlCommand("""
                    SELECT a.eligibility, a.comments_from_hr, a.cnic FROM application a
                    WHERE a.application_id=@id AND a.advertisement_id=@ad FOR UPDATE;
                    """, connection, tx);
                lookup.Parameters.Add(
                    SqlHelper.Param("@id", edit.ApplicationId)
                );

                lookup.Parameters.Add(
                    SqlHelper.Param("@ad", advertisementId)
                );
                ApplicationEligibility previous;
                string comment, cnic;
                using (var reader = lookup.ExecuteReader())
                {
                    if (!reader.Read()) return $"Application {edit.ApplicationId} is not in this advertisement.";
                    previous = reader.IsDBNull(0) ? ApplicationEligibility.PendingReview : (ApplicationEligibility)reader.GetInt32(0);
                    comment = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    cnic = reader.GetString(2);
                }
                if (edit.ExpectedEligibility >= 0 && ((int)previous != edit.ExpectedEligibility || comment != (edit.ExpectedComments ?? "")))
                    return $"Application {edit.ApplicationId} changed since you opened it. No changes saved. Reload and review before retrying.";
                if (edit.CriteriaAssessment != null)
                {
                    if (edit.CriteriaHash != criteriaHash || edit.CriteriaAssessment is not ("unreviewed" or "meets" or "does_not_meet" or "review"))
                        return "The advertised criteria changed or the HR assessment is invalid. Reload and review.";
                    using var checkReview = new MySqlCommand("SELECT hr_criteria_review FROM application WHERE application_id=@id AND advertisement_id=@ad;", connection, tx);
                    checkReview.Parameters.AddWithValue("@id", edit.ApplicationId);
                    checkReview.Parameters.AddWithValue("@ad", advertisementId);
                    var previousReview = checkReview.ExecuteScalar() as string ?? "";
                    if (previousReview != (edit.ExpectedCriteriaReview ?? "")) return $"Application {edit.ApplicationId} criteria assessment changed. Reload before retrying.";
                    var nextReview = edit.CriteriaAssessment == "unreviewed" ? "" : criteriaHash + ":" + edit.CriteriaAssessment;
                    SqlHelper.ExecuteNonQuery(connection, tx, "UPDATE application SET hr_criteria_review=@review WHERE application_id=@id AND advertisement_id=@ad;",
                        [SqlHelper.Param("@review", nextReview), SqlHelper.Param("@id", edit.ApplicationId), SqlHelper.Param("@ad", advertisementId)]);
                    if (previousReview != nextReview) AuditTrail.RecruiterChange(connection, tx, actor, "Recorded HR criteria assessment: " + edit.CriteriaAssessment, $"applicationId={edit.ApplicationId}, advertisementId={advertisementId}");
                }
                var eligibility = (ApplicationEligibility)edit.Eligibility;
                if (eligibility == ApplicationEligibility.Eligible)
                {
                    using var check = new MySqlCommand("SELECT 1 FROM candidate c WHERE c.cnic=@cnic AND (c.status=@blacklisted OR EXISTS (SELECT 1 FROM blacklisted_candidates b WHERE b.cnic=c.cnic)) LIMIT 1;", connection, tx);
                    check.Parameters.AddWithValue("@cnic", cnic);
                    check.Parameters.AddWithValue("@blacklisted", (int)CandidateStatus.Blacklisted);
                    if (check.ExecuteScalar() != null) return $"Application {edit.ApplicationId} is blacklisted and cannot be marked eligible.";
                }
                SqlHelper.ExecuteNonQuery(connection, tx, """
                    UPDATE application SET eligibility=@eligibility, comments_from_hr=@comment
                    WHERE application_id=@id AND advertisement_id=@ad;
                    """, [SqlHelper.Param("@id", edit.ApplicationId), SqlHelper.Param("@ad", advertisementId),
                        SqlHelper.Param("@eligibility", edit.Eligibility), SqlHelper.Param("@comment", edit.Comments)]);
                string next = EligibilityLabel(eligibility);
                string action = previous == eligibility || previous == ApplicationEligibility.PendingReview
                    ? $"Saved remarks as {next}" : $"Updated remarks from {EligibilityLabel(previous)} to {next}";
                AuditTrail.RecruiterChange(connection, tx, actor, action, $"applicationId={edit.ApplicationId}, advertisementId={advertisementId}");
            }
            tx.Commit();
            return null;
        }

        private static string EligibilityLabel(ApplicationEligibility value) => value switch
        {
            ApplicationEligibility.Eligible => "Eligible",
            ApplicationEligibility.InEligible => "Not Eligible",
            _ => "Pending Review"
        };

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

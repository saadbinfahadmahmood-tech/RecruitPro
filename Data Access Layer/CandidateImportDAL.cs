using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class CandidateImportDAL
    {
        public static List<ImportAdvertisementInfo> GetAdvertisementsForImport()
        {
            string query = "SELECT a.advertisement_id, a.posted_date, a.expiry_date, a.remarks, p.title " +
                           "FROM advertisement a INNER JOIN job_position p ON p.position_id = a.position_id " +
                           "ORDER BY a.posted_date DESC;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<ImportAdvertisementInfo> list = new List<ImportAdvertisementInfo>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(ReadAdvertisement(row));
            }
            return list;
        }

        public static ImportAdvertisementInfo? GetAdvertisementInfo(int advertisementId)
        {
            string query = "SELECT a.advertisement_id, a.posted_date, a.expiry_date, a.remarks, p.title " +
                           "FROM advertisement a INNER JOIN job_position p ON p.position_id = a.position_id " +
                           "WHERE a.advertisement_id = @id;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[] { new MySqlParameter("@id", advertisementId) });
            if (dt.Rows.Count == 0) return null;
            return ReadAdvertisement(dt.Rows[0]);
        }

        private static ImportAdvertisementInfo ReadAdvertisement(DataRow row)
        {
            return new ImportAdvertisementInfo
            {
                AdvertisementId = Convert.ToInt32(row["advertisement_id"]),
                PositionTitle = row["title"].ToString() ?? "",
                PostedDate = Convert.ToDateTime(row["posted_date"]),
                ExpiryDate = Convert.ToDateTime(row["expiry_date"]),
                Remarks = row["remarks"] == DBNull.Value ? "" : (row["remarks"].ToString() ?? "")
            };
        }

        public static List<QualificationOption> GetQualificationOptions()
        {
            string query = "SELECT q.id, q.name, q.level_id, l.name AS level_name FROM qualification q " +
                           "INNER JOIN qualification_level l ON l.id = q.level_id ORDER BY q.level_id, q.name;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<QualificationOption> list = new List<QualificationOption>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new QualificationOption
                {
                    Id = Convert.ToInt32(row["id"]),
                    Name = row["name"].ToString() ?? "",
                    LevelId = Convert.ToInt32(row["level_id"]),
                    Level = row["level_name"].ToString() ?? ""
                });
            }
            return list;
        }

        // ---- degree aliases / lookups / new qualifications

        public static Dictionary<string, int> GetAliasMap()
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT alias_key, qualification_id FROM qualification_alias;");
            Dictionary<string, int> map = new Dictionary<string, int>();
            foreach (DataRow row in dt.Rows)
            {
                map[row["alias_key"].ToString() ?? ""] = Convert.ToInt32(row["qualification_id"]);
            }
            return map;
        }

        public static void SaveAlias(string aliasKey, int qualificationId)
        {
            SqlHelper.ExecuteNonQuery(
                "INSERT INTO qualification_alias (alias_key, qualification_id) VALUES (@k, @q) " +
                "ON DUPLICATE KEY UPDATE qualification_id = VALUES(qualification_id);",
                new MySqlParameter[] { new MySqlParameter("@k", aliasKey), new MySqlParameter("@q", qualificationId) });
        }

        public static List<LookupOption> GetQualificationLevels()
        {
            return ReadLookup("SELECT id, name FROM qualification_level ORDER BY id;");
        }

        public static List<LookupOption> GetDegreeAreas()
        {
            return ReadLookup("SELECT id, name FROM qualification_area ORDER BY name;");
        }

        private static List<LookupOption> ReadLookup(string query)
        {
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<LookupOption> list = new List<LookupOption>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new LookupOption { Id = Convert.ToInt32(row["id"]), Name = row["name"].ToString() ?? "" });
            }
            return list;
        }

        // Creates the qualification (or returns the id of an identical one that already exists)
        public static int CreateQualification(int levelId, int areaId, string name)
        {
            MySqlParameter[] p = new MySqlParameter[]
            {
                new MySqlParameter("@l", levelId), new MySqlParameter("@a", areaId), new MySqlParameter("@n", name)
            };
            DataTable existing = SqlHelper.ExecuteQuery(
                "SELECT id FROM qualification WHERE level_id = @l AND area_id = @a AND name = @n LIMIT 1;", p);
            if (existing.Rows.Count > 0) return Convert.ToInt32(existing.Rows[0]["id"]);

            using (MySqlConnection conn = new MySqlConnection(SqlHelper.ConnectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(
                    "INSERT INTO qualification (level_id, area_id, name) VALUES (@l2, @a2, @n2);", conn))
                {
                    cmd.Parameters.AddWithValue("@l2", levelId);
                    cmd.Parameters.AddWithValue("@a2", areaId);
                    cmd.Parameters.AddWithValue("@n2", name);
                    cmd.ExecuteNonQuery();
                    return (int)cmd.LastInsertedId;
                }
            }
        }

        public static bool CandidateExists(string cnic)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT 1 FROM candidate WHERE cnic = @cnic LIMIT 1;",
                new MySqlParameter[] { new MySqlParameter("@cnic", cnic) });
            return dt.Rows.Count > 0;
        }

        public static bool IsBlacklisted(string cnic)
        {
            string query = "SELECT (SELECT COUNT(*) FROM blacklisted_candidates WHERE cnic = @cnic) + " +
                           "(SELECT COUNT(*) FROM candidate WHERE cnic = @cnic AND status = @blStatus) AS total;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[]
            {
                new MySqlParameter("@cnic", cnic),
                new MySqlParameter("@blStatus", (int)CandidateStatus.Blacklisted)
            });
            return Convert.ToInt32(dt.Rows[0]["total"]) > 0;
        }

        // Returns the CNIC of the candidate owning this e-mail (candidate.email is UNIQUE), or null
        public static string? GetCnicByEmail(string email)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT cnic FROM candidate WHERE email = @email LIMIT 1;",
                new MySqlParameter[] { new MySqlParameter("@email", email) });
            if (dt.Rows.Count == 0) return null;
            return dt.Rows[0]["cnic"].ToString();
        }

        public static bool ApplicationExists(int advertisementId, string cnic)
        {
            DataTable dt = SqlHelper.ExecuteQuery(
                "SELECT 1 FROM application WHERE advertisement_id = @ad AND cnic = @cnic LIMIT 1;",
                new MySqlParameter[] { new MySqlParameter("@ad", advertisementId), new MySqlParameter("@cnic", cnic) });
            return dt.Rows.Count > 0;
        }

        // Saves one Excel row atomically: either everything for this candidate is stored, or nothing.
        public static void SaveImportedCandidate(ImportedCandidate c, bool createCandidate, int advertisementId)
        {
            using (MySqlConnection conn = new MySqlConnection(SqlHelper.ConnectionString))
            {
                conn.Open();
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        if (createCandidate)
                        {
                            Exec(conn, tx,
                                "INSERT INTO candidate (cnic, name, father_name, gender, domicile, religion, dob, email, disability, address, last_salary, expected_salary, status) " +
                                "VALUES (@cnic, @name, @father, @gender, @domicile, @religion, @dob, @email, @disability, @address, @last_salary, @expected_salary, @status);",
                                P("@cnic", c.Cnic), P("@name", c.Name), P("@father", c.FatherName), P("@gender", c.GenderId),
                                P("@domicile", c.Domicile), P("@religion", c.Religion), P("@dob", c.Dob), P("@email", c.Email),
                                P("@disability", c.Disability), P("@address", c.Address), P("@last_salary", c.LastSalary),
                                P("@expected_salary", c.ExpectedSalary), P("@status", (int)CandidateStatus.Active));

                            foreach (string cell in c.Cells)
                            {
                                Exec(conn, tx, "INSERT INTO candidate_cell (cnic, cell_number) VALUES (@cnic, @cell);",
                                    P("@cnic", c.Cnic), P("@cell", cell));
                            }

                            foreach (ImportedQualification q in c.Qualifications)
                            {
                                Exec(conn, tx,
                                    "INSERT INTO candidate_qualification (cnic, institute, start_date, end_date, percentage, division, QUALIFICATION, degree_title) " +
                                    "VALUES (@cnic, @institute, @start, @end, @pct, @division, @qualification, @title);",
                                    P("@cnic", c.Cnic), P("@institute", q.Institute), P("@start", q.StartDate), P("@end", q.EndDate),
                                    P("@pct", q.Percentage), P("@division", q.Division), P("@qualification", q.QualificationId), P("@title", q.DegreeTitle));
                            }

                            foreach (ImportedExperience e in c.Experiences)
                            {
                                Exec(conn, tx,
                                    "INSERT INTO candidate_experience (cnic, designation, organization, start_date, end_date) " +
                                    "VALUES (@cnic, @designation, @organization, @start, @end);",
                                    P("@cnic", c.Cnic), P("@designation", e.Designation), P("@organization", e.Organization),
                                    P("@start", e.StartDate), P("@end", e.EndDate));
                            }
                        }

                        Exec(conn, tx,
                            "INSERT INTO application (advertisement_id, cnic, applied_date, remarks, eligibility, comments_from_hr) " +
                            "VALUES (@ad, @cnic, @applied, @remarks, @eligibility, @comments_from_hr);",
                            P("@ad", advertisementId), P("@cnic", c.Cnic), P("@applied", c.AppliedDate),
                            P("@remarks", c.ApplicationRemarks), P("@eligibility", (int)c.Eligibility), P("@comments_from_hr", c.CommentsFromHr));

                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        private static MySqlParameter P(string name, object? value)
        {
            return new MySqlParameter(name, value ?? DBNull.Value);
        }

        private static void Exec(MySqlConnection conn, MySqlTransaction tx, string sql, params MySqlParameter[] parameters)
        {
            using (MySqlCommand cmd = new MySqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddRange(parameters);
                cmd.ExecuteNonQuery();
            }
        }
    }
}

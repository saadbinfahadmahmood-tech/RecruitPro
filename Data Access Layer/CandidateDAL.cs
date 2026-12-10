using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;
namespace Recruit_Pro.Data_Access_Layer
{
    public class CandidateDAL
    {
        private static Candidate ReadCandidate(DataRow row)
        {
            return new Candidate
            {
                cnic = row["cnic"].ToString() ?? null!,
                name = row["name"].ToString() ?? null!,
                father_name = row["father_name"].ToString() ?? null!,
                gender = (row["gender"] == DBNull.Value) ? GenderType.Both : (GenderType)Convert.ToInt32(row["gender"]),
                domicile = row["domicile"].ToString() ?? null!,
                religion = row["religion"].ToString() ?? null!,
                dob = (row["dob"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(row["dob"]),
                email = row["email"].ToString() ?? null!,
                disability = row["disability"].ToString() ?? null!,
                address = row["address"].ToString() ?? null!,
                last_salary = (row["last_salary"] == DBNull.Value) ? null : (int?)Convert.ToInt32(row["last_salary"]),
                expected_salary = (row["expected_salary"] == DBNull.Value) ? 0 : Convert.ToInt32(row["expected_salary"]),
                status = (row["status"] == DBNull.Value) ? CandidateStatus.Active : (CandidateStatus)Convert.ToInt32(row["status"]),
                comments = row["comments"].ToString() ?? null!
            };
        }

        public static List<Candidate> GetAllCandidatesList()
        {
            string query = "SELECT * FROM candidate ORDER BY name;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<Candidate> candidates = new List<Candidate>();
            foreach (DataRow row in dt.Rows)
            {
                Candidate c = ReadCandidate(row);
                c.CandidateCell = GetCandidateCellsByCNIC(c.cnic);
                candidates.Add(c);
            }
            return candidates;
        }

        public static List<Candidate_Interview> GetCandidateInterviewsByCNIC(string cnic)
        {
            List<Candidate_Interview> candidate_interviews = new List<Candidate_Interview>();
            string query = "SELECT ci.*, i.interview_date, i.advertisement_id FROM candidate_interview ci " +
                           "INNER JOIN interview i ON i.interview_id = ci.interview_id WHERE ci.cnic = @cnic ORDER BY i.interview_date DESC;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            foreach (DataRow row in dt.Rows)
            {
                candidate_interviews.Add(new Candidate_Interview
                {
                    interview_id = Convert.ToInt32(row["interview_id"]),
                    cnic = cnic,
                    application_id = Convert.ToInt32(row["application_id"]),
                    attendance_status = (AttendanceStatus)Convert.ToInt32(row["attendance_status"]),
                    status = (row["status"] == DBNull.Value) ? "Pending" : row["status"].ToString() ?? "Pending",
                    hiring_date = (row["hiring_date"] == DBNull.Value) ? null : (DateTime?)Convert.ToDateTime(row["hiring_date"]),
                    interview = new Interview
                    {
                        interview_id = Convert.ToInt32(row["interview_id"]),
                        advertisement_id = Convert.ToInt32(row["advertisement_id"]),
                        interview_date = Convert.ToDateTime(row["interview_date"])
                    }
                });
            }
            return candidate_interviews;
        }

        public static List<Interview_Evaluation> GetCandidateInterviewsEvaluationsByCNIC(string cnic)
        {
            return InterviewDAL.GetEvaluations("ie.cnic = @cnic", new MySqlParameter[] { new MySqlParameter("@cnic", cnic) });
        }


        public static List<Candidate_Qualification> GetCandidateQualificationsByCNIC(string cnic)
        {
            string query = $"SELECT * FROM candidate_qualification WHERE cnic = @cnic ORDER BY start_date;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            List<Candidate_Qualification> candidate_qualifications = new List<Candidate_Qualification>();
            foreach (DataRow qual_row in dt.Rows)
            {
                Candidate_Qualification q = new Candidate_Qualification
                {
                    cand_qual_id = Convert.ToInt32(qual_row["cand_qual_id"]),
                    institute = qual_row["institute"].ToString() ?? null!,
                    start_date = (qual_row["start_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(qual_row["start_date"]),
                    end_date = (qual_row["end_date"] == DBNull.Value) ? null : (DateTime?)Convert.ToDateTime(qual_row["end_date"]),
                    percentage = (qual_row["percentage"] == DBNull.Value) ? 0 : Convert.ToDecimal(qual_row["percentage"]),
                    division = qual_row["division"].ToString() ?? null!,
                    degree_title = (qual_row["degree_title"] == DBNull.Value) ? "" : qual_row["degree_title"].ToString() ?? ""
                };
                // the degree is optional (imported degrees may only have a title)
                if (qual_row["QUALIFICATION"] != DBNull.Value)
                {
                    q.candidate_qualification = QualificationDAL.GetQualificationByID(Convert.ToInt32(qual_row["QUALIFICATION"]));
                }
                candidate_qualifications.Add(q);
            }
            return candidate_qualifications;
        }

        public static List<Candidate_Experience> GetCandidateExperiencesByCNIC(string cnic)
        {
            string query = $"SELECT * FROM candidate_experience WHERE cnic = @cnic ORDER BY start_date;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            List<Candidate_Experience> candidate_experiences = new List<Candidate_Experience>();
            foreach (DataRow exp_row in dt.Rows)
            {
                candidate_experiences.Add(new Candidate_Experience
                {
                    cand_exp_id = Convert.ToInt32(exp_row["cand_exp_id"]),
                    designation = exp_row["designation"].ToString() ?? null!,
                    organization = exp_row["organization"].ToString() ?? null!,
                    start_date = (exp_row["start_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(exp_row["start_date"]),
                    end_date = (exp_row["end_date"] == DBNull.Value) ? null : (DateTime?)Convert.ToDateTime(exp_row["end_date"]),
                });
            }
            return candidate_experiences;
        }

        public static List<Application> GetCandidateApplicationsByCNIC(string cnic)
        {
            string query = $"SELECT * FROM application WHERE cnic = @cnic;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            List<Application> candidate_applications = new List<Application>();
            if (dt.Rows.Count == 0)
            {
                return candidate_applications;
            }
            foreach (DataRow app_row in dt.Rows)
            {
                candidate_applications.Add(ApplicationDAL.GetApplicationByID(Convert.ToInt32(app_row["application_id"])));
            }

            return candidate_applications;
        }


        internal static IReadOnlyDictionary<string, (string Domicile, string Email, string Cell)> GetCallingSheetContacts(int advertisementId)
        {
            var table = SqlHelper.ExecuteQuery("""
                SELECT DISTINCT c.cnic, c.domicile, c.email, cc.cell_number
                FROM application a
                INNER JOIN candidate c ON c.cnic = a.cnic
                LEFT JOIN candidate_cell cc ON cc.cnic = c.cnic
                WHERE a.advertisement_id = @advertisementId
                ORDER BY c.cnic, cc.cell_number;
                """, [SqlHelper.Param("@advertisementId", advertisementId)]);

            return table.AsEnumerable()
                .GroupBy(row => row.Field<string>("cnic")!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group =>
                {
                    DataRow contact = group.First();
                    string cells = string.Join(", ", group.Select(row => row.Field<string>("cell_number"))
                        .Where(number => !string.IsNullOrWhiteSpace(number)));
                    return (contact.Field<string>("domicile") ?? "", contact.Field<string>("email") ?? "", cells);
                }, StringComparer.OrdinalIgnoreCase);
        }

        public static List<string> GetCandidateCellsByCNIC(string cnic)
        {
            string query = $"SELECT cell_number FROM candidate_cell WHERE cnic = @cnic;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            List<string> candidateCells = new List<string>();
            foreach (DataRow cell_row in dt.Rows)
            {
                candidateCells.Add(cell_row["cell_number"].ToString() ?? null!);
            }
            return candidateCells;
        }

        public static Candidate? GetCandidateRecord(string cnic)
        {
            DataTable rows = SqlHelper.ExecuteQuery("SELECT * FROM candidate WHERE cnic = @cnic;",
                [SqlHelper.Param("@cnic", cnic)]);
            return rows.Rows.Count == 0 ? null : ReadCandidate(rows.Rows[0]);
        }

        public static Candidate GetCandidateDetailsByCNIC(string cnic)
        {
            string query = $"SELECT * FROM candidate WHERE cnic = @cnic;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            Candidate c = ReadCandidate(dt.Rows[0]);
            c.CandidateCell = GetCandidateCellsByCNIC(c.cnic);
            c.CandidateQualifications = GetCandidateQualificationsByCNIC(c.cnic);
            c.CandidateExperiences = GetCandidateExperiencesByCNIC(c.cnic);
            c.CandiateApplications = GetCandidateApplicationsByCNIC(c.cnic);
            c.CandidateInterviews = GetCandidateInterviewsByCNIC(c.cnic);
            c.CandidateInterviewsEvalutions = GetCandidateInterviewsEvaluationsByCNIC(c.cnic);
            return c;
        }

        // Profile without applications/interviews (used by screening and the experience calculator)
        public static Candidate GetCandidateProfileByCNIC(string cnic)
        {
            string query = "SELECT * FROM candidate WHERE cnic = @cnic;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[] { new MySqlParameter("@cnic", cnic) });
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            Candidate c = ReadCandidate(dt.Rows[0]);
            c.CandidateQualifications = GetCandidateQualificationIDsByCNIC(c.cnic);
            c.CandidateExperiences = GetCandidateExperiencesByCNIC(c.cnic);
            return c;
        }

        // Only the degree ids (one query) - enough to check a position's qualification requirement
        private static List<Candidate_Qualification> GetCandidateQualificationIDsByCNIC(string cnic)
        {
            string query = "SELECT cand_qual_id, QUALIFICATION FROM candidate_qualification WHERE cnic = @cnic;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[] { new MySqlParameter("@cnic", cnic) });
            List<Candidate_Qualification> list = new List<Candidate_Qualification>();
            foreach (DataRow row in dt.Rows)
            {
                Candidate_Qualification q = new Candidate_Qualification { cand_qual_id = Convert.ToInt32(row["cand_qual_id"]) };
                if (row["QUALIFICATION"] != DBNull.Value)
                {
                    q.candidate_qualification = new Qualification { qualification_id = Convert.ToInt32(row["QUALIFICATION"]) };
                }
                list.Add(q);
            }
            return list;
        }

        // ------------------------------------------------------------------ Create / Edit / Delete

        private static void SaveChildren(MySqlConnection conn, MySqlTransaction tx, Candidate model)
        {
            MySqlParameter[] cnicParam = new MySqlParameter[] { new MySqlParameter("@cnic", model.cnic) };
            foreach (string cell in model.CandidateCell)
            {
                SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO candidate_cell (cnic, cell_number) VALUES (@cnic, @cell);",
                    new MySqlParameter[] { new MySqlParameter("@cnic", model.cnic), new MySqlParameter("@cell", cell) });
            }
            foreach (Candidate_Qualification q in model.CandidateQualifications)
            {
                object? degreeId = (q.candidate_qualification != null && q.candidate_qualification.qualification_id > 0) ? (object)q.candidate_qualification.qualification_id : null;
                SqlHelper.ExecuteNonQuery(conn, tx,
                    "INSERT INTO candidate_qualification (cnic, institute, start_date, end_date, percentage, division, QUALIFICATION, degree_title) " +
                    "VALUES (@cnic, @institute, @start, @end, @pct, @division, @qualification, @title);",
                    new MySqlParameter[]
                    {
                        new MySqlParameter("@cnic", model.cnic), new MySqlParameter("@institute", q.institute),
                        new MySqlParameter("@start", q.start_date), SqlHelper.Param("@end", q.end_date),
                        new MySqlParameter("@pct", q.percentage), new MySqlParameter("@division", q.division),
                        SqlHelper.Param("@qualification", degreeId), SqlHelper.Param("@title", q.degree_title)
                    });
            }
            foreach (Candidate_Experience e in model.CandidateExperiences)
            {
                SqlHelper.ExecuteNonQuery(conn, tx,
                    "INSERT INTO candidate_experience (cnic, designation, organization, start_date, end_date) " +
                    "VALUES (@cnic, @designation, @organization, @start, @end);",
                    new MySqlParameter[]
                    {
                        new MySqlParameter("@cnic", model.cnic), new MySqlParameter("@designation", e.designation),
                        new MySqlParameter("@organization", e.organization), new MySqlParameter("@start", e.start_date),
                        SqlHelper.Param("@end", e.end_date)
                    });
            }
        }

        private static MySqlParameter[] CandidateParameters(Candidate model)
        {
            return new MySqlParameter[]
            {
                new MySqlParameter("@cnic", model.cnic),
                new MySqlParameter("@name", model.name),
                new MySqlParameter("@father_name", model.father_name),
                new MySqlParameter("@gender", (int)model.gender),
                new MySqlParameter("@domicile", model.domicile),
                new MySqlParameter("@religion", model.religion),
                new MySqlParameter("@dob", model.dob),
                new MySqlParameter("@email", model.email),
                SqlHelper.Param("@disability", model.disability),
                new MySqlParameter("@address", model.address),
                SqlHelper.Param("@last_salary", model.last_salary),
                new MySqlParameter("@expected_salary", model.expected_salary),
                new MySqlParameter("@status", (int)model.status),
                SqlHelper.Param("@comments", model.comments)
            };
        }

        public static void InsertCandidate(Candidate model)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            InsertCandidate(conn, tx, model);
            tx.Commit();
        }

        internal static void InsertCandidate(MySqlConnection conn, MySqlTransaction tx, Candidate model)
        {
            const string query = """
                INSERT INTO candidate (cnic, name, father_name, gender, domicile, religion, dob, email,
                    disability, address, last_salary, expected_salary, status, comments)
                VALUES (@cnic, @name, @father_name, @gender, @domicile, @religion, @dob, @email,
                    @disability, @address, @last_salary, @expected_salary, @status, @comments);
                """;
            SqlHelper.ExecuteNonQuery(conn, tx, query, CandidateParameters(model));
            SaveChildren(conn, tx, model);
        }

        internal static void AddProfileHistory(MySqlConnection conn, MySqlTransaction tx, Candidate model) =>
            SaveChildren(conn, tx, model);

        public static void UpdateCandidate(Candidate model)
        {
            string query = @"UPDATE candidate SET name = @name, father_name = @father_name, gender = @gender, domicile = @domicile,
                                religion = @religion, dob = @dob, email = @email, disability = @disability, address = @address,
                                last_salary = @last_salary, expected_salary = @expected_salary, status = @status, comments = @comments
                             WHERE cnic = @cnic;";
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        SqlHelper.ExecuteNonQuery(conn, tx, query, CandidateParameters(model));
                        MySqlParameter[] cnicParam = new MySqlParameter[] { new MySqlParameter("@cnic", model.cnic) };
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM candidate_cell WHERE cnic = @cnic;", cnicParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM candidate_qualification WHERE cnic = @cnic;", cnicParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM candidate_experience WHERE cnic = @cnic;", cnicParam);
                        SaveChildren(conn, tx, model);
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

        // Throws (MySqlException) when the candidate has applications or interviews
        public static void DeleteCandidate(string cnic)
        {
            SqlHelper.ExecuteNonQuery("DELETE FROM candidate WHERE cnic = @cnic;", new MySqlParameter[] { new MySqlParameter("@cnic", cnic) });
        }

        public static void BlacklistCandidate(string cnic, string reason, string? recruiter_id)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO blacklisted_candidates (cnic, reason, blacklisted_by) VALUES (@cnic, @reason, @by);",
                            new MySqlParameter[] { new MySqlParameter("@cnic", cnic), new MySqlParameter("@reason", reason), SqlHelper.Param("@by", recruiter_id) });
                        SqlHelper.ExecuteNonQuery(conn, tx, "UPDATE candidate SET status = @status WHERE cnic = @cnic;",
                            new MySqlParameter[] { new MySqlParameter("@status", (int)CandidateStatus.Blacklisted), new MySqlParameter("@cnic", cnic) });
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

        public static void RemoveFromBlacklist(string cnic)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        MySqlParameter[] cnicParam = new MySqlParameter[] { new MySqlParameter("@cnic", cnic) };
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM blacklisted_candidates WHERE cnic = @cnic;", cnicParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "UPDATE candidate SET status = @status WHERE cnic = @cnic;",
                            new MySqlParameter[] { new MySqlParameter("@status", (int)CandidateStatus.Active), new MySqlParameter("@cnic", cnic) });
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

        public static string GetBlacklistReason(string cnic) => GetBlacklistDetails(cnic)?.Reason ?? "";

        public static (string Reason, DateTime? Date)? GetBlacklistDetails(string cnic)
        {
            var rows = SqlHelper.ExecuteQuery("""
                SELECT reason, blacklist_date FROM blacklisted_candidates
                WHERE cnic = @cnic ORDER BY blacklist_id DESC LIMIT 1;
                """, [SqlHelper.Param("@cnic", cnic)]);
            if (rows.Rows.Count == 0) return null;
            var row = rows.Rows[0];
            return (row["reason"].ToString() ?? "", row["blacklist_date"] as DateTime?);
        }
    }
}

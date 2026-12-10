using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class InterviewDAL
    {
        private static Interview ReadInterview(DataRow row)
        {
            return new Interview
            {
                interview_id = Convert.ToInt32(row["interview_id"]),
                advertisement_id = Convert.ToInt32(row["advertisement_id"]),
                recruiter_id = row["recruiter_id"].ToString() ?? null!,
                interview_date = Convert.ToDateTime(row["interview_date"])
            };
        }

        public static List<Interview> GetAllInterviewsList()
        {
            string query = "SELECT i.*, p.title AS position_title, " +
                           "(SELECT COUNT(*) FROM candidate_interview ci WHERE ci.interview_id = i.interview_id) AS candidates_count " +
                           "FROM interview i INNER JOIN advertisement a ON a.advertisement_id = i.advertisement_id " +
                           "INNER JOIN job_position p ON p.position_id = a.position_id ORDER BY i.interview_date DESC;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<Interview> interviews = new List<Interview>();
            foreach (DataRow row in dt.Rows)
            {
                Interview interview = ReadInterview(row);
                interview.position_title = row["position_title"].ToString() ?? "";
                interview.candidates_count = Convert.ToInt32(row["candidates_count"]);
                interviews.Add(interview);
            }
            return interviews;
        }

        public static List<Interview> GetInterviewsByAdvertisementID(int advertisement_id)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT * FROM interview WHERE advertisement_id = @id ORDER BY interview_date;",
                new MySqlParameter[] { new MySqlParameter("@id", advertisement_id) });
            List<Interview> interviews = new List<Interview>();
            foreach (DataRow row in dt.Rows)
            {
                interviews.Add(ReadInterview(row));
            }
            return interviews;
        }

        // Interview with its panel and its candidates (attendance, decision and average marks)
        public static Interview GetInterviewByID(int interview_id)
        {
            string query = "SELECT i.*, p.title AS position_title FROM interview i " +
                           "INNER JOIN advertisement a ON a.advertisement_id = i.advertisement_id " +
                           "INNER JOIN job_position p ON p.position_id = a.position_id WHERE i.interview_id = @id;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[] { new MySqlParameter("@id", interview_id) });
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            Interview interview = ReadInterview(dt.Rows[0]);
            interview.position_title = dt.Rows[0]["position_title"].ToString() ?? "";
            interview.interviewers = InterviewerDAL.GetInterviewersByInterviewID(interview_id);
            interview.CandidatesInterviews = GetCandidatesByInterviewID(interview_id);
            interview.candidates_count = interview.CandidatesInterviews.Count;
            return interview;
        }

        public static List<Candidate_Interview> GetCandidatesByInterviewID(int interview_id)
        {
            string query = "SELECT ci.*, c.name, a.eligibility, " +
                           "(SELECT COUNT(*) FROM interview_evaluation ie WHERE ie.interview_id = ci.interview_id AND ie.cnic = ci.cnic) AS evals, " +
                           "(SELECT AVG(es.qualification_marks + es.experience_marks + es.administrative_marks + es.general_knowledge_marks + es.physical_appearance_marks + es.communication_marks) " +
                           " FROM interview_evaluation ie INNER JOIN evaluation_score es ON es.evaluation_score_id = ie.evaluation_score_id " +
                           " WHERE ie.interview_id = ci.interview_id AND ie.cnic = ci.cnic) AS total " +
                           "FROM candidate_interview ci INNER JOIN candidate c ON c.cnic = ci.cnic LEFT JOIN application a ON a.application_id = ci.application_id WHERE ci.interview_id = @id ORDER BY c.name;";
            DataTable dt = SqlHelper.ExecuteQuery(query, new MySqlParameter[] { new MySqlParameter("@id", interview_id) });
            List<Candidate_Interview> list = new List<Candidate_Interview>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new Candidate_Interview
                {
                    interview_id = interview_id,
                    cnic = row["cnic"].ToString() ?? null!,
                    candidate_name = row["name"].ToString() ?? "",
                    application_id = Convert.ToInt32(row["application_id"]),
                    eligibility = row["eligibility"] == DBNull.Value ? null : (ApplicationEligibility)Convert.ToInt32(row["eligibility"]),
                    attendance_status = (AttendanceStatus)Convert.ToInt32(row["attendance_status"]),
                    status = (row["status"] == DBNull.Value) ? "Pending" : row["status"].ToString() ?? "Pending",
                    hiring_date = (row["hiring_date"] == DBNull.Value) ? null : (DateTime?)Convert.ToDateTime(row["hiring_date"]),
                    evaluations_count = Convert.ToInt32(row["evals"]),
                    total_marks = (row["total"] == DBNull.Value) ? 0 : Math.Round(Convert.ToDecimal(row["total"]), 2)
                });
            }
            return list;
        }

        // Writes: interview + panel + candidates together
        public static int InsertInterview(Interview model, List<int> interviewerIds, List<Application> applications)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            int id = InsertInterview(conn, tx, model);
            foreach (int interviewerId in interviewerIds)
                AssignInterviewer(conn, tx, id, interviewerId);
            foreach (Application app in applications)
                AddCandidate(conn, tx, id, app);
            tx.Commit();
            return id;
        }

        internal static int InsertInterview(MySqlConnection conn, MySqlTransaction tx, Interview model) =>
            (int)SqlHelper.ExecuteInsert(conn, tx, """
                INSERT INTO interview (advertisement_id, recruiter_id, interview_date) VALUES (@ad, @rec, @date);
                """, [SqlHelper.Param("@ad", model.advertisement_id), SqlHelper.Param("@rec", model.recruiter_id),
                SqlHelper.Param("@date", model.interview_date)]);

        internal static void AssignInterviewer(MySqlConnection conn, MySqlTransaction tx, int interviewId, int interviewerId) =>
            SqlHelper.ExecuteNonQuery(conn, tx, """
                INSERT INTO interview_interviewer (interview_id, interviewer_id) VALUES (@i, @n);
                """, [SqlHelper.Param("@i", interviewId), SqlHelper.Param("@n", interviewerId)]);

        private static void AddCandidate(MySqlConnection conn, MySqlTransaction tx, int interview_id, Application app)
        {
            SqlHelper.ExecuteNonQuery(conn, tx,
                "INSERT INTO candidate_interview (interview_id, cnic, application_id, attendance_status, status) VALUES (@i, @cnic, @app, @att, 'Pending');",
                new MySqlParameter[]
                {
                    new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", app.cnic),
                    new MySqlParameter("@app", app.application_id), new MySqlParameter("@att", (int)AttendanceStatus.Absent)
                });
        }

        // Date and panel only. Candidates are handled by AddCandidates / RemoveCandidate.
        // A panel member who already evaluated somebody cannot be removed (the evaluation references the panel).
        public static void UpdateInterview(Interview model, List<int> interviewerIds)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        SqlHelper.ExecuteNonQuery(conn, tx, "UPDATE interview SET interview_date = @date WHERE interview_id = @id;",
                            new MySqlParameter[] { new MySqlParameter("@date", model.interview_date), new MySqlParameter("@id", model.interview_id) });
                        string keep = "0";
                        foreach (int interviewerId in interviewerIds)
                        {
                            keep += "," + interviewerId.ToString();
                        }
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM interview_interviewer WHERE interview_id = @id AND interviewer_id NOT IN (" + keep + ");",
                            new MySqlParameter[] { new MySqlParameter("@id", model.interview_id) });
                        foreach (int interviewerId in interviewerIds)
                        {
                            SqlHelper.ExecuteNonQuery(conn, tx, "INSERT IGNORE INTO interview_interviewer (interview_id, interviewer_id) VALUES (@i, @n);",
                                new MySqlParameter[] { new MySqlParameter("@i", model.interview_id), new MySqlParameter("@n", interviewerId) });
                        }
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

        public static void AddCandidates(int interview_id, List<Application> applications)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (Application app in applications)
                        {
                            SqlHelper.ExecuteNonQuery(conn, tx,
                                "INSERT IGNORE INTO candidate_interview (interview_id, cnic, application_id, attendance_status, status) VALUES (@i, @cnic, @app, @att, 'Pending');",
                                new MySqlParameter[]
                                {
                                    new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", app.cnic),
                                    new MySqlParameter("@app", app.application_id), new MySqlParameter("@att", (int)AttendanceStatus.Absent)
                                });
                        }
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

        public static void RemoveCandidate(int interview_id, string cnic)
        {
            SqlHelper.ExecuteNonQuery("DELETE FROM candidate_interview WHERE interview_id = @i AND cnic = @cnic;",
                new MySqlParameter[] { new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", cnic) });
        }

        // Candidates already in some interview of this advertisement are not offered again
        public static List<Application> GetEligibleApplicationsNotInInterview(int advertisement_id, int interview_id)
        {
            List<Application> all = ApplicationDAL.GetApplicationsByAdvertisementID(advertisement_id);
            DataTable dt = SqlHelper.ExecuteQuery("SELECT cnic FROM candidate_interview WHERE interview_id = @i;",
                new MySqlParameter[] { new MySqlParameter("@i", interview_id) });
            List<string> already = new List<string>();
            foreach (DataRow row in dt.Rows)
            {
                already.Add(row["cnic"].ToString() ?? "");
            }
            List<Application> result = new List<Application>();
            foreach (Application app in all)
            {
                if (app.eligibility == ApplicationEligibility.Eligible && !already.Contains(app.cnic))
                {
                    result.Add(app);
                }
            }
            return result;
        }

        public static void DeleteInterview(int interview_id)
        {
            SqlHelper.ExecuteNonQuery("DELETE FROM interview WHERE interview_id = @i;", new MySqlParameter[] { new MySqlParameter("@i", interview_id) });
        }

        // ------------------------------------------------------------------ Attendance

        public static void UpdateAttendance(int interview_id, string cnic, AttendanceStatus status)
        {
            SqlHelper.ExecuteNonQuery("UPDATE candidate_interview SET attendance_status = @s WHERE interview_id = @i AND cnic = @cnic;",
                new MySqlParameter[] { new MySqlParameter("@s", (int)status), new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", cnic) });
        }

        // Final decision: Hired / Rejected / Pending (hiring_date only for Hired)
        public static void UpdateDecision(int interview_id, string cnic, string status, DateTime? hiring_date)
        {
            SqlHelper.ExecuteNonQuery("UPDATE candidate_interview SET status = @s, hiring_date = @d WHERE interview_id = @i AND cnic = @cnic;",
                new MySqlParameter[]
                {
                    new MySqlParameter("@s", status),
                    SqlHelper.Param("@d", (status == "Hired") ? hiring_date : null),
                    new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", cnic)
                });
        }

        // ------------------------------------------------------------------ Evaluation

        // where: SQL condition on alias ie (interview_evaluation), e.g. "ie.cnic = @cnic"
        public static List<Interview_Evaluation> GetEvaluations(string where, MySqlParameter[] parameters)
        {
            string query = "SELECT ie.*, es.qualification_marks, es.experience_marks, es.administrative_marks, es.general_knowledge_marks, " +
                           "es.physical_appearance_marks, es.communication_marks, ir.name AS interviewer_name " +
                           "FROM interview_evaluation ie INNER JOIN evaluation_score es ON es.evaluation_score_id = ie.evaluation_score_id " +
                           "INNER JOIN interviewer ir ON ir.interviewer_id = ie.interviewer_id WHERE " + where + " ORDER BY ie.evaluation_id;";
            DataTable dt = SqlHelper.ExecuteQuery(query, parameters);
            List<Interview_Evaluation> list = new List<Interview_Evaluation>();
            foreach (DataRow row in dt.Rows)
            {
                Interview_Evaluation e = new Interview_Evaluation
                {
                    evaluation_id = Convert.ToInt32(row["evaluation_id"]),
                    interview_id = Convert.ToInt32(row["interview_id"]),
                    cnic = row["cnic"].ToString() ?? "",
                    interviewer_id = Convert.ToInt32(row["interviewer_id"]),
                    interviewer_name = row["interviewer_name"].ToString() ?? "",
                    remarks = (EvaluationRemarks)Convert.ToInt32(row["remarks"]),
                    comments = (row["comments"] == DBNull.Value) ? "" : row["comments"].ToString() ?? "",
                    status = (row["status"] == DBNull.Value) ? "" : row["status"].ToString() ?? ""
                };
                e.score = new Evaluation_Score
                {
                    evaluation_score_id = Convert.ToInt32(row["evaluation_score_id"]),
                    qualification_marks = Convert.ToInt32(row["qualification_marks"]),
                    experience_marks = Convert.ToInt32(row["experience_marks"]),
                    administrative_marks = Convert.ToInt32(row["administrative_marks"]),
                    general_knowledge_marks = Convert.ToInt32(row["general_knowledge_marks"]),
                    physical_appearance_marks = Convert.ToInt32(row["physical_appearance_marks"]),
                    communication_marks = Convert.ToInt32(row["communication_marks"])
                };
                list.Add(e);
            }
            return list;
        }

        public static List<Interview_Evaluation> GetEvaluationsByInterviewAndCandidate(int interview_id, string cnic)
        {
            return GetEvaluations("ie.interview_id = @i AND ie.cnic = @cnic",
                new MySqlParameter[] { new MySqlParameter("@i", interview_id), new MySqlParameter("@cnic", cnic) });
        }

        // One evaluation per (interview, candidate, interviewer): saving again replaces the old marks.
        public static void SaveEvaluation(Interview_Evaluation model)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            SaveEvaluation(conn, tx, model);
            tx.Commit();
        }

        internal static void SaveEvaluation(MySqlConnection conn, MySqlTransaction tx, Interview_Evaluation model)
        {
            DataTable old = new DataTable();
            using (MySqlCommand cmd = new MySqlCommand("SELECT evaluation_id, evaluation_score_id FROM interview_evaluation WHERE interview_id = @i AND cnic = @cnic AND interviewer_id = @n;", conn, tx))
            {
                cmd.Parameters.AddWithValue("@i", model.interview_id);
                cmd.Parameters.AddWithValue("@cnic", model.cnic);
                cmd.Parameters.AddWithValue("@n", model.interviewer_id);
                using (MySqlDataAdapter adapter = new MySqlDataAdapter(cmd))
                {
                    adapter.Fill(old);
                }
            }
            Evaluation_Score s = model.score;
            MySqlParameter[] scoreParams = new MySqlParameter[]
            {
                new MySqlParameter("@q", s.qualification_marks), new MySqlParameter("@e", s.experience_marks),
                new MySqlParameter("@a", s.administrative_marks), new MySqlParameter("@g", s.general_knowledge_marks),
                new MySqlParameter("@p", s.physical_appearance_marks), new MySqlParameter("@c", s.communication_marks)
            };
            if (old.Rows.Count > 0)
            {
                int scoreId = Convert.ToInt32(old.Rows[0]["evaluation_score_id"]);
                int evalId = Convert.ToInt32(old.Rows[0]["evaluation_id"]);
                List<MySqlParameter> p = new List<MySqlParameter>(scoreParams);
                p.Add(new MySqlParameter("@id", scoreId));
                SqlHelper.ExecuteNonQuery(conn, tx,
                    "UPDATE evaluation_score SET qualification_marks=@q, experience_marks=@e, administrative_marks=@a, general_knowledge_marks=@g, physical_appearance_marks=@p, communication_marks=@c WHERE evaluation_score_id=@id;",
                    p.ToArray());
                SqlHelper.ExecuteNonQuery(conn, tx, "UPDATE interview_evaluation SET remarks=@r, comments=@co, status=@st WHERE evaluation_id=@eid;",
                    new MySqlParameter[] { new MySqlParameter("@r", (int)model.remarks), SqlHelper.Param("@co", model.comments), SqlHelper.Param("@st", model.status), new MySqlParameter("@eid", evalId) });
            }
            else
            {
                int scoreId = (int)SqlHelper.ExecuteInsert(conn, tx,
                    "INSERT INTO evaluation_score (qualification_marks, experience_marks, administrative_marks, general_knowledge_marks, physical_appearance_marks, communication_marks) VALUES (@q,@e,@a,@g,@p,@c);",
                    scoreParams);
                SqlHelper.ExecuteNonQuery(conn, tx,
                    "INSERT INTO interview_evaluation (interview_id, cnic, interviewer_id, evaluation_score_id, remarks, comments, status) VALUES (@i,@cnic,@n,@s,@r,@co,@st);",
                    new MySqlParameter[]
                    {
                        new MySqlParameter("@i", model.interview_id), new MySqlParameter("@cnic", model.cnic), new MySqlParameter("@n", model.interviewer_id),
                        new MySqlParameter("@s", scoreId), new MySqlParameter("@r", (int)model.remarks),
                        SqlHelper.Param("@co", model.comments), SqlHelper.Param("@st", model.status)
                    });
            }
        }

        public static void DeleteEvaluation(int evaluation_id)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT evaluation_score_id FROM interview_evaluation WHERE evaluation_id = @id;",
                new MySqlParameter[] { new MySqlParameter("@id", evaluation_id) });
            if (dt.Rows.Count == 0) return;
            int scoreId = Convert.ToInt32(dt.Rows[0]["evaluation_score_id"]);
            SqlHelper.ExecuteNonQuery("DELETE FROM interview_evaluation WHERE evaluation_id = @id;", new MySqlParameter[] { new MySqlParameter("@id", evaluation_id) });
            SqlHelper.ExecuteNonQuery("DELETE FROM evaluation_score WHERE evaluation_score_id = @id;", new MySqlParameter[] { new MySqlParameter("@id", scoreId) });
        }
    }
}

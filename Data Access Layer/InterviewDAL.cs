using Recruit_Pro.Business_Logic_Layer;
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
            (interview.ceo_id, interview.ceo_interview_date) = CeoDAL.Assignment(interview_id);
            interview.interviewers = InterviewerDAL.GetInterviewersByInterviewID(interview_id);
            interview.CandidatesInterviews = GetCandidatesByInterviewID(interview_id);
            interview.candidates_count = interview.CandidatesInterviews.Count;
            return interview;
        }

        public static List<Candidate_Interview> GetCandidatesByInterviewID(int interview_id)
        {
            string query = "SELECT ci.*, c.name, a.eligibility, " +
                           "EXISTS (SELECT 1 FROM ceo_evaluation ce WHERE ce.interview_id=ci.interview_id AND ce.application_id=ci.application_id) AS ceo_final, " +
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
                    ceo_final = Convert.ToBoolean(row["ceo_final"]),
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
            CeoDAL.Assign(conn, tx, id, model.ceo_id!.Value, model.ceo_interview_date);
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

        internal static void AssignInterviewer(MySqlConnection conn, MySqlTransaction tx, int interviewId, int interviewerId)
        {
            RequireInterviewLock(conn, tx, interviewId);
            if (CeoDAL.IsAssignedCeo(conn, tx, interviewId, interviewerId) || CeoDAL.HasDecision(conn, tx, interviewId))
                throw new InvalidOperationException("The CEO is separate from the initial panel, and panel membership is locked after a CEO decision.");
            SqlHelper.ExecuteNonQuery(conn, tx, """
                INSERT INTO interview_interviewer (interview_id, interviewer_id) VALUES (@i, @n);
                """, [SqlHelper.Param("@i", interviewId), SqlHelper.Param("@n", interviewerId)]);
        }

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
                        RequireInterviewLock(conn, tx, model.interview_id);
                        using var panelQuery = new MySqlCommand(
                            "SELECT interviewer_id FROM interview_interviewer WHERE interview_id=@id;", conn, tx);
                        panelQuery.Parameters.AddWithValue("@id", model.interview_id);
                        var panel = new HashSet<int>();
                        using (var reader = panelQuery.ExecuteReader())
                            while (reader.Read()) panel.Add(reader.GetInt32(0));
                        if (CeoDAL.HasDecision(conn, tx, model.interview_id) && !panel.SetEquals(interviewerIds))
                            throw new InvalidOperationException("The initial panel is locked after a final CEO decision.");

                        if (panel.Contains(model.ceo_id!.Value))
                        {
                            using var existing = new MySqlCommand("""
                                SELECT 1 FROM interview_evaluation WHERE interview_id=@id AND interviewer_id=@ceo LIMIT 1;
                                """, conn, tx);
                            existing.Parameters.AddWithValue("@id", model.interview_id);
                            existing.Parameters.AddWithValue("@ceo", model.ceo_id.Value);
                            if (existing.ExecuteScalar() != null)
                                throw new InvalidOperationException("Choose a CEO who has not recorded an initial panel evaluation for this interview.");
                        }
                        CeoDAL.Assign(conn, tx, model.interview_id, model.ceo_id.Value, model.ceo_interview_date);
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
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction(IsolationLevel.ReadCommitted);
            RequireInterviewLock(conn, tx, interview_id);
            if (CeoDAL.HasDecision(conn, tx, interview_id, cnic))
                throw new InvalidOperationException("This candidate has a final CEO decision.");
            SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM candidate_interview WHERE interview_id=@i AND cnic=@cnic;",
                [SqlHelper.Param("@i", interview_id), SqlHelper.Param("@cnic", cnic)]);
            tx.Commit();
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
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction(IsolationLevel.ReadCommitted);
            RequireInterviewLock(conn, tx, interview_id);
            if (CeoDAL.HasDecision(conn, tx, interview_id))
                throw new InvalidOperationException("This interview has final CEO decisions.");
            SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM interview_ceo WHERE interview_id=@i;", [SqlHelper.Param("@i", interview_id)]);
            SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM interview WHERE interview_id=@i;", [SqlHelper.Param("@i", interview_id)]);
            tx.Commit();
        }

        // ------------------------------------------------------------------ Attendance

        public static int UpdateAttendance(int interviewId, IReadOnlyDictionary<string, AttendanceStatus> changes,
            System.Security.Claims.ClaimsPrincipal actor)
        {
            using var connection = SqlHelper.OpenConnection();
            using var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
            RequireInterviewLock(connection, tx, interviewId);
            int saved = 0;
            foreach (var (cnic, status) in changes)
            {
                using var lookup = new MySqlCommand("""
                    SELECT application_id FROM candidate_interview
                    WHERE interview_id=@interview AND cnic=@cnic AND NOT (attendance_status <=> @status)
                    FOR UPDATE;
                    """, connection, tx);
                var parameters = new[] { SqlHelper.Param("@interview", interviewId),
                    SqlHelper.Param("@cnic", cnic), SqlHelper.Param("@status", (int)status) };
                lookup.Parameters.AddRange(parameters);
                object? application = lookup.ExecuteScalar();
                if (application == null) continue;

                SqlHelper.ExecuteNonQuery(connection, tx, """
                    UPDATE candidate_interview SET attendance_status=@status WHERE interview_id=@interview AND cnic=@cnic;
                    """, [SqlHelper.Param("@interview", interviewId), SqlHelper.Param("@cnic", cnic),
                        SqlHelper.Param("@status", (int)status)]);
                AuditTrail.RecruiterChange(connection, tx, actor, $"Marked {status}",
                    $"interviewId={interviewId}, applicationId={application}");
                saved++;
            }
            tx.Commit();
            return saved;
        }

        private static void RequireInterviewLock(MySqlConnection conn, MySqlTransaction tx, int interviewId)
        {
            if (!CeoDAL.LockInterview(conn, tx, interviewId))
                throw new InvalidOperationException("Interview not found.");
        }

        public static void FinalizePanelSheet(int interviewId, int interviewerId)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction(IsolationLevel.ReadCommitted);
            RequireInterviewLock(conn, tx, interviewId);
            SqlHelper.ExecuteNonQuery(conn, tx, """
                UPDATE interview_evaluation ie
                INNER JOIN interview_interviewer pp ON pp.interview_id=ie.interview_id AND pp.interviewer_id=ie.interviewer_id
                LEFT JOIN interview_ceo ic ON ic.interview_id=ie.interview_id AND ic.interviewer_id=ie.interviewer_id
                SET ie.status='Final'
                WHERE ie.interview_id=@i AND ie.interviewer_id=@p AND ic.interviewer_id IS NULL
                    AND ie.remarks IN (@recommended,@notRecommended)
                    AND (ie.status IS NULL OR ie.status <> 'Final');
                """, [SqlHelper.Param("@i", interviewId), SqlHelper.Param("@p", interviewerId),
                    SqlHelper.Param("@recommended", (int)EvaluationRemarks.Recommended),
                    SqlHelper.Param("@notRecommended", (int)EvaluationRemarks.NotRecommended)]);
            tx.Commit();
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
            RequireInterviewLock(conn, tx, model.interview_id);
            if (CeoDAL.HasDecision(conn, tx, model.interview_id, model.cnic))
                throw new InvalidOperationException("The panel evaluation is locked after a final CEO decision.");
            using var membership = new MySqlCommand("""
                SELECT 1 FROM candidate_interview ci
                JOIN interview_interviewer pp ON pp.interview_id=ci.interview_id AND pp.interviewer_id=@reviewer
                LEFT JOIN interview_ceo ic ON ic.interview_id=ci.interview_id AND ic.interviewer_id=pp.interviewer_id
                WHERE ci.interview_id=@interview AND ci.cnic=@cnic AND ic.interviewer_id IS NULL;
                """, conn, tx);
            membership.Parameters.AddRange(new[] { SqlHelper.Param("@reviewer", model.interviewer_id),
                SqlHelper.Param("@interview", model.interview_id), SqlHelper.Param("@cnic", model.cnic) });
            if (membership.ExecuteScalar() == null)
                throw new InvalidOperationException("The candidate and initial panel member must belong to this interview.");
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

        public static bool DeleteEvaluation(int evaluationId, int interviewId, string cnic)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction(IsolationLevel.ReadCommitted);
            RequireInterviewLock(conn, tx, interviewId);
            if (CeoDAL.HasDecision(conn, tx, interviewId, cnic)) return false;
            using var command = new MySqlCommand("""
                SELECT evaluation_score_id FROM interview_evaluation
                WHERE evaluation_id=@id AND interview_id=@interview AND cnic=@cnic;
                """, conn, tx);
            command.Parameters.AddRange(new[] { SqlHelper.Param("@id", evaluationId), SqlHelper.Param("@interview", interviewId),
                SqlHelper.Param("@cnic", cnic) });
            if (command.ExecuteScalar() is not int scoreId) return false;
            SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM interview_evaluation WHERE evaluation_id=@id;",
                [SqlHelper.Param("@id", evaluationId)]);
            SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM evaluation_score WHERE evaluation_score_id=@id;",
                [SqlHelper.Param("@id", scoreId)]);
            tx.Commit();
            return true;
        }
    }
}

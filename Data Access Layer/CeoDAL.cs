using System.Data;
using MySqlConnector;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Data_Access_Layer;

public static class CeoDAL
{
    private const string EligibleSql = """
        SELECT ci.application_id, ci.cnic, c.name, COUNT(*) AS panel_count,
            AVG(es.qualification_marks) AS qualification, AVG(es.experience_marks) AS experience,
            AVG(es.administrative_marks) AS administrative, AVG(es.general_knowledge_marks) AS knowledge,
            AVG(es.physical_appearance_marks) AS appearance, AVG(es.communication_marks) AS communication,
            COALESCE(ce.decision, CASE WHEN ci.status IN ('Hired','Rejected') THEN ci.status END) AS decision,
            ce.comments, ce.decided_at_utc
        FROM interview_ceo ic
        INNER JOIN ceo_account ca ON ca.interviewer_id = ic.interviewer_id
        INNER JOIN candidate_interview ci ON ci.interview_id = ic.interview_id
        INNER JOIN candidate c ON c.cnic = ci.cnic
        INNER JOIN interview_interviewer pp ON pp.interview_id = ic.interview_id AND pp.interviewer_id <> ic.interviewer_id
        LEFT JOIN interview_evaluation ie ON ie.interview_id = ci.interview_id AND ie.cnic = ci.cnic
            AND ie.interviewer_id = pp.interviewer_id
        LEFT JOIN evaluation_score es ON es.evaluation_score_id = ie.evaluation_score_id
        LEFT JOIN ceo_evaluation ce ON ce.interview_id = ci.interview_id AND ce.application_id = ci.application_id
        WHERE ic.interview_id = @interview AND ic.interviewer_id = @ceo
            AND (@application IS NULL OR ci.application_id = @application)
        GROUP BY ci.application_id, ci.cnic, c.name, ce.decision, ce.comments, ce.decided_at_utc, ci.status
        HAVING COUNT(*) = COUNT(DISTINCT pp.interviewer_id)
            AND COUNT(*) = SUM(CASE WHEN ie.status = 'Final' AND ie.remarks = @recommended
                AND es.qualification_marks IS NOT NULL AND es.experience_marks IS NOT NULL
                AND es.administrative_marks IS NOT NULL AND es.general_knowledge_marks IS NOT NULL
                AND es.physical_appearance_marks IS NOT NULL AND es.communication_marks IS NOT NULL
                THEN 1 ELSE 0 END)
        ORDER BY c.name, ci.application_id;
        """;

    public static IReadOnlyList<CeoAccount> Accounts() => SqlHelper.ExecuteQuery("""
        SELECT ir.interviewer_id, ir.name FROM ceo_account ca
        INNER JOIN interviewer ir ON ir.interviewer_id=ca.interviewer_id
        WHERE ir.panel_password_hash IS NOT NULL AND ir.panel_password_hash <> ''
        ORDER BY ir.name;
        """).Rows.Cast<DataRow>().Select(row => new CeoAccount(row.Field<int>("interviewer_id"), row.Field<string>("name")!)).ToList();

    public static bool IsAccount(int id) => SqlHelper.ExecuteQuery(
        "SELECT 1 FROM ceo_account WHERE interviewer_id=@id;", [SqlHelper.Param("@id", id)]).Rows.Count > 0;

    public static bool SetAccount(int id, bool enabled)
    {
        if (enabled)
            return SqlHelper.ExecuteNonQuery("""
                INSERT IGNORE INTO ceo_account (interviewer_id)
                SELECT interviewer_id FROM interviewer WHERE interviewer_id=@id
                    AND panel_password_hash IS NOT NULL AND panel_password_hash <> '';
                """, [SqlHelper.Param("@id", id)]) != 0 || IsAccount(id);
        return SqlHelper.ExecuteNonQuery("DELETE FROM ceo_account WHERE interviewer_id=@id;",
            [SqlHelper.Param("@id", id)]) != 0;
    }

    public static bool HasAssignment(int id) => SqlHelper.ExecuteQuery(
        "SELECT 1 FROM interview_ceo WHERE interviewer_id=@id LIMIT 1;", [SqlHelper.Param("@id", id)]).Rows.Count > 0;

    public static (int? Id, DateTime? Date) Assignment(int interviewId)
    {
        var rows = SqlHelper.ExecuteQuery("""
            SELECT interviewer_id, final_interview_date FROM interview_ceo WHERE interview_id=@i;
            """, [SqlHelper.Param("@i", interviewId)]).Rows;
        return rows.Count == 0 ? (null, null) : (rows[0].Field<int>(0), rows[0].Field<DateTime?>(1));
    }

    public static IReadOnlyList<CeoInterview> Interviews(int ceoId) => SqlHelper.ExecuteQuery("""
        SELECT i.interview_id, p.title, i.interview_date, ic.final_interview_date
        FROM interview_ceo ic
        JOIN interview i ON i.interview_id=ic.interview_id
        JOIN advertisement a ON a.advertisement_id=i.advertisement_id
        JOIN job_position p ON p.position_id=a.position_id
        WHERE ic.interviewer_id=@ceo ORDER BY i.interview_date DESC;
        """, [SqlHelper.Param("@ceo", ceoId)]).Rows.Cast<DataRow>()
        .Select(row => new CeoInterview(row.Field<int>("interview_id"), row.Field<string>("title")!,
            row.Field<DateTime>("interview_date"), row.Field<DateTime?>("final_interview_date"))).ToList();

    private static MySqlParameter[] Parameters(int interviewId, int ceoId, int? applicationId) =>
        [SqlHelper.Param("@interview", interviewId), SqlHelper.Param("@ceo", ceoId),
            SqlHelper.Param("@application", applicationId), SqlHelper.Param("@recommended", (int)EvaluationRemarks.Recommended)];

    private static CeoCandidate ReadCandidate(DataRow row) => new(
        row.Field<int>("application_id"), row.Field<string>("cnic")!, row.Field<string>("name")!,
        Convert.ToInt32(row["panel_count"]), Convert.ToDecimal(row["qualification"]), Convert.ToDecimal(row["experience"]),
        Convert.ToDecimal(row["administrative"]), Convert.ToDecimal(row["knowledge"]), Convert.ToDecimal(row["appearance"]),
        Convert.ToDecimal(row["communication"]), row.Field<string>("decision"), row.Field<string>("comments"),
        row.Field<DateTime?>("decided_at_utc"));

    public static IReadOnlyDictionary<int, CeoDecision> Decisions(int interviewId) => SqlHelper.ExecuteQuery("""
        SELECT ce.application_id, ce.decision, ce.comments, ce.decided_at_utc,
            COALESCE(ir.name, CONCAT('Account #', ce.interviewer_id)) AS actor
        FROM ceo_evaluation ce LEFT JOIN interviewer ir ON ir.interviewer_id=ce.interviewer_id
        WHERE ce.interview_id=@i;
        """, [SqlHelper.Param("@i", interviewId)]).Rows.Cast<DataRow>().ToDictionary(
        row => row.Field<int>("application_id"),
        row => new CeoDecision(row.Field<string>("decision")!, row.Field<string>("comments")!,
            row.Field<string>("actor")!, row.Field<DateTime>("decided_at_utc")));

    public static IReadOnlyList<CeoCandidate> Candidates(int interviewId, int ceoId, int? applicationId = null) =>
        SqlHelper.ExecuteQuery(EligibleSql, Parameters(interviewId, ceoId, applicationId))
            .Rows.Cast<DataRow>().Select(ReadCandidate).ToList();

    internal static bool LockInterview(MySqlConnection connection, MySqlTransaction tx, int interviewId)
    {
        using var command = new MySqlCommand("SELECT 1 FROM interview WHERE interview_id=@i FOR UPDATE;", connection, tx);
        command.Parameters.AddWithValue("@i", interviewId);
        return command.ExecuteScalar() != null;
    }

    private static object? AssignedCeo(MySqlConnection connection, MySqlTransaction tx, int interviewId)
    {
        using var command = new MySqlCommand("SELECT interviewer_id FROM interview_ceo WHERE interview_id=@i;", connection, tx);
        command.Parameters.AddWithValue("@i", interviewId);
        return command.ExecuteScalar();
    }

    internal static bool IsAssignedCeo(MySqlConnection connection, MySqlTransaction tx, int interviewId, int interviewerId) =>
        AssignedCeo(connection, tx, interviewId) is int current && current == interviewerId;

    internal static bool HasDecision(MySqlConnection connection, MySqlTransaction tx, int interviewId, string? cnic = null)
    {
        using var command = new MySqlCommand("""
            SELECT 1 FROM ceo_evaluation ce
            JOIN candidate_interview ci ON ci.interview_id=ce.interview_id AND ci.application_id=ce.application_id
            WHERE ce.interview_id=@i AND (@cnic IS NULL OR ci.cnic=@cnic) LIMIT 1;
            """, connection, tx);
        command.Parameters.AddRange(new[] { SqlHelper.Param("@i", interviewId), SqlHelper.Param("@cnic", cnic) });
        return command.ExecuteScalar() != null;
    }

    internal static void Assign(MySqlConnection connection, MySqlTransaction tx, int interviewId, int ceoId, DateTime? date)
    {
        if (IsAssignedCeo(connection, tx, interviewId, ceoId))
        {
            SqlHelper.ExecuteNonQuery(connection, tx, "UPDATE interview_ceo SET final_interview_date=@date WHERE interview_id=@i;",
                [SqlHelper.Param("@date", date), SqlHelper.Param("@i", interviewId)]);
            return;
        }
        if (HasDecision(connection, tx, interviewId))
            throw new InvalidOperationException("The CEO assignment is locked after a final CEO decision.");

        var parameters = new[] { SqlHelper.Param("@i", interviewId), SqlHelper.Param("@ceo", ceoId),
            SqlHelper.Param("@date", date) };
        int changed = SqlHelper.ExecuteNonQuery(connection, tx, """
            INSERT INTO interview_ceo (interview_id, interviewer_id, final_interview_date)
            SELECT @i, ca.interviewer_id, @date FROM ceo_account ca INNER JOIN interviewer ir
                ON ir.interviewer_id=ca.interviewer_id WHERE ca.interviewer_id=@ceo
                AND ir.panel_password_hash IS NOT NULL AND ir.panel_password_hash <> ''
            ON DUPLICATE KEY UPDATE interviewer_id=@ceo, final_interview_date=@date;
            """, parameters);
        if (changed == 0) throw new InvalidOperationException("Select an enabled CEO account with a password.");
    }

    public static bool UpdateRemarks(int interviewId, int ceoId, int applicationId, string remarks, string? actorName)
    {
        using var connection = SqlHelper.OpenConnection();
        using var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        if (!LockInterview(connection, tx, interviewId)) return false;

        using var lookup = new MySqlCommand("""
            SELECT ce.comments FROM ceo_evaluation ce
            JOIN interview_ceo ic ON ic.interview_id=ce.interview_id AND ic.interviewer_id=ce.interviewer_id
            JOIN ceo_account ca ON ca.interviewer_id=ic.interviewer_id
            WHERE ce.interview_id=@interview AND ce.application_id=@application AND ce.interviewer_id=@ceo
            FOR UPDATE;
            """, connection, tx);
        lookup.Parameters.AddRange(new[] { SqlHelper.Param("@interview", interviewId),
            SqlHelper.Param("@application", applicationId), SqlHelper.Param("@ceo", ceoId) });
        if (lookup.ExecuteScalar() is not string existing) return false;
        if (!string.Equals(existing, remarks, StringComparison.Ordinal))
        {
            SqlHelper.ExecuteNonQuery(connection, tx, """
                UPDATE ceo_evaluation SET comments=@remarks
                WHERE interview_id=@interview AND application_id=@application AND interviewer_id=@ceo;
                """, [new MySqlParameter("@remarks", remarks),
                    SqlHelper.Param("@interview", interviewId), SqlHelper.Param("@application", applicationId),
                    SqlHelper.Param("@ceo", ceoId)]);
            AuditTrail.Record(connection, tx, "CEO", ceoId.ToString(), actorName, "Updated CEO remarks",
                "Completed", $"interviewId={interviewId}, applicationId={applicationId}");
        }
        tx.Commit();
        return true;
    }

    public static bool ChangeDecision(int interviewId, int ceoId, int applicationId,
    string expectedDecision, string reason, string? actorName)
    {
        if (expectedDecision is not ("Hired" or "Rejected")) return false;
        string newDecision = expectedDecision == "Hired" ? "Rejected" : "Hired";

        using var connection = SqlHelper.OpenConnection();
        using var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        if (!LockInterview(connection, tx, interviewId)) return false;

        using var lookup = new MySqlCommand("""
        SELECT ce.decision
        FROM ceo_evaluation ce
        JOIN interview_ceo ic ON ic.interview_id=ce.interview_id
            AND ic.interviewer_id=ce.interviewer_id
        JOIN ceo_account ca ON ca.interviewer_id=ic.interviewer_id
        JOIN candidate_interview ci ON ci.interview_id=ce.interview_id
            AND ci.application_id=ce.application_id
            AND ci.status=@expected
        WHERE ce.interview_id=@i AND ce.application_id=@app AND ce.interviewer_id=@ceo
        FOR UPDATE;
        """, connection, tx);
        lookup.Parameters.AddWithValue("@i", interviewId);
        lookup.Parameters.AddWithValue("@app", applicationId);
        lookup.Parameters.AddWithValue("@ceo", ceoId);
        lookup.Parameters.AddWithValue("@expected", expectedDecision);

        if (lookup.ExecuteScalar() is not string savedDecision || savedDecision != expectedDecision)
            return false;

        int candidateRows = SqlHelper.ExecuteNonQuery(connection, tx, """
        UPDATE candidate_interview
        SET status=@decision,
            hiring_date=CASE WHEN @decision='Hired' THEN CURRENT_DATE() ELSE NULL END
        WHERE interview_id=@i AND application_id=@app AND status=@expected;
        """, [SqlHelper.Param("@decision", newDecision), SqlHelper.Param("@i", interviewId),
            SqlHelper.Param("@app", applicationId), SqlHelper.Param("@expected", expectedDecision)]);
        if (candidateRows != 1) return false;

        int evaluationRows = SqlHelper.ExecuteNonQuery(connection, tx, """
        UPDATE ceo_evaluation
        SET decision=@decision, decided_at_utc=UTC_TIMESTAMP(6)
        WHERE interview_id=@i AND application_id=@app AND interviewer_id=@ceo AND decision=@expected;
        """, [SqlHelper.Param("@decision", newDecision), SqlHelper.Param("@i", interviewId),
            SqlHelper.Param("@app", applicationId), SqlHelper.Param("@ceo", ceoId),
            SqlHelper.Param("@expected", expectedDecision)]);
        if (evaluationRows != 1) return false;

        string before = expectedDecision == "Hired" ? "Hired" : "Not Hired";
        string after = newDecision == "Hired" ? "Hired" : "Not Hired";
        AuditTrail.Record(connection, tx, "CEO", ceoId.ToString(), actorName,
            $"Changed CEO decision from {before} to {after}", "Completed",
            $"interviewId={interviewId}, applicationId={applicationId}, reason={reason}");

        tx.Commit();
        return true;
    }

    public static string? SaveDecision(int interviewId, int ceoId, int applicationId, string decision, string comments,
        string? actorName)
    {
        using var connection = SqlHelper.OpenConnection();
        using var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        if (!LockInterview(connection, tx, interviewId)) return "Interview not found.";

        using var authorization = new MySqlCommand("""
            SELECT 1 FROM ceo_account WHERE interviewer_id=@ceo FOR UPDATE;
            """, connection, tx);
        authorization.Parameters.AddWithValue("@ceo", ceoId);
        if (authorization.ExecuteScalar() == null) return "CEO access is no longer enabled.";

        using var query = new MySqlCommand(EligibleSql, connection, tx);
        query.Parameters.AddRange(Parameters(interviewId, ceoId, applicationId));
        var table = new DataTable();
        using (var adapter = new MySqlDataAdapter(query)) adapter.Fill(table);
        if (table.Rows.Count != 1) return "This candidate no longer qualifies for CEO review.";
        var candidate = ReadCandidate(table.Rows[0]);
        if (candidate.Decision != null) return "A final decision has already been recorded.";

        int changed = SqlHelper.ExecuteNonQuery(connection, tx, """
            UPDATE candidate_interview SET status=@status,
                hiring_date=CASE WHEN @status='Hired' THEN CURRENT_DATE() ELSE NULL END
            WHERE interview_id=@i AND application_id=@app AND cnic=@cnic
                AND (status IS NULL OR status='Pending');
            """, [SqlHelper.Param("@status", decision), SqlHelper.Param("@i", interviewId),
                SqlHelper.Param("@app", applicationId), SqlHelper.Param("@cnic", candidate.Cnic)]);
        if (changed != 1) return "This candidate already has a historical hiring decision.";

        SqlHelper.ExecuteNonQuery(connection, tx, """
            INSERT INTO ceo_evaluation (interview_id, application_id, interviewer_id, decision, comments, decided_at_utc)
            VALUES (@i, @app, @ceo, @decision, COALESCE(@comments,''), UTC_TIMESTAMP(6));
            """, [SqlHelper.Param("@i", interviewId), SqlHelper.Param("@app", applicationId),
                SqlHelper.Param("@ceo", ceoId), SqlHelper.Param("@decision", decision), SqlHelper.Param("@comments", comments)]);
        AuditTrail.Record(connection, tx, "CEO", ceoId.ToString(), actorName, decision == "Hired" ? "Marked candidate as Hired" : "Marked candidate as Rejected",
            "Completed", $"interviewId={interviewId}, applicationId={applicationId}");
        tx.Commit();
        return null;
    }
}

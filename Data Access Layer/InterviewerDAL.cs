using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class InterviewerDAL
    {
        public static (string Name, string? Hash)? GetPanelCredential(int id)
        {
            var rows = SqlHelper.ExecuteQuery("SELECT * FROM interviewer WHERE interviewer_id = @id;",
                [SqlHelper.Param("@id", id)]);
            if (rows.Rows.Count == 0) return null;
            var row = rows.Rows[0];
            return (row["name"].ToString() ?? "",
                rows.Columns.Contains("panel_password_hash") ? row["panel_password_hash"] as string : null);
        }

        public static IReadOnlyList<(int Id, string Name, string Hash)> GetPortalCredentialsByName(string name, bool ceo) =>
            SqlHelper.ExecuteQuery("""
                SELECT ir.interviewer_id, ir.name, ir.panel_password_hash FROM interviewer ir
                WHERE LOWER(TRIM(ir.name))=LOWER(@name)
                    AND ir.panel_password_hash IS NOT NULL AND ir.panel_password_hash <> ''
                    AND (@ceo=0 OR EXISTS (SELECT 1 FROM ceo_account ca WHERE ca.interviewer_id=ir.interviewer_id))
                ORDER BY ir.interviewer_id LIMIT 11;
                """, [SqlHelper.Param("@name", name), SqlHelper.Param("@ceo", ceo)])
                .Rows.Cast<DataRow>().Select(row => (Convert.ToInt32(row["interviewer_id"]),
                    row.Field<string>("name")!, row.Field<string>("panel_password_hash")!)).ToList();

        public static bool HasPanelPasswordColumn() =>
            SqlHelper.ExecuteQuery("""
                SELECT 1 FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'interviewer' AND COLUMN_NAME = 'panel_password_hash';
                """).Rows.Count > 0;

        public static int SetPanelPassword(int id, string passwordHash) =>
            SqlHelper.ExecuteNonQuery("UPDATE interviewer SET panel_password_hash = @hash WHERE interviewer_id = @id;",
                [SqlHelper.Param("@id", id), SqlHelper.Param("@hash", passwordHash)]);

        private static Interviewer ReadInterviewer(DataRow row)
        {
            Interviewer ir = new Interviewer
            {
                interviewer_id = Convert.ToInt32(row["interviewer_id"]),
                name = row["name"].ToString() ?? null!,
                cnic = row["cnic"].ToString() ?? null!,
                gender = (GenderType)Convert.ToInt32(row["gender"]),
                designation = row["designation"].ToString() ?? null!,
                department = row["department"].ToString() ?? null!,
                organization = row["organization"].ToString() ?? null!,
                hiring_date = Convert.ToDateTime(row["hiring_date"])
            };
            ir.cells = GetCellsByInterviewerID(ir.interviewer_id);
            return ir;
        }

        public static List<string> GetCellsByInterviewerID(int interviewer_id)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT cell_number FROM interviewer_cell WHERE interviewer_id = @id;",
                new MySqlParameter[] { new MySqlParameter("@id", interviewer_id) });
            List<string> cells = new List<string>();
            foreach (DataRow row in dt.Rows)
            {
                cells.Add(row["cell_number"].ToString() ?? "");
            }
            return cells;
        }

        public static List<Interviewer> GetAllInterviewersList()
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT * FROM interviewer ORDER BY name;");
            List<Interviewer> list = new List<Interviewer>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(ReadInterviewer(row));
            }
            return list;
        }

        public static Interviewer GetInterviewerByID(int interviewer_id)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT * FROM interviewer WHERE interviewer_id = @id;",
                new MySqlParameter[] { new MySqlParameter("@id", interviewer_id) });
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            return ReadInterviewer(dt.Rows[0]);
        }

        public static List<Interviewer> GetInterviewersByInterviewID(int interview_id)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT i.* FROM interviewer i INNER JOIN interview_interviewer ii ON ii.interviewer_id = i.interviewer_id WHERE ii.interview_id = @id ORDER BY i.name;",
                new MySqlParameter[] { new MySqlParameter("@id", interview_id) });
            List<Interviewer> list = new List<Interviewer>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(ReadInterviewer(row));
            }
            return list;
        }

        private static MySqlParameter[] InterviewerParameters(Interviewer model)
        {
            return new MySqlParameter[]
            {
                new MySqlParameter("@name", model.name),
                new MySqlParameter("@cnic", model.cnic),
                new MySqlParameter("@gender", (int)model.gender),
                new MySqlParameter("@designation", model.designation),
                new MySqlParameter("@department", model.department),
                new MySqlParameter("@organization", model.organization),
                new MySqlParameter("@hiring_date", model.hiring_date)
            };
        }

        private static void SaveCells(MySqlConnection conn, MySqlTransaction tx, int interviewerId, List<string> cells)
        {
            foreach (string cell in cells)
            {
                SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO interviewer_cell (interviewer_id, cell_number) VALUES (@i, @c);",
                    new MySqlParameter[] { new MySqlParameter("@i", interviewerId), new MySqlParameter("@c", cell) });
            }
        }

        public static int InsertInterviewer(Interviewer model)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            int id = InsertInterviewer(conn, tx, model);
            tx.Commit();
            return id;
        }

        internal static int InsertInterviewer(MySqlConnection conn, MySqlTransaction tx, Interviewer model)
        {
            int id = (int)SqlHelper.ExecuteInsert(conn, tx, """
                INSERT INTO interviewer (name, cnic, gender, designation, department, organization, hiring_date)
                VALUES (@name, @cnic, @gender, @designation, @department, @organization, @hiring_date);
                """, InterviewerParameters(model));
            SaveCells(conn, tx, id, model.cells);
            return id;
        }

        public static void UpdateInterviewer(Interviewer model)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        List<MySqlParameter> p = new List<MySqlParameter>(InterviewerParameters(model));
                        p.Add(new MySqlParameter("@id", model.interviewer_id));
                        SqlHelper.ExecuteNonQuery(conn, tx,
                            "UPDATE interviewer SET name=@name, cnic=@cnic, gender=@gender, designation=@designation, department=@department, organization=@organization, hiring_date=@hiring_date WHERE interviewer_id=@id;",
                            p.ToArray());
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM interviewer_cell WHERE interviewer_id = @id;", new MySqlParameter[] { new MySqlParameter("@id", model.interviewer_id) });
                        SaveCells(conn, tx, model.interviewer_id, model.cells);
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

        // Throws (MySqlException) when the interviewer sat on an interview panel
        public static void DeleteInterviewer(int interviewer_id)
        {
            SqlHelper.ExecuteNonQuery("DELETE FROM interviewer WHERE interviewer_id = @id;", new MySqlParameter[] { new MySqlParameter("@id", interviewer_id) });
        }
    }
}

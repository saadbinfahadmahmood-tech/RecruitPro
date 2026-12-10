using MySqlConnector;
using Recruit_Pro.Models;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class RecruiterDAL
    {
        public static int CountRecruiters()
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT COUNT(*) AS total FROM recruiter;");
            return Convert.ToInt32(dt.Rows[0]["total"]);
        }

        public static Recruiter GetRecruiterByUsername(string username)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT * FROM recruiter WHERE username = @u LIMIT 1;",
                new MySqlParameter[] { new MySqlParameter("@u", username) });
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            DataRow row = dt.Rows[0];
            return new Recruiter
            {
                recruiter_id = row["recruiter_id"].ToString() ?? null!,
                username = row["username"].ToString() ?? null!,
                password_hash = row["password_hash"].ToString() ?? null!,
                email = row["email"].ToString() ?? null!
            };
        }

        public static bool UsernameOrEmailExists(string username, string email)
        {
            DataTable dt = SqlHelper.ExecuteQuery("SELECT 1 FROM recruiter WHERE username = @u OR email = @e LIMIT 1;",
                new MySqlParameter[] { new MySqlParameter("@u", username), new MySqlParameter("@e", email) });
            return dt.Rows.Count > 0;
        }

        public static bool TryInsertFirstRecruiter(Recruiter model)
        {
            using var conn = SqlHelper.OpenConnection();
            using var acquire = new MySqlCommand("SELECT GET_LOCK(CONCAT('RecruitPro:', MD5(DATABASE())), 5);", conn);
            if (Convert.ToInt32(acquire.ExecuteScalar()) != 1) return false;

            try
            {
                using var count = new MySqlCommand("SELECT COUNT(*) FROM recruiter;", conn);
                if (Convert.ToInt32(count.ExecuteScalar()) != 0) return false;

                using var insert = new MySqlCommand("""
                    INSERT INTO recruiter (recruiter_id, username, password_hash, email)
                    VALUES (@id, @u, @p, @e);
                    """, conn);
                insert.Parameters.AddRange(new MySqlParameter[] {
                    SqlHelper.Param("@id", model.recruiter_id), SqlHelper.Param("@u", model.username),
                    SqlHelper.Param("@p", model.password_hash), SqlHelper.Param("@e", model.email)
                });
                return insert.ExecuteNonQuery() == 1;
            }
            finally
            {
                using var release = new MySqlCommand("SELECT RELEASE_LOCK(CONCAT('RecruitPro:', MD5(DATABASE())));", conn);
                release.ExecuteScalar();
            }
        }

        public static void UpdatePasswordHash(string recruiter_id, string password_hash)
        {
            SqlHelper.ExecuteNonQuery("UPDATE recruiter SET password_hash = @p WHERE recruiter_id = @id;",
                new MySqlParameter[] { new MySqlParameter("@p", password_hash), new MySqlParameter("@id", recruiter_id) });
        }
    }
}

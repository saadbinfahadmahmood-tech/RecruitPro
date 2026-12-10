using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class AdvertisementDAL
    {
        private static Advertisement ReadAdvertisement(DataRow row)
        {
            return new Advertisement
            {
                advertisement_id = (row["advertisement_id"] == DBNull.Value) ? 0 : Convert.ToInt32(row["advertisement_id"]),
                recruiter_id = row["recruiter_id"].ToString() ?? null!,
                posted_date = (row["posted_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(row["posted_date"]),
                expiry_date = (row["expiry_date"] == DBNull.Value) ? DateTime.MinValue : Convert.ToDateTime(row["expiry_date"]),
                ipl = row["ipl"].ToString() ?? null!,
                remarks = (row["remarks"] == DBNull.Value) ? "" : row["remarks"].ToString() ?? "",
                hiring_criteria = (row["hiring_criteria"] == DBNull.Value) ? "" : row["hiring_criteria"].ToString() ?? ""
            };
        }

        // List page: only the position title/department is needed, so it is read with the same query (JOIN)
        public static List<Advertisement> GetAllAdvertisementsList()
        {
            string query = "SELECT a.*, p.title AS position_title, p.department AS position_department " +
                           "FROM advertisement a INNER JOIN job_position p ON p.position_id = a.position_id " +
                           "ORDER BY a.advertisement_id DESC;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<Advertisement> advertisements = new List<Advertisement>();
            foreach (DataRow row in dt.Rows)
            {
                Advertisement ad = ReadAdvertisement(row);
                ad.Position = new Position
                {
                    position_id = Convert.ToInt32(row["position_id"]),
                    title = row["position_title"].ToString() ?? null!,
                    department = row["position_department"].ToString() ?? null!
                };
                advertisements.Add(ad);
            }
            return advertisements;
        }

        // Ads that can still receive applications / interviews (used by dropdowns)
        public static List<Advertisement> GetAdvertisementsForDropdown()
        {
            return GetAllAdvertisementsList();
        }

        public static Advertisement GetAdvertisementByID(int advertisement_id)
        {
            string query = "SELECT * FROM advertisement WHERE advertisement_id = @id;";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", advertisement_id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            DataRow row = dt.Rows[0];
            Advertisement ad = ReadAdvertisement(row);
            ad.Position = PositionDAL.GetPositionByID(Convert.ToInt32(row["position_id"]));
            return ad;
        }

        // Details page: also loads the applications of the advertisement
        public static Advertisement GetAdvertisementDetailsByID(int advertisement_id)
        {
            Advertisement ad = GetAdvertisementByID(advertisement_id);
            if (ad == null)
            {
                return null!;
            }
            ad.Applications = ApplicationDAL.GetApplicationsByAdvertisementID(advertisement_id);
            ad.Interviews = InterviewDAL.GetInterviewsByAdvertisementID(advertisement_id);
            return ad;
        }

        private static MySqlParameter[] AdvertisementParameters(Advertisement model, int positionId)
        {
            return new MySqlParameter[]
            {
                new MySqlParameter("@position_id", positionId),
                new MySqlParameter("@recruiter_id", model.recruiter_id),
                new MySqlParameter("@posted_date", model.posted_date),
                new MySqlParameter("@expiry_date", model.expiry_date),
                new MySqlParameter("@ipl", model.ipl),
                SqlHelper.Param("@remarks", model.remarks),
                SqlHelper.Param("@hiring_criteria", model.hiring_criteria)
            };
        }

        public static int InsertAdvertisement(Advertisement model, int positionId)
        {
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            int id = InsertAdvertisement(conn, tx, model, positionId);
            tx.Commit();
            return id;
        }

        internal static int InsertAdvertisement(MySqlConnection conn, MySqlTransaction tx, Advertisement model, int positionId) =>
            (int)SqlHelper.ExecuteInsert(conn, tx, """
                INSERT INTO advertisement (position_id, recruiter_id, posted_date, expiry_date, ipl, remarks, hiring_criteria)
                VALUES (@position_id, @recruiter_id, @posted_date, @expiry_date, @ipl, @remarks, @hiring_criteria);
                """, AdvertisementParameters(model, positionId));

        public static void UpdateAdvertisement(Advertisement model, int positionId)
        {
            string query = @"UPDATE advertisement SET position_id = @position_id, posted_date = @posted_date, expiry_date = @expiry_date,
                                ipl = @ipl, remarks = @remarks, hiring_criteria = @hiring_criteria
                             WHERE advertisement_id = @advertisement_id;";
            // recruiter_id is kept as it was (the recruiter who posted the advertisement)
            MySqlParameter[] parameters = new MySqlParameter[]
            {
                new MySqlParameter("@position_id", positionId),
                new MySqlParameter("@posted_date", model.posted_date),
                new MySqlParameter("@expiry_date", model.expiry_date),
                new MySqlParameter("@ipl", model.ipl),
                SqlHelper.Param("@remarks", model.remarks),
                SqlHelper.Param("@hiring_criteria", model.hiring_criteria),
                new MySqlParameter("@advertisement_id", model.advertisement_id)
            };
            SqlHelper.ExecuteNonQuery(query, parameters);
        }

        // Throws (MySqlException) when applications or interviews exist for the advertisement
        public static void DeleteAdvertisement(int advertisement_id)
        {
            string query = "DELETE FROM advertisement WHERE advertisement_id = @id;";
            SqlHelper.ExecuteNonQuery(query, new MySqlParameter[] { new MySqlParameter("@id", advertisement_id) });
        }
    }
}

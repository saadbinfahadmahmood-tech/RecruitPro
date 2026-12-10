using MySqlConnector;
using Recruit_Pro.Models;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class QualificationDAL
    {
        private static Qualification ReadQualification(DataRow row)
        {
            return new Qualification
            {
                qualification_id = Convert.ToInt32(row["id"]),
                qualification = row["qualification"].ToString() ?? null!,
                qualification_level = row["qualification_level"].ToString() ?? null!,
                qualification_area = row["qualification_area"].ToString() ?? null!
            };
        }

        public static Qualification GetQualificationByID(int qualification_id)
        {
            string query = "SELECT * FROM qualifications_details WHERE id = @qualification_id";
            MySqlParameter[] parameters = new MySqlParameter[]
            {
                new MySqlParameter("@qualification_id", qualification_id)
            };
            DataTable dt = SqlHelper.ExecuteQuery(query, parameters);
            if (dt.Rows.Count == 0)
                return null!;
            return ReadQualification(dt.Rows[0]);
        }

        // All degrees (used by the dropdown / multi-select lists of the forms)
        public static List<Qualification> GetAllQualificationsList()
        {
            string query = "SELECT * FROM qualifications_details ORDER BY Qualification_Level, Qualification_Area, Qualification";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<Qualification> qualifications = new List<Qualification>();
            foreach (DataRow row in dt.Rows)
            {
                qualifications.Add(ReadQualification(row));
            }
            return qualifications;
        }
    }
}

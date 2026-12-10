using MySqlConnector;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using System.Data;

namespace Recruit_Pro.Data_Access_Layer
{
    public class PositionDAL
    {
        private const string LocationCountry = "Pakistan"; // cities are picked from this country only

        private static Position ReadPosition(DataRow row)
        {
            return new Position
            {
                position_id = Convert.ToInt32(row["position_id"]),
                title = row["title"].ToString() ?? null!,
                department = row["department"].ToString() ?? null!,
                description = (row["description"] == DBNull.Value) ? "" : row["description"].ToString(),
                gender = (row["gender"] == DBNull.Value) ? null : (GenderType)Convert.ToInt32(row["gender"]),
                responsibilities = (row["responsibilities"] == DBNull.Value) ? "" : row["responsibilities"].ToString(),
                domicile = (row["domicile"] == DBNull.Value) ? "" : row["domicile"].ToString(),
                starting_salary = (row["starting_salary"] == DBNull.Value) ? null : Convert.ToInt32(row["starting_salary"]),
                maximum_salary = (row["maximum_salary"] == DBNull.Value) ? null : Convert.ToInt32(row["maximum_salary"]),
                scale = (row["scale"] == DBNull.Value) ? "" : row["scale"].ToString(),
                minimum_age = (row["minimum_age"] == DBNull.Value) ? null : Convert.ToInt32(row["minimum_age"]),
                maximum_age = (row["maximum_age"] == DBNull.Value) ? null : Convert.ToInt32(row["maximum_age"]),
                status = (row["status"] == DBNull.Value) ? PositionStatus.Open : (PositionStatus)Convert.ToInt32(row["status"]),
                remarks = (row["remarks"] == DBNull.Value) ? "" : row["remarks"].ToString()
            };
        }

        public static List<Position> GetAllPositionsList()
        {
            string query = "SELECT * FROM job_position ORDER BY position_id DESC;";
            DataTable dt = SqlHelper.ExecuteQuery(query);
            List<Position> positions = new List<Position>();
            foreach (DataRow row in dt.Rows)
            {
                positions.Add(ReadPosition(row));
            }
            return positions;
        }

        public static List<Qualification> GetPositionQualificationsByID(int id)
        {
            List<Qualification> position_qualifications = new List<Qualification>();
            string query = "SELECT q.* FROM position_qualification pq INNER JOIN qualifications_details q ON q.id = pq.degree WHERE pq.position_id = @id ORDER BY q.Qualification_Level, q.Qualification";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            foreach (DataRow row in dt.Rows)
            {
                position_qualifications.Add(new Qualification
                {
                    qualification_id = Convert.ToInt32(row["id"]),
                    qualification = row["Qualification"].ToString() ?? null!,
                    qualification_level = row["Qualification_Level"].ToString() ?? null!,
                    qualification_area = row["Qualification_Area"].ToString() ?? null!
                });
            }
            return position_qualifications;
        }

        public static List<Experience> GetPositionExperiencesByID(int id)
        {
            List<Experience> position_experiences = new List<Experience>();
            string query = "SELECT * FROM experience WHERE position_id = @id";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            foreach (DataRow row in dt.Rows)
            {
                position_experiences.Add(new Experience
                {
                    experience_id = Convert.ToInt32(row["experience_id"]),
                    experience_years = Convert.ToInt32(row["experience_years"]),
                    experience_area = (row["experience_area"] == DBNull.Value) ? "" : row["experience_area"].ToString() ?? ""
                });
            }
            return position_experiences;
        }

        // Cities of the position, e.g. "Lahore" (province is read from the states table)
        public static void LoadPositionLocations(Position position)
        {
            string query = "SELECT c.name AS city, s.name AS state FROM position_location pl " +
                           "INNER JOIN cities c ON c.id = pl.position_city " +
                           "INNER JOIN states s ON s.id = c.stateId WHERE pl.position_id = @id ORDER BY c.name";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", position.position_id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            position._locations = new List<string>();
            position._provinces = new List<string>();
            foreach (DataRow row in dt.Rows)
            {
                position._locations.Add(row["city"].ToString() ?? "");
                string state = row["state"].ToString() ?? "";
                if (!position._provinces.Contains(state))
                {
                    position._provinces.Add(state);
                }
            }
        }

        public static Position GetPositionByID(string id)
        {
            string query = "SELECT * FROM job_position WHERE position_id = @id";
            MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@id", id) };
            DataTable dt = SqlHelper.ExecuteQuery(query, param);
            if (dt.Rows.Count == 0)
            {
                return null!;
            }
            Position position = ReadPosition(dt.Rows[0]);
            position.Qualifications = GetPositionQualificationsByID(position.position_id);
            position.Experiences = GetPositionExperiencesByID(position.position_id);
            LoadPositionLocations(position);
            return position;
        }

        public static Position GetPositionByID(int id)
        {
            return GetPositionByID(id.ToString());
        }

        // City names that are not found in the cities table are returned in notFound
        private static List<int> GetCityIDsByNames(List<string> names, List<string> notFound)
        {
            List<int> ids = new List<int>();
            foreach (string name in names)
            {
                string query = "SELECT c.id FROM cities c INNER JOIN states s ON s.id = c.stateId " +
                               "INNER JOIN countries co ON co.id = s.countryId " +
                               "WHERE co.name = @country AND c.name = @name LIMIT 1";
                MySqlParameter[] param = new MySqlParameter[] { new MySqlParameter("@country", LocationCountry), new MySqlParameter("@name", name) };
                DataTable dt = SqlHelper.ExecuteQuery(query, param);
                if (dt.Rows.Count == 0)
                {
                    notFound.Add(name);
                    continue;
                }
                int id = Convert.ToInt32(dt.Rows[0]["id"]);
                if (!ids.Contains(id))
                {
                    ids.Add(id);
                }
            }
            return ids;
        }

        // qualifications / experiences / cities of the position are saved together with the position row
        private static void SaveChildren(MySqlConnection conn, MySqlTransaction tx, int positionId, Position model, List<int> cityIds)
        {
            foreach (Qualification q in model.Qualifications)
            {
                SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO position_qualification (position_id, degree) VALUES (@p, @d);",
                    new MySqlParameter[] { new MySqlParameter("@p", positionId), new MySqlParameter("@d", q.qualification_id) });
            }
            foreach (Experience e in model.Experiences)
            {
                SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO experience (position_id, experience_years, experience_area) VALUES (@p, @y, @a);",
                    new MySqlParameter[] { new MySqlParameter("@p", positionId), new MySqlParameter("@y", e.experience_years), SqlHelper.Param("@a", e.experience_area) });
            }
            foreach (int cityId in cityIds)
            {
                SqlHelper.ExecuteNonQuery(conn, tx, "INSERT INTO position_location (position_id, position_city) VALUES (@p, @c);",
                    new MySqlParameter[] { new MySqlParameter("@p", positionId), new MySqlParameter("@c", cityId) });
            }
        }

        private static MySqlParameter[] PositionParameters(Position model)
        {
            return new MySqlParameter[]
            {
                SqlHelper.Param("@title", model.title),
                SqlHelper.Param("@department", model.department),
                SqlHelper.Param("@description", model.description),
                SqlHelper.Param("@gender", model.gender.HasValue ? (object)(int)model.gender.Value : null),
                SqlHelper.Param("@responsibilities", model.responsibilities),
                SqlHelper.Param("@domicile", model.domicile),
                SqlHelper.Param("@starting_salary", model.starting_salary),
                SqlHelper.Param("@maximum_salary", model.maximum_salary),
                SqlHelper.Param("@scale", model.scale),
                SqlHelper.Param("@minimum_age", model.minimum_age),
                SqlHelper.Param("@maximum_age", model.maximum_age),
                new MySqlParameter("@status", (int)model.status),
                SqlHelper.Param("@remarks", model.remarks)
            };
        }

        // Returns the new position id. cities listed in model._locations that do not exist are returned in notFound.
        public static int InsertPosition(Position model, List<string> notFound)
        {
            var cityIds = GetCityIDsByNames(model._locations, notFound);
            using var conn = SqlHelper.OpenConnection();
            using var tx = conn.BeginTransaction();
            int id = InsertPosition(conn, tx, model, cityIds);
            tx.Commit();
            return id;
        }

        internal static int InsertPosition(MySqlConnection conn, MySqlTransaction tx, Position model, List<int> cityIds)
        {
            const string query = """
                INSERT INTO job_position (title, department, description, gender, responsibilities, domicile,
                    starting_salary, maximum_salary, scale, minimum_age, maximum_age, status, remarks)
                VALUES (@title, @department, @description, @gender, @responsibilities, @domicile,
                    @starting_salary, @maximum_salary, @scale, @minimum_age, @maximum_age, @status, @remarks);
                """;
            int id = (int)SqlHelper.ExecuteInsert(conn, tx, query, PositionParameters(model));
            SaveChildren(conn, tx, id, model, cityIds);
            return id;
        }

        public static void UpdatePosition(Position model, List<string> notFound)
        {
            List<int> cityIds = GetCityIDsByNames(model._locations, notFound);
            string query = @"UPDATE job_position SET
                                title = @title, department = @department, description = @description, gender = @gender,
                                responsibilities = @responsibilities, domicile = @domicile, starting_salary = @starting_salary,
                                maximum_salary = @maximum_salary, scale = @scale, minimum_age = @minimum_age,
                                maximum_age = @maximum_age, status = @status, remarks = @remarks
                             WHERE position_id = @position_id;";
            List<MySqlParameter> parameters = new List<MySqlParameter>(PositionParameters(model));
            parameters.Add(new MySqlParameter("@position_id", model.position_id));
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        SqlHelper.ExecuteNonQuery(conn, tx, query, parameters.ToArray());
                        MySqlParameter[] idParam = new MySqlParameter[] { new MySqlParameter("@p", model.position_id) };
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM position_qualification WHERE position_id = @p;", idParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM experience WHERE position_id = @p;", idParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM position_location WHERE position_id = @p;", idParam);
                        SaveChildren(conn, tx, model.position_id, model, cityIds);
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

        // Throws (MySqlException) when an advertisement still uses the position
        public static void DeletePosition(int id)
        {
            using (MySqlConnection conn = SqlHelper.OpenConnection())
            {
                using (MySqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        MySqlParameter[] idParam = new MySqlParameter[] { new MySqlParameter("@p", id) };
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM position_location WHERE position_id = @p;", idParam);
                        SqlHelper.ExecuteNonQuery(conn, tx, "DELETE FROM job_position WHERE position_id = @p;", idParam);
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
    }
}

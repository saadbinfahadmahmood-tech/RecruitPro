using MySqlConnector;
using System.Data;

namespace Recruit_Pro
{
    public static class SqlHelper
    {
        public static string ConnectionString { get; set; } = string.Empty;

        // DQL (Select) using MySqlParameter
        public static DataTable ExecuteQuery(string sqlQuery, MySqlParameter[]? parameters = null)
        {
            DataTable dataTable = new DataTable();
            using (MySqlConnection connection = new MySqlConnection(ConnectionString))
            {
                using (MySqlCommand command = new MySqlCommand(sqlQuery, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters); // Adds all parameters at once
                    }
                    using (MySqlDataAdapter adapter = new MySqlDataAdapter(command))
                    {
                        connection.Open();
                        adapter.Fill(dataTable);
                    }
                }
            }
            return dataTable;
        }

        // DML (Insert/Update/Delete) using MySqlParameter
        public static int ExecuteNonQuery(string sqlCommand, MySqlParameter[]? parameters = null)
        {
            int rowsAffected = 0;
            using (MySqlConnection connection = new MySqlConnection(ConnectionString))
            {
                using (MySqlCommand command = new MySqlCommand(sqlCommand, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }
                    connection.Open();
                    rowsAffected = command.ExecuteNonQuery();
                }
            }
            return rowsAffected;
        }

        // Builds a parameter; null or empty text is stored as NULL
        public static MySqlParameter Param(string name, object? value)
        {
            if (value == null || (value is string text && text.Length == 0))
            {
                return new MySqlParameter(name, DBNull.Value);
            }
            return new MySqlParameter(name, value);
        }

        // INSERT that returns the new auto-increment id
        public static long ExecuteInsert(string sqlCommand, MySqlParameter[]? parameters = null)
        {
            using (MySqlConnection connection = new MySqlConnection(ConnectionString))
            {
                using (MySqlCommand command = new MySqlCommand(sqlCommand, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }
                    connection.Open();
                    command.ExecuteNonQuery();
                    return command.LastInsertedId;
                }
            }
        }

        // ---- Same helpers, but inside an open transaction (used when several tables must be saved together)
        public static MySqlConnection OpenConnection()
        {
            MySqlConnection connection = new MySqlConnection(ConnectionString);
            connection.Open();
            return connection;
        }

        public static int ExecuteNonQuery(MySqlConnection connection, MySqlTransaction transaction, string sqlCommand, MySqlParameter[]? parameters = null)
        {
            using (MySqlCommand command = new MySqlCommand(sqlCommand, connection, transaction))
            {
                if (parameters != null)
                {
                    command.Parameters.AddRange(parameters);
                }
                return command.ExecuteNonQuery();
            }
        }

        public static long ExecuteInsert(MySqlConnection connection, MySqlTransaction transaction, string sqlCommand, MySqlParameter[]? parameters = null)
        {
            using (MySqlCommand command = new MySqlCommand(sqlCommand, connection, transaction))
            {
                if (parameters != null)
                {
                    command.Parameters.AddRange(parameters);
                }
                command.ExecuteNonQuery();
                return command.LastInsertedId;
            }
        }
    }
}

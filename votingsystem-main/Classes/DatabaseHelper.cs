using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace STIVotingSystem.Classes
{
   
    public static class DatabaseHelper
    {
        private const string ConnectionStringName = "VotingDB";

        public static string ConnectionString
        {
            get
            {
                ConnectionStringSettings settings =
                    ConfigurationManager.ConnectionStrings[ConnectionStringName];
                if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                {
                    throw new ConfigurationErrorsException(
                        "The database connection string '" + ConnectionStringName +
                        "' is not configured in Web.config.");
                }
                return settings.ConnectionString;
            }
        }

        public static SqlConnection CreateConnection()
        {
            return new SqlConnection(ConnectionString);
        }

        /// <summary>
        /// Returns true when the configured database can be reached. Used by pages
        /// to show a friendly message instead of a raw SQL error.
        /// </summary>
        public static bool CanConnect(out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                using (SqlConnection conn = CreateConnection())
                {
                    conn.Open();
                }
                return true;
            }
            catch (ConfigurationErrorsException ex)
            {
                errorMessage = ex.Message;
                return false;
            }
            catch (SqlException)
            {
                errorMessage =
                    "Unable to connect to the database. Please verify that SQL Server is running " +
                    "and that the STIVotingSystem database is available.";
                return false;
            }
        }

        public static int ExecuteNonQuery(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null)
                {
                    cmd.Parameters.AddRange(parameters);
                }
                conn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        public static object ExecuteScalar(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null)
                {
                    cmd.Parameters.AddRange(parameters);
                }
                conn.Open();
                return cmd.ExecuteScalar();
            }
        }

        public static T ExecuteScalarOrDefault<T>(string sql, T defaultValue, params SqlParameter[] parameters)
        {
            object value = ExecuteScalar(sql, parameters);
            if (value == null || value == DBNull.Value)
            {
                return defaultValue;
            }
            return (T)Convert.ChangeType(value, typeof(T));
        }

        public static DataTable GetDataTable(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null)
                {
                    cmd.Parameters.AddRange(parameters);
                }
                using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    return table;
                }
            }
        }

        public static SqlParameter Parameter(string name, SqlDbType type, object value)
        {
            SqlParameter parameter = new SqlParameter(name, type);
            parameter.Value = value == null ? DBNull.Value : value;
            return parameter;
        }

        public static SqlParameter Parameter(string name, object value)
        {
            SqlParameter parameter = new SqlParameter(name, value == null ? DBNull.Value : value);
            return parameter;
        }
    }
}
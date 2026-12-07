using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.SQLite;
using System.IO;

namespace UltimateKtv;

public class DbHelper
{
	public class SQLite
	{
		public static SQLiteConnection OpenConn(string Database, string? Password = null)
		{
			// Using a connection string builder is a more robust and readable
			// way to construct connection strings than manual concatenation.
			var builder = new SQLiteConnectionStringBuilder
			{
				DataSource = Database,
				Version = 3,
				// Compress = true // This property may not exist in older package versions.
			};

			if (!string.IsNullOrEmpty(Password))
			{
				builder.Password = Password;
			}

			// Use the indexer to set the 'Compress' property for broader compatibility.
			builder["Compress"] = true;

			var connection = new SQLiteConnection(builder.ConnectionString);

			try
			{
                connection.Open();
			}
			catch (Exception ex)
            {
                // It's better to let the caller handle the exception or log it,
                // rather than swallowing it silently.
                Console.WriteLine($"Failed to open SQLite connection: {ex.Message}");
                connection.Dispose(); // Ensure connection is disposed on failure
                throw;
            }
			return connection;
		}

		public static DataTable GetDataTable(string Database, string SQLString, string? Password = null)
		{
			using var connection = OpenConn(Database, Password);
			using var adapter = new SQLiteDataAdapter(SQLString, connection);
			using var dataSet = new DataSet();
			adapter.Fill(dataSet);
			// Safely handle cases where the query returns no data tables to prevent an exception.
			if (dataSet.Tables.Count > 0)
			{
				return dataSet.Tables[0];
			}
			// Return a new, empty DataTable if no data was returned.
			return new DataTable();
		}

		public static List<Dictionary<string, object?>> GetDictionary(string Database, string SQLString, string? Password = null)
		{
			using var connection = OpenConn(Database, Password);
			using var adapter = new SQLiteDataAdapter(SQLString, connection);
			using var dataSet = new DataSet();
			adapter.Fill(dataSet);
			// Safely handle cases where the query returns no data tables.
			if (dataSet.Tables.Count > 0)
			{
				return dataSet.Tables[0].ToDictionary();
			}
			return new List<Dictionary<string, object?>>();
		}

		public static List<string> GetDBTableList(string Database, string? Password = null)
		{
			var tableList = new List<string>();
			if (File.Exists(Database))
			{
				// GetSchema("Tables") 的 TABLE_TYPE 在 System.Data.SQLite 2.x 不是 "TABLE"，直接查 sqlite_master
				using var connection = OpenConn(Database, Password);
				using var command = connection.CreateCommand();
				command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'";
				using var reader = command.ExecuteReader();
				while (reader.Read())
				{
					tableList.Add(reader.GetString(0));
				}
			}
			return tableList;
		}

		public static List<string> GetDBColumnList(string Database, string TableName, string? Password = null)
		{
			var columnList = new List<string>();
			using var connection = OpenConn(Database, Password);
			// The restriction array must be declared as nullable (string?[]) to allow null elements.
			using DataTable schema = connection.GetSchema("Columns", new string?[4] { null, null, TableName, null });
			foreach (DataRow row in schema.Rows)
            {
				// Safely convert the column name to a string and add it to the list.
				var columnName = row["COLUMN_NAME"]?.ToString();
				if (!string.IsNullOrEmpty(columnName))
				{
					columnList.Add(columnName);
				}
            }
			return columnList;
		}

		public static void CompactSQLiteDB(string Database, string? Password = null)
		{
			if (!File.Exists(Database))
			{
				return;
			}
			using var connection = OpenConn(Database, Password);
			using var command = connection.CreateCommand();
			command.CommandText = "VACUUM;";
			command.ExecuteNonQuery();
		}
	}
}

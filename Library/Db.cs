using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.SQLite;
using System.IO;

namespace UltimateKtv;

public enum DbKind
{
	Access,
	SQLite
}

/// <summary>
/// Single entry point for the song database. Uses CrazySong.db (SQLite) when it exists next to the exe,
/// otherwise CrazySong.mdb (Access). Callers write "?" placeholders and pass values in the same order;
/// both providers bind them positionally. Access goes through <see cref="AccessDatabase"/> (pure managed, no ACE / Jet
/// OLE DB needed), which interprets only the SQL subset listed there.
/// </summary>
public static class Db
{
	public const string AccessFileName = "CrazySong.mdb";
	public const string SQLiteFileName = "CrazySong.db";

	public static DbKind Kind { get; }
	public static string FilePath { get; }
	public static bool IsAccess => Kind == DbKind.Access;

	/// <summary>Access 歌庫 (只在 <see cref="IsAccess"/> 時有值)。</summary>
	public static AccessDatabase Access => _access ?? throw new InvalidOperationException("The song database is not Access.");
	private static readonly AccessDatabase? _access;

	static Db()
	{
		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string sqlitePath = Path.Combine(baseDir, SQLiteFileName);
		if (File.Exists(sqlitePath))
		{
			Kind = DbKind.SQLite;
			FilePath = sqlitePath;
		}
		else
		{
			Kind = DbKind.Access;
			FilePath = Path.Combine(baseDir, AccessFileName);
			_access = new AccessDatabase(FilePath);
		}
	}

	public static DataTable GetDataTable(string sql, params object?[] args)
	{
		if (IsAccess) return Access.Query(sql, args);
		using var connection = DbHelper.SQLite.OpenConn(FilePath);
		using var command = (SQLiteCommand)CreateCommand(connection, sql, args);
		using var adapter = new SQLiteDataAdapter(command);
		var table = new DataTable();
		adapter.Fill(table);
		return table;
	}

	public static List<Dictionary<string, object?>> GetDictionary(string sql, params object?[] args) =>
		GetDataTable(sql, args).ToDictionary();

	public static int ExecuteNonQuery(string sql, params object?[] args)
	{
		if (IsAccess) return Access.Execute(sql, args);
		using var connection = DbHelper.SQLite.OpenConn(FilePath);
		using var command = CreateCommand(connection, sql, args);
		return command.ExecuteNonQuery();
	}

	public static List<string> GetTableList() =>
		IsAccess ? Access.GetTableList() : DbHelper.SQLite.GetDBTableList(FilePath);

	private static DbCommand CreateCommand(DbConnection connection, string sql, object?[] args)
	{
		var command = connection.CreateCommand();
		command.CommandText = sql;
		foreach (var arg in args)
		{
			var parameter = command.CreateParameter();
			parameter.Value = arg ?? DBNull.Value;
			command.Parameters.Add(parameter);
		}
		return command;
	}
}

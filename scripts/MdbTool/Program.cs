using System.Data;
using System.Globalization;
using System.Text;
using UltimateKtv;

// 用法：
//   MdbTool tables <mdb>                      列出使用者資料表，一行一個
//   MdbTool exec   <mdb> <sql> [參數 ...]     執行 UPDATE/DELETE/INSERT/CREATE TABLE，印出影響列數
//   MdbTool query  <mdb> <sql> [參數 ...]     執行 SELECT，每列以 Tab 分隔印出
// SQL 用 ? 位置參數 (語法限制見 AccessDatabase)。參數預設是字串；i:123 為整數、null 為 NULL。
Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length < 2) return Usage();

var db = new AccessDatabase(Path.GetFullPath(args[1]));
try
{
	switch (args[0])
	{
		case "tables":
			foreach (var table in db.GetTableList()) Console.WriteLine(table);
			return 0;
		case "exec" when args.Length >= 3:
			Console.WriteLine(db.Execute(args[2], Parameters(args)));
			return 0;
		case "query" when args.Length >= 3:
			foreach (DataRow row in db.Query(args[2], Parameters(args)).Rows)
				Console.WriteLine(string.Join("\t", row.ItemArray.Select(v => v is DBNull ? "" : Convert.ToString(v, CultureInfo.InvariantCulture))));
			return 0;
		default:
			return Usage();
	}
}
catch (Exception ex)
{
	Console.Error.WriteLine($"{ex.GetType().Name}: {ex.Message}");
	return 1;
}

static object?[] Parameters(string[] args) => args.Skip(3).Select(a =>
	a == "null" ? null :
	a.StartsWith("i:", StringComparison.Ordinal) ? int.Parse(a.Substring(2), CultureInfo.InvariantCulture) :
	(object?)a).ToArray();

static int Usage()
{
	Console.Error.WriteLine("用法: MdbTool tables <mdb> | MdbTool exec <mdb> <sql> [參數...] | MdbTool query <mdb> <sql> [參數...] (參數: 字串、i:整數、null)");
	return 2;
}

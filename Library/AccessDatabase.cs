using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using JetDatabaseWriter;
using JetDatabaseWriter.Enums;
using JetDatabaseWriter.Models;

namespace UltimateKtv;

/// <summary>
/// Access 歌庫 (.mdb) 的存取：用純 managed 的 JetDatabaseWriter 直接讀寫檔案，不需要安裝 ACE / Jet OLE DB
/// (x64 不必再裝 Microsoft Access Database Engine)。
///
/// 套件沒有 SQL 引擎，這裡直譯程式實際用到的 SQL 子集，讓呼叫端與 SQLite 共用同一份 SQL 字串：
/// <list type="bullet">
/// <item>SELECT [DISTINCT] * | 欄位, … | COUNT(*) FROM 表 [WHERE 條件] [ORDER BY 欄位 [ASC|DESC], …]</item>
/// <item>UPDATE 表 SET 欄位 = 運算式, … [WHERE 條件]</item>
/// <item>DELETE FROM 表 [WHERE 條件]</item>
/// <item>INSERT INTO 表 (欄位, …) VALUES (運算式, …)</item>
/// <item>CREATE TABLE 表 (欄位 型別[(長度)] [NOT NULL] [DEFAULT 常值] [PRIMARY KEY], …, [CONSTRAINT 名稱 PRIMARY KEY (欄位, …)])</item>
/// </list>
/// 條件與運算式：<c>?</c> 位置參數、'字串'、數字、NULL、欄位、IIF(c, a, b)、+ -、= &lt;&gt; &lt; &gt; &lt;= &gt;=、
/// IS [NOT] NULL、AND / OR / NOT、括號。字串比較分大小寫 (與 SQLite 相同)。其他語法一律丟 <see cref="NotSupportedException"/>，
/// 新增 SQL 時要確認這裡支援。
///
/// 每個操作都重新開檔、做完就關，並以 <see cref="FileShare.ReadWrite"/> 開檔，讓加歌程式 (SongMgr，Jet/ACE) 同時開著歌庫時仍可讀寫。
/// 同一個實例的操作彼此序列化。
/// </summary>
public sealed class AccessDatabase
{
	private readonly object _gate = new();

	public AccessDatabase(string filePath)
	{
		FilePath = filePath;
	}

	public string FilePath { get; }

	/// <summary>執行 SELECT，回傳結果表 (欄位型別與 OleDb 讀到的相同)。</summary>
	public DataTable Query(string sql, params object?[] args)
	{
		var statement = SqlParser.Parse(sql);
		if (statement is not SelectStatement select)
			throw new NotSupportedException($"Query 只接受 SELECT：{sql}");
		lock (_gate) return Run(() => SelectAsync(select, args ?? Array.Empty<object?>()));
	}

	/// <summary>執行 UPDATE / DELETE / INSERT / CREATE TABLE，回傳影響的列數。</summary>
	public int Execute(string sql, params object?[] args)
	{
		var statement = SqlParser.Parse(sql);
		args ??= Array.Empty<object?>();
		lock (_gate)
		{
			return statement switch
			{
				UpdateStatement update => Run(() => UpdateAsync(update, args)),
				DeleteStatement delete => Run(() => DeleteAsync(delete, args)),
				InsertStatement insert => Run(() => InsertAsync(insert, args)),
				CreateTableStatement create => Run(() => CreateTableAsync(create)),
				_ => throw new NotSupportedException($"Execute 不接受 SELECT：{sql}")
			};
		}
	}

	/// <summary>使用者資料表的名稱。</summary>
	public List<string> GetTableList()
	{
		if (!File.Exists(FilePath)) return new List<string>();
		lock (_gate)
		{
			return Run(async () =>
			{
				await using var reader = await OpenReaderAsync().ConfigureAwait(false);
				return (await reader.ListTablesAsync().ConfigureAwait(false)).ToList();
			});
		}
	}

	/// <summary>文字欄位宣告的字數；欄位不存在或不是 Text (例如 Memo) 時回傳 null。</summary>
	public int? GetTextColumnLength(string table, string column)
	{
		lock (_gate)
		{
			return Run(async () =>
			{
				await using var reader = await OpenReaderAsync().ConfigureAwait(false);
				var metadata = await reader.GetColumnMetadataAsync(table).ConfigureAwait(false);
				var match = metadata.FirstOrDefault(m => string.Equals(m.Name, column, StringComparison.OrdinalIgnoreCase));
				if (match == null || !string.Equals(match.TypeName, "Text", StringComparison.OrdinalIgnoreCase)) return (int?)null;
				return TextLength(match);
			});
		}
	}

	private static int? TextLength(ColumnMetadata column) =>
		string.Equals(column.TypeName, "Text", StringComparison.OrdinalIgnoreCase) && column.Size.Value is { } chars ? Convert.ToInt32(chars) : null;

	// 重建資料表時能照原樣複製的欄位型別 (程式要改長度的表只有這些型別)
	private static readonly HashSet<string> RebuildableTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		"Text", "Memo", "Byte", "Integer", "Long Integer", "Single", "Double", "Date/Time", "Yes/No"
	};

	/// <summary>
	/// 把文字欄位改成 <paramref name="length"/> 字 (取代 Jet 的 ALTER TABLE … ALTER COLUMN，套件沒有這個操作)。
	/// 做法是在一個交易裡重建資料表：以新長度建暫存表 (欄位順序、屬性、索引照舊)，複製所有列，刪除原表，再把暫存表改回原名；
	/// 任何一步失敗都整個還原。長度相同時不動並回傳 false。
	/// 會截斷既有資料、表有關聯 (relationship)、或含無法照原樣複製的欄位型別時丟例外，不修改。
	/// </summary>
	public bool SetTextColumnLength(string table, string column, int length)
	{
		if (length is < 1 or > 255) throw new ArgumentOutOfRangeException(nameof(length), "Text 欄位長度須為 1–255");
		lock (_gate) return Run(() => SetTextColumnLengthAsync(table, column, length));
	}

	private async Task<bool> SetTextColumnLengthAsync(string table, string column, int length)
	{
		List<ColumnMetadata> metadata;
		IReadOnlyList<IndexMetadata> indexes;
		DataTable rows;
		List<string> tables;
		await using (var reader = await OpenReaderAsync().ConfigureAwait(false))
		{
			tables = (await reader.ListTablesAsync().ConfigureAwait(false)).ToList();
			metadata = (await reader.GetColumnMetadataAsync(table).ConfigureAwait(false)).OrderBy(m => m.Ordinal).ToList();
			var relationships = await reader.ListRelationshipsAsync().ConfigureAwait(false);
			if (relationships.Any(r => string.Equals(r.PrimaryTable, table, StringComparison.OrdinalIgnoreCase) || string.Equals(r.ForeignTable, table, StringComparison.OrdinalIgnoreCase)))
				throw new NotSupportedException($"{table} 有關聯 (relationship)，不能重建");
			indexes = await reader.ListIndexesAsync(table).ConfigureAwait(false);
			rows = await reader.ReadTableAsync(table).ConfigureAwait(false);
		}

		var target = metadata.FirstOrDefault(m => string.Equals(m.Name, column, StringComparison.OrdinalIgnoreCase))
			?? throw new ArgumentException($"{table} 沒有欄位 {column}");
		if (TextLength(target) is not int current) throw new NotSupportedException($"{table}.{column} 不是 Text 欄位");
		if (current == length) return false;
		var unsupported = metadata.FirstOrDefault(m => !RebuildableTypes.Contains(m.TypeName) || m.IsCalculated || m.IsHyperlink);
		if (unsupported != null) throw new NotSupportedException($"{table}.{unsupported.Name} 的型別 {unsupported.TypeName} 無法照原樣重建");
		int longest = rows.Rows.Cast<DataRow>().Select(r => r[target.Name] is string s ? s.Length : 0).DefaultIfEmpty(0).Max();
		if (longest > length) throw new InvalidOperationException($"{table}.{column} 已有 {longest} 字的資料，不能改成 {length} 字");

		var columns = metadata.Select(m => new ColumnDefinition(m.Name, m.ClrType,
			m == target ? length : TextLength(m) ?? 0) // Memo 與非文字欄位用 0
		{
			IsNullable = m.IsNullable,
			// 屬性不存在代表不限制空字串 (例如 Jet DDL 建的欄位)；套件建欄位的預設卻是不允許
			AllowZeroLength = m.AllowZeroLength ?? m.ClrType == typeof(string),
			DefaultValueExpression = m.DefaultValueExpression,
			ValidationRuleExpression = m.ValidationRuleExpression,
			ValidationText = m.ValidationText,
			Description = m.Description,
			TextCollation = m.TextCollation,
		}).ToList();
		// 主鍵欄位會被套件標成必填 (原表可能沒標)；主鍵索引本來就拒絕 NULL，行為不變
		var indexDefinitions = indexes.Select(i => new IndexDefinition(i.Name, i.Columns.Select(c => c.Name).ToList())
		{
			IsPrimaryKey = i.Kind == IndexKind.PrimaryKey,
			IsUnique = i.Kind != IndexKind.PrimaryKey && i.EnforcesUniqueness,
			IgnoreNulls = i.IgnoreNulls,
			IsRequired = i.IsRequired,
			DescendingColumns = i.Columns.Where(c => !c.IsAscending).Select(c => c.Name).ToList(),
		}).ToList();

		string temp = table + "_UktvRebuild";
		if (tables.Contains(temp, StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException($"暫存表 {temp} 已存在");
		var values = rows.Rows.Cast<DataRow>().Select(r => r.ItemArray.Select(v => v is DBNull ? null : v).ToArray()).ToList();

		await using var writer = await OpenWriterAsync().ConfigureAwait(false);
		await using var transaction = await writer.BeginTransactionAsync().ConfigureAwait(false);
		await writer.CreateTableAsync(temp, columns, indexDefinitions).ConfigureAwait(false);
		if (values.Count > 0) await writer.InsertRowsAsync(temp, values).ConfigureAwait(false);
		await writer.DropTableAsync(table).ConfigureAwait(false);
		await writer.RenameTableAsync(temp, table).ConfigureAwait(false);
		await transaction.CommitAsync().ConfigureAwait(false);
		return true;
	}

	// ---------------- 開檔 ----------------

	// 以路徑開檔時套件只允許唯讀共用，SongMgr (Jet/ACE) 開著歌庫就會失敗；直接交 FileStream 也會再以路徑取得唯讀租約。
	// 包成一般 Stream 交給 reader 才能與其他程式共用。
	private async Task<AccessReader> OpenReaderAsync()
	{
		var file = new ReadOnlyStreamWrapper(new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess));
		try
		{
			return await AccessReader.OpenAsync(file, new AccessReaderOptions(), leaveOpen: false).ConfigureAwait(false);
		}
		catch
		{
			await file.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}

	// RespectExistingLockFile = false：SongMgr 開著歌庫時會留下 .ldb，仍要能寫入 (套件會在 .ldb 登記自己並取 Jet 相容的頁面鎖)。
	// UseTransactionalWrites = false：不要求每次寫入 flush 到磁碟 (與 Jet 相同)，單筆更新從約 300ms 降到約 100ms；寫入本身仍是原子的。
	private async Task<AccessWriter> OpenWriterAsync()
	{
		var file = new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess);
		var options = new AccessWriterOptions { RespectExistingLockFile = false, UseTransactionalWrites = false };
		try
		{
			return await AccessWriter.OpenAsync(file, options, leaveOpen: false).ConfigureAwait(false);
		}
		catch
		{
			await file.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}

	// 在執行緒集區跑，避免在 UI 執行緒同步等待 async 程式時卡死。
	private static T Run<T>(Func<Task<T>> operation) => Task.Run(operation).GetAwaiter().GetResult();

	// ---------------- 執行 ----------------

	private async Task<DataTable> ReadTableAsync(string table)
	{
		await using var reader = await OpenReaderAsync().ConfigureAwait(false);
		return await reader.ReadTableAsync(table).ConfigureAwait(false);
	}

	private async Task<DataTable> SelectAsync(SelectStatement select, object?[] args)
	{
		var source = await ReadTableAsync(select.Table).ConfigureAwait(false);
		var context = new RowContext(source, args);
		IEnumerable<DataRow> rows = source.Rows.Cast<DataRow>();
		if (select.Where != null) rows = rows.Where(r => context.Matches(select.Where, r));
		if (select.OrderBy.Count > 0)
		{
			foreach (var key in select.OrderBy) RowContext.ResolveColumn(source, key.Column);
			IOrderedEnumerable<DataRow>? ordered = null;
			foreach (var key in select.OrderBy)
			{
				Func<DataRow, object?> selector = r => RowContext.ValueOf(r, key.Column);
				ordered = ordered == null
					? (key.Descending ? rows.OrderByDescending(selector, SortComparer.Instance) : rows.OrderBy(selector, SortComparer.Instance))
					: (key.Descending ? ordered.ThenByDescending(selector, SortComparer.Instance) : ordered.ThenBy(selector, SortComparer.Instance));
			}
			rows = ordered!;
		}

		if (select.CountAll)
		{
			var count = new DataTable(select.Table);
			count.Columns.Add("Expr1000", typeof(int));
			count.Rows.Add(rows.Count());
			return count;
		}

		var columns = select.Columns == null
			? source.Columns.Cast<DataColumn>().ToList()
			: select.Columns.Select(c => RowContext.ResolveColumn(source, c)).ToList();

		if (select.Columns == null && select.Where == null && select.OrderBy.Count == 0 && !select.Distinct)
			return source;

		var result = new DataTable(select.Table);
		foreach (var column in columns) result.Columns.Add(column.ColumnName, column.DataType);
		var seen = select.Distinct ? new HashSet<string>(StringComparer.Ordinal) : null;
		result.BeginLoadData();
		foreach (var row in rows)
		{
			var values = columns.Select(c => row[c]).ToArray();
			if (seen != null && !seen.Add(DistinctKey(values))) continue;
			result.Rows.Add(values);
		}
		result.EndLoadData();
		return result;
	}

	private static string DistinctKey(object?[] values) =>
		string.Join("\u0001", values.Select(v => v is null or DBNull ? "\u0000" : Convert.ToString(v, CultureInfo.InvariantCulture)));

	private async Task<int> UpdateAsync(UpdateStatement update, object?[] args)
	{
		// 條件只有「欄位 = 值」的 AND 且 SET 都是常值時交給套件 (可用索引，歌庫單首更新不必讀整張表)
		if (TryDirectCriteria(update.Where, args, out var criteria) && update.Set.All(s => s.Value is ParameterExpr or LiteralExpr))
		{
			var values = new RowValues();
			foreach (var (column, value) in update.Set) values[column] = value.Evaluate(RowContext.Empty(args), null);
			await using var writer = await OpenWriterAsync().ConfigureAwait(false);
			return await writer.UpdateRowsAsync(update.Table, criteria, values).ConfigureAwait(false);
		}

		var (source, key) = await ReadForWriteAsync(update.Table).ConfigureAwait(false);
		var context = new RowContext(source, args);
		var setColumns = update.Set.Select(s => (Column: RowContext.ResolveColumn(source, s.Column), s.Value)).ToList();
		var updates = new List<RowUpdate>();
		foreach (DataRow row in source.Rows)
		{
			if (update.Where != null && !context.Matches(update.Where, row)) continue;
			var values = new RowValues();
			foreach (var (column, value) in setColumns) values[column.ColumnName] = Coerce(value.Evaluate(context, row), column.DataType);
			updates.Add(new RowUpdate(KeyCriteria(key, row), values));
		}
		if (updates.Count == 0) return 0;
		await using (var writer = await OpenWriterAsync().ConfigureAwait(false))
			await writer.UpdateRowsAsync(update.Table, updates).ConfigureAwait(false);
		return updates.Count;
	}

	private async Task<int> DeleteAsync(DeleteStatement delete, object?[] args)
	{
		if (delete.Where == null || TryDirectCriteria(delete.Where, args, out _))
		{
			var criteria = delete.Where == null ? RowCriteria.All() : DirectCriteria(delete.Where, args);
			await using var writer = await OpenWriterAsync().ConfigureAwait(false);
			return await writer.DeleteRowsAsync(delete.Table, criteria).ConfigureAwait(false);
		}

		var (source, key) = await ReadForWriteAsync(delete.Table).ConfigureAwait(false);
		var context = new RowContext(source, args);
		var targets = source.Rows.Cast<DataRow>().Where(r => context.Matches(delete.Where, r)).Select(r => KeyCriteria(key, r)).ToList();
		if (targets.Count == 0) return 0;
		int deleted = 0;
		await using (var writer = await OpenWriterAsync().ConfigureAwait(false))
		{
			foreach (var target in targets) deleted += await writer.DeleteRowsAsync(delete.Table, target).ConfigureAwait(false);
		}
		return deleted;
	}

	private async Task<int> InsertAsync(InsertStatement insert, object?[] args)
	{
		if (insert.Columns.Count != insert.Values.Count)
			throw new NotSupportedException($"INSERT 的欄位數 ({insert.Columns.Count}) 與值的數量 ({insert.Values.Count}) 不同");
		var context = RowContext.Empty(args);
		var values = new RowValues();
		for (int i = 0; i < insert.Columns.Count; i++) values[insert.Columns[i]] = insert.Values[i].Evaluate(context, null);
		await using var writer = await OpenWriterAsync().ConfigureAwait(false);
		await writer.InsertRowAsync(insert.Table, values).ConfigureAwait(false);
		return 1;
	}

	private async Task<int> CreateTableAsync(CreateTableStatement create)
	{
		await using var writer = await OpenWriterAsync().ConfigureAwait(false);
		var indexes = create.PrimaryKey == null ? Array.Empty<IndexDefinition>() : new[] { create.PrimaryKey };
		await writer.CreateTableAsync(create.Table, create.Columns, indexes).ConfigureAwait(false);
		return 0;
	}

	/// <summary>讀整張表與它的主鍵欄位 (沒有主鍵時用第一個唯一索引)，UPDATE / DELETE 以主鍵逐列指定要改的列。</summary>
	private async Task<(DataTable Rows, IReadOnlyList<string> Key)> ReadForWriteAsync(string table)
	{
		await using var reader = await OpenReaderAsync().ConfigureAwait(false);
		var indexes = await reader.ListIndexesAsync(table).ConfigureAwait(false);
		var key = indexes.FirstOrDefault(i => i.Kind == IndexKind.PrimaryKey) ?? indexes.FirstOrDefault(i => i.EnforcesUniqueness);
		if (key == null || key.Columns.Count == 0)
			throw new NotSupportedException($"資料表 {table} 沒有主鍵或唯一索引，無法以條件更新/刪除");
		var rows = await reader.ReadTableAsync(table).ConfigureAwait(false);
		return (rows, key.Columns.Select(c => c.Name).ToList());
	}

	private static RowCriteria KeyCriteria(IReadOnlyList<string> key, DataRow row)
	{
		var criteria = new RowCriteria();
		foreach (var column in key)
		{
			var value = row[column];
			criteria.Add(value is DBNull ? ColumnPredicate.IsNull(column) : ColumnPredicate.EqualTo(column, value));
		}
		return criteria;
	}

	private static bool TryDirectCriteria(Expr? where, object?[] args, out RowCriteria criteria)
	{
		criteria = null!;
		if (where == null) return false;
		var terms = new List<Expr>();
		Flatten(where, terms);
		var context = RowContext.Empty(args);
		var result = new RowCriteria();
		foreach (var term in terms)
		{
			switch (term)
			{
				case CompareExpr { Op: "=", Left: ColumnExpr column, Right: ParameterExpr or LiteralExpr } compare
					when compare.Right.Evaluate(context, null) is { } value and not DBNull:
					result.Add(ColumnPredicate.EqualTo(column.Name, value));
					break;
				case IsNullExpr { Operand: ColumnExpr column } isNull:
					result.Add(isNull.Negated ? ColumnPredicate.IsNotNull(column.Name) : ColumnPredicate.IsNull(column.Name));
					break;
				default:
					return false;
			}
		}
		criteria = result;
		return true;

		static void Flatten(Expr e, List<Expr> into)
		{
			if (e is AndExpr and) { Flatten(and.Left, into); Flatten(and.Right, into); }
			else into.Add(e);
		}
	}

	private static RowCriteria DirectCriteria(Expr where, object?[] args) =>
		TryDirectCriteria(where, args, out var criteria) ? criteria : throw new InvalidOperationException();

	/// <summary>把運算結果轉成欄位型別 (例如 PlayCount + 1 算出 long，寫回 Long Integer 欄位要 int)。</summary>
	private static object? Coerce(object? value, Type type)
	{
		if (value is null or DBNull) return null;
		if (type.IsInstanceOfType(value)) return value;
		try
		{
			if (type == typeof(DateTime) && value is string text) return ParseDate(text);
			return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
		}
		catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
		{
			return value;
		}
	}

	internal static DateTime ParseDate(string text) =>
		DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var invariant) ? invariant : DateTime.Parse(text, CultureInfo.CurrentCulture);

	// ---------------- 列的運算 ----------------

	private sealed class RowContext
	{
		private readonly DataTable? _table;

		public RowContext(DataTable? table, object?[] args)
		{
			_table = table;
			Args = args;
		}

		public object?[] Args { get; }

		public static RowContext Empty(object?[] args) => new(null, args);

		public bool Matches(Expr where, DataRow row) => where.Evaluate(this, row) is true;

		public object? Column(DataRow? row, string name)
		{
			if (row == null || _table == null) throw new NotSupportedException($"這裡不能引用欄位 {name}");
			return ValueOf(row, ResolveColumn(_table, name).ColumnName);
		}

		public static object? ValueOf(DataRow row, string column) => row[column] is DBNull ? null : row[column];

		public static DataColumn ResolveColumn(DataTable table, string name) =>
			table.Columns[name] ?? throw new ArgumentException($"資料表 {table.TableName} 沒有欄位 {name}");
	}

	/// <summary>ORDER BY 的排序：NULL 最前 (與 Jet 相同)，數字依數值，文字依目前語系且不分大小寫 (近似 Jet 的 General 排序)。</summary>
	private sealed class SortComparer : IComparer<object?>
	{
		public static readonly SortComparer Instance = new();
		private static readonly StringComparer Text = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

		public int Compare(object? x, object? y)
		{
			bool xNull = x is null or DBNull, yNull = y is null or DBNull;
			if (xNull || yNull) return xNull == yNull ? 0 : (xNull ? -1 : 1);
			if (x is string a && y is string b) return Text.Compare(a, b);
			return Values.Compare(x, y) ?? 0;
		}
	}

	private static class Values
	{
		public static bool IsNumeric(object value) => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

		/// <summary>比較兩個值；任一方為 NULL 時回傳 null (SQL 的未知)。</summary>
		public static int? Compare(object? x, object? y)
		{
			if (x is null or DBNull || y is null or DBNull) return null;
			if (IsNumeric(x) && IsNumeric(y))
			{
				if (x is float or double || y is float or double)
					return Convert.ToDouble(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
				return Convert.ToDecimal(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
			}
			if (IsNumeric(x) && y is string ys && decimal.TryParse(ys, NumberStyles.Number, CultureInfo.InvariantCulture, out var yn))
				return Convert.ToDecimal(x, CultureInfo.InvariantCulture).CompareTo(yn);
			if (IsNumeric(y) && x is string xs && decimal.TryParse(xs, NumberStyles.Number, CultureInfo.InvariantCulture, out var xn))
				return xn.CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
			if (x is DateTime || y is DateTime)
				return ToDate(x).CompareTo(ToDate(y));
			if (x is bool xb && y is bool yb) return xb.CompareTo(yb);
			return string.CompareOrdinal(Convert.ToString(x, CultureInfo.InvariantCulture), Convert.ToString(y, CultureInfo.InvariantCulture));
		}

		private static DateTime ToDate(object value) => value is string s ? ParseDate(s) : Convert.ToDateTime(value, CultureInfo.InvariantCulture);

		public static object? Add(object? x, object? y, bool subtract)
		{
			if (x is null or DBNull || y is null or DBNull) return null;
			if (IsNumeric(x) && IsNumeric(y))
			{
				if (x is float or double or decimal || y is float or double or decimal)
				{
					decimal a = Convert.ToDecimal(x, CultureInfo.InvariantCulture), b = Convert.ToDecimal(y, CultureInfo.InvariantCulture);
					return subtract ? a - b : a + b;
				}
				long l = Convert.ToInt64(x, CultureInfo.InvariantCulture), r = Convert.ToInt64(y, CultureInfo.InvariantCulture);
				long sum = subtract ? l - r : l + r;
				return sum is >= int.MinValue and <= int.MaxValue ? (int)sum : sum;
			}
			if (!subtract) return Convert.ToString(x, CultureInfo.InvariantCulture) + Convert.ToString(y, CultureInfo.InvariantCulture);
			throw new NotSupportedException($"無法相減：{x} - {y}");
		}
	}

	// ---------------- 語法樹 ----------------

	private abstract record Statement;
	private sealed record SelectStatement(string Table, bool Distinct, bool CountAll, IReadOnlyList<string>? Columns, Expr? Where, IReadOnlyList<(string Column, bool Descending)> OrderBy) : Statement;
	private sealed record UpdateStatement(string Table, IReadOnlyList<(string Column, Expr Value)> Set, Expr? Where) : Statement;
	private sealed record DeleteStatement(string Table, Expr? Where) : Statement;
	private sealed record InsertStatement(string Table, IReadOnlyList<string> Columns, IReadOnlyList<Expr> Values) : Statement;
	private sealed record CreateTableStatement(string Table, IReadOnlyList<ColumnDefinition> Columns, IndexDefinition? PrimaryKey) : Statement;

	private abstract record Expr
	{
		public abstract object? Evaluate(RowContext context, DataRow? row);
	}

	private sealed record ParameterExpr(int Index) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row)
		{
			if (Index >= context.Args.Length) throw new ArgumentException($"SQL 需要第 {Index + 1} 個參數，只給了 {context.Args.Length} 個");
			return context.Args[Index] is DBNull ? null : context.Args[Index];
		}
	}

	private sealed record LiteralExpr(object? Value) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) => Value;
	}

	private sealed record ColumnExpr(string Name) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) => context.Column(row, Name);
	}

	private sealed record IifExpr(Expr Condition, Expr WhenTrue, Expr WhenFalse) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) =>
			Condition.Evaluate(context, row) is true ? WhenTrue.Evaluate(context, row) : WhenFalse.Evaluate(context, row);
	}

	private sealed record AddExpr(Expr Left, Expr Right, bool Subtract) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) =>
			Values.Add(Left.Evaluate(context, row), Right.Evaluate(context, row), Subtract);
	}

	private sealed record CompareExpr(string Op, Expr Left, Expr Right) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row)
		{
			if (Values.Compare(Left.Evaluate(context, row), Right.Evaluate(context, row)) is not int c) return null;
			return Op switch
			{
				"=" => c == 0,
				"<>" => c != 0,
				"<" => c < 0,
				">" => c > 0,
				"<=" => c <= 0,
				">=" => c >= 0,
				_ => throw new NotSupportedException(Op)
			};
		}
	}

	private sealed record IsNullExpr(Expr Operand, bool Negated) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) => (Operand.Evaluate(context, row) is null) != Negated;
	}

	// AND / OR / NOT 用 SQL 的三值邏輯 (null = 未知)
	private sealed record AndExpr(Expr Left, Expr Right) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row)
		{
			var l = Left.Evaluate(context, row) as bool?;
			if (l == false) return false;
			var r = Right.Evaluate(context, row) as bool?;
			if (r == false) return false;
			return l == true && r == true ? true : null;
		}
	}

	private sealed record OrExpr(Expr Left, Expr Right) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row)
		{
			var l = Left.Evaluate(context, row) as bool?;
			if (l == true) return true;
			var r = Right.Evaluate(context, row) as bool?;
			if (r == true) return true;
			return l == false && r == false ? false : null;
		}
	}

	private sealed record NotExpr(Expr Operand) : Expr
	{
		public override object? Evaluate(RowContext context, DataRow? row) => (Operand.Evaluate(context, row) as bool?) is bool b ? !b : null;
	}

	// ---------------- 剖析 ----------------

	private enum TokenKind { Identifier, Number, String, Parameter, Symbol, End }

	private readonly record struct Token(TokenKind Kind, string Text, object? Value = null);

	private sealed class SqlParser
	{
		private readonly List<Token> _tokens;
		private readonly string _sql;
		private int _pos;
		private int _parameterCount;

		private SqlParser(string sql)
		{
			_sql = sql;
			_tokens = Tokenize(sql);
		}

		public static Statement Parse(string sql)
		{
			var parser = new SqlParser(sql);
			var statement = parser.ParseStatement();
			parser.AcceptSymbol(";");
			if (parser.Peek.Kind != TokenKind.End) throw parser.Unsupported($"多餘的「{parser.Peek.Text}」");
			return statement;
		}

		private Token Peek => _tokens[_pos];

		private Statement ParseStatement()
		{
			if (AcceptKeyword("SELECT")) return ParseSelect();
			if (AcceptKeyword("UPDATE")) return ParseUpdate();
			if (AcceptKeyword("DELETE")) { ExpectKeyword("FROM"); var table = ReadIdentifier(); return new DeleteStatement(table, ParseOptionalWhere()); }
			if (AcceptKeyword("INSERT")) return ParseInsert();
			if (AcceptKeyword("CREATE")) { ExpectKeyword("TABLE"); return ParseCreateTable(); }
			throw Unsupported("只支援 SELECT / UPDATE / DELETE / INSERT / CREATE TABLE");
		}

		private SelectStatement ParseSelect()
		{
			bool distinct = AcceptKeyword("DISTINCT");
			bool countAll = false;
			List<string>? columns = null;
			if (AcceptSymbol("*")) { }
			else if (IsKeyword("COUNT") && _tokens[_pos + 1].Text == "(")
			{
				_pos++;
				ExpectSymbol("("); ExpectSymbol("*"); ExpectSymbol(")");
				countAll = true;
			}
			else
			{
				columns = new List<string> { ReadIdentifier() };
				while (AcceptSymbol(",")) columns.Add(ReadIdentifier());
			}
			ExpectKeyword("FROM");
			string table = ReadIdentifier();
			var where = ParseOptionalWhere();
			var orderBy = new List<(string, bool)>();
			if (AcceptKeyword("ORDER"))
			{
				ExpectKeyword("BY");
				do
				{
					string column = ReadIdentifier();
					bool descending = AcceptKeyword("DESC");
					if (!descending) AcceptKeyword("ASC");
					orderBy.Add((column, descending));
				} while (AcceptSymbol(","));
			}
			return new SelectStatement(table, distinct, countAll, columns, where, orderBy);
		}

		private UpdateStatement ParseUpdate()
		{
			string table = ReadIdentifier();
			ExpectKeyword("SET");
			var set = new List<(string, Expr)>();
			do
			{
				string column = ReadIdentifier();
				ExpectSymbol("=");
				set.Add((column, ParseExpression()));
			} while (AcceptSymbol(","));
			return new UpdateStatement(table, set, ParseOptionalWhere());
		}

		private InsertStatement ParseInsert()
		{
			ExpectKeyword("INTO");
			string table = ReadIdentifier();
			ExpectSymbol("(");
			var columns = new List<string> { ReadIdentifier() };
			while (AcceptSymbol(",")) columns.Add(ReadIdentifier());
			ExpectSymbol(")");
			ExpectKeyword("VALUES");
			ExpectSymbol("(");
			var values = new List<Expr> { ParseExpression() };
			while (AcceptSymbol(",")) values.Add(ParseExpression());
			ExpectSymbol(")");
			return new InsertStatement(table, columns, values);
		}

		private CreateTableStatement ParseCreateTable()
		{
			string table = ReadIdentifier();
			ExpectSymbol("(");
			var columns = new List<ColumnDefinition>();
			IndexDefinition? primaryKey = null;
			do
			{
				if (AcceptKeyword("CONSTRAINT"))
				{
					string name = ReadIdentifier();
					ExpectKeyword("PRIMARY"); ExpectKeyword("KEY");
					ExpectSymbol("(");
					var keyColumns = new List<string> { ReadIdentifier() };
					while (AcceptSymbol(",")) keyColumns.Add(ReadIdentifier());
					ExpectSymbol(")");
					primaryKey = new IndexDefinition(name, keyColumns) { IsPrimaryKey = true };
					continue;
				}

				string column = ReadIdentifier();
				var (type, maxLength) = ParseColumnType();
				bool nullable = true, isKey = false;
				object? defaultValue = null;
				while (true)
				{
					if (AcceptKeyword("NOT")) { ExpectKeyword("NULL"); nullable = false; }
					else if (AcceptKeyword("NULL")) { }
					else if (AcceptKeyword("PRIMARY")) { ExpectKeyword("KEY"); isKey = true; }
					else if (AcceptKeyword("DEFAULT")) defaultValue = ParsePrimary() is LiteralExpr literal ? literal.Value : throw Unsupported("DEFAULT 只接受常值");
					else break;
				}
				// DDL 建的文字欄位要允許空字串 (Jet DDL 的預設)；套件預設與 DAO 相同為不允許
				var definition = new ColumnDefinition(column, type, maxLength) { IsNullable = nullable, AllowZeroLength = type == typeof(string) };
				if (defaultValue != null)
				{
					definition = definition with
					{
						DefaultValue = Convert.ChangeType(defaultValue, type, CultureInfo.InvariantCulture),
						DefaultValueExpression = Convert.ToString(defaultValue, CultureInfo.InvariantCulture)
					};
				}
				columns.Add(definition);
				if (isKey) primaryKey = new IndexDefinition("PrimaryKey", new[] { column }) { IsPrimaryKey = true };
			} while (AcceptSymbol(","));
			ExpectSymbol(")");
			return new CreateTableStatement(table, columns, primaryKey);
		}

		private (Type Type, int MaxLength) ParseColumnType()
		{
			string name = ReadIdentifier().ToUpperInvariant();
			int? length = null;
			if (AcceptSymbol("("))
			{
				var token = Next();
				if (token.Kind != TokenKind.Number) throw Unsupported("型別長度要是數字");
				length = Convert.ToInt32(token.Value, CultureInfo.InvariantCulture);
				ExpectSymbol(")");
			}
			return name switch
			{
				"TEXT" or "VARCHAR" or "CHAR" => (typeof(string), length ?? 255),
				"MEMO" or "LONGTEXT" => (typeof(string), 0), // 長度 0 = Memo
				"INTEGER" or "INT" or "LONG" => (typeof(int), 0),
				"SMALLINT" or "SHORT" => (typeof(short), 0),
				"BYTE" or "TINYINT" => (typeof(byte), 0),
				"DOUBLE" or "FLOAT" => (typeof(double), 0),
				"REAL" or "SINGLE" => (typeof(float), 0),
				"DATETIME" or "DATE" => (typeof(DateTime), 0),
				"BIT" or "YESNO" => (typeof(bool), 0),
				_ => throw Unsupported($"不支援的欄位型別 {name}")
			};
		}

		private Expr? ParseOptionalWhere() => AcceptKeyword("WHERE") ? ParseExpression() : null;

		private Expr ParseExpression() => ParseOr();

		private Expr ParseOr()
		{
			var left = ParseAnd();
			while (AcceptKeyword("OR")) left = new OrExpr(left, ParseAnd());
			return left;
		}

		private Expr ParseAnd()
		{
			var left = ParseNot();
			while (AcceptKeyword("AND")) left = new AndExpr(left, ParseNot());
			return left;
		}

		private Expr ParseNot() => AcceptKeyword("NOT") ? new NotExpr(ParseNot()) : ParsePredicate();

		private Expr ParsePredicate()
		{
			var left = ParseAdditive();
			if (AcceptKeyword("IS"))
			{
				bool negated = AcceptKeyword("NOT");
				ExpectKeyword("NULL");
				return new IsNullExpr(left, negated);
			}
			foreach (var op in new[] { "=", "<>", "<=", ">=", "<", ">" })
			{
				if (AcceptSymbol(op)) return new CompareExpr(op, left, ParseAdditive());
			}
			if (IsKeyword("LIKE") || IsKeyword("IN") || IsKeyword("BETWEEN")) throw Unsupported($"不支援 {Peek.Text}");
			return left;
		}

		private Expr ParseAdditive()
		{
			var left = ParsePrimary();
			while (true)
			{
				if (AcceptSymbol("+")) left = new AddExpr(left, ParsePrimary(), Subtract: false);
				else if (AcceptSymbol("-")) left = new AddExpr(left, ParsePrimary(), Subtract: true);
				else return left;
			}
		}

		private Expr ParsePrimary()
		{
			var token = Peek;
			switch (token.Kind)
			{
				case TokenKind.Parameter:
					_pos++;
					return new ParameterExpr(_parameterCount++);
				case TokenKind.Number:
				case TokenKind.String:
					_pos++;
					return new LiteralExpr(token.Value);
				case TokenKind.Symbol when token.Text == "(":
					_pos++;
					var inner = ParseExpression();
					ExpectSymbol(")");
					return inner;
				case TokenKind.Symbol when token.Text == "-" && _tokens[_pos + 1].Kind == TokenKind.Number:
					_pos++;
					var number = Next();
					return new LiteralExpr(number.Value switch { int i => -i, long l => -l, decimal d => -d, _ => throw Unsupported("負數") });
				case TokenKind.Identifier:
					if (AcceptKeyword("NULL")) return new LiteralExpr(null);
					if (IsKeyword("IIF") && _tokens[_pos + 1].Text == "(")
					{
						_pos += 2;
						var condition = ParseExpression(); ExpectSymbol(",");
						var whenTrue = ParseExpression(); ExpectSymbol(",");
						var whenFalse = ParseExpression(); ExpectSymbol(")");
						return new IifExpr(condition, whenTrue, whenFalse);
					}
					if (_tokens[_pos + 1].Text == "(") throw Unsupported($"不支援函式 {token.Text}");
					_pos++;
					return new ColumnExpr(token.Text);
				default:
					throw Unsupported($"這裡不能是「{token.Text}」");
			}
		}

		private Token Next() => _tokens[_pos++];

		private bool IsKeyword(string keyword) => Peek.Kind == TokenKind.Identifier && string.Equals(Peek.Text, keyword, StringComparison.OrdinalIgnoreCase);

		private bool AcceptKeyword(string keyword)
		{
			if (!IsKeyword(keyword)) return false;
			_pos++;
			return true;
		}

		private void ExpectKeyword(string keyword)
		{
			if (!AcceptKeyword(keyword)) throw Unsupported($"這裡應該是 {keyword}，卻是「{Peek.Text}」");
		}

		private bool AcceptSymbol(string symbol)
		{
			if (Peek.Kind != TokenKind.Symbol || Peek.Text != symbol) return false;
			_pos++;
			return true;
		}

		private void ExpectSymbol(string symbol)
		{
			if (!AcceptSymbol(symbol)) throw Unsupported($"這裡應該是「{symbol}」，卻是「{Peek.Text}」");
		}

		private string ReadIdentifier()
		{
			var token = Next();
			if (token.Kind != TokenKind.Identifier) throw Unsupported($"這裡應該是名稱，卻是「{token.Text}」");
			return token.Value as string ?? token.Text;
		}

		private NotSupportedException Unsupported(string reason) => new($"Access 歌庫不支援這個 SQL ({reason})：{_sql.Trim()}");

		private static List<Token> Tokenize(string sql)
		{
			var tokens = new List<Token>();
			int i = 0;
			while (i < sql.Length)
			{
				char c = sql[i];
				if (char.IsWhiteSpace(c)) { i++; continue; }
				if (char.IsLetter(c) || c == '_')
				{
					int start = i;
					while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_')) i++;
					tokens.Add(new Token(TokenKind.Identifier, sql.Substring(start, i - start)));
					continue;
				}
				if (c == '[')
				{
					int end = sql.IndexOf(']', i + 1);
					if (end < 0) throw new NotSupportedException($"缺少「]」：{sql}");
					tokens.Add(new Token(TokenKind.Identifier, sql.Substring(i, end - i + 1), sql.Substring(i + 1, end - i - 1)));
					i = end + 1;
					continue;
				}
				if (char.IsDigit(c))
				{
					int start = i;
					while (i < sql.Length && char.IsDigit(sql[i])) i++;
					bool isDecimal = i < sql.Length && sql[i] == '.';
					if (isDecimal) { i++; while (i < sql.Length && char.IsDigit(sql[i])) i++; }
					string text = sql.Substring(start, i - start);
					object value = isDecimal
						? decimal.Parse(text, CultureInfo.InvariantCulture)
						: long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l <= int.MaxValue ? (int)l : (object)decimal.Parse(text, CultureInfo.InvariantCulture);
					tokens.Add(new Token(TokenKind.Number, text, value));
					continue;
				}
				if (c == '\'')
				{
					var text = new StringBuilder();
					i++;
					while (true)
					{
						if (i >= sql.Length) throw new NotSupportedException($"字串少了結尾的「'」：{sql}");
						if (sql[i] == '\'')
						{
							if (i + 1 < sql.Length && sql[i + 1] == '\'') { text.Append('\''); i += 2; continue; }
							i++;
							break;
						}
						text.Append(sql[i++]);
					}
					tokens.Add(new Token(TokenKind.String, "'" + text + "'", text.ToString()));
					continue;
				}
				if (c == '?') { tokens.Add(new Token(TokenKind.Parameter, "?")); i++; continue; }
				string two = i + 1 < sql.Length ? sql.Substring(i, 2) : "";
				if (two is "<>" or "<=" or ">=") { tokens.Add(new Token(TokenKind.Symbol, two)); i += 2; continue; }
				if ("(),*=<>+-;".IndexOf(c) >= 0) { tokens.Add(new Token(TokenKind.Symbol, c.ToString())); i++; continue; }
				throw new NotSupportedException($"Access 歌庫不支援 SQL 中的「{c}」：{sql}");
			}
			tokens.Add(new Token(TokenKind.End, "(結尾)"));
			tokens.Add(new Token(TokenKind.End, "(結尾)"));
			return tokens;
		}
	}

	/// <summary>只讀、可 seek 的包裝；讓 reader 把它當一般 Stream (見 <see cref="OpenReaderAsync"/>)。</summary>
	private sealed class ReadOnlyStreamWrapper : Stream
	{
		private readonly FileStream _inner;

		public ReadOnlyStreamWrapper(FileStream inner) => _inner = inner;

		public override bool CanRead => true;
		public override bool CanSeek => true;
		public override bool CanWrite => false;
		public override long Length => _inner.Length;
		public override long Position { get => _inner.Position; set => _inner.Position = value; }
		public override void Flush() { }
		public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
		public override int Read(Span<byte> buffer) => _inner.Read(buffer);
		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _inner.ReadAsync(buffer, offset, count, cancellationToken);
		public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
		public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		protected override void Dispose(bool disposing)
		{
			if (disposing) _inner.Dispose();
			base.Dispose(disposing);
		}

		public override async ValueTask DisposeAsync()
		{
			await _inner.DisposeAsync().ConfigureAwait(false);
			await base.DisposeAsync().ConfigureAwait(false);
		}
	}
}

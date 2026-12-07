using System.Data;
using JetDatabaseWriter;
using JetDatabaseWriter.Enums;
using Xunit;

namespace UltimateKtv.Tests
{
    /// <summary>
    /// AccessDatabase 直譯的 SQL 子集：用套件在暫存資料夾建一個空白 Jet4 mdb，跑主程式實際使用的 SQL (與 SQLite 共用的字串)。
    /// </summary>
    public sealed class AccessDatabaseTests : IDisposable
    {
        private readonly string _dir;
        private readonly AccessDatabase _db;

        public AccessDatabaseTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "UltimateKtvAccessTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            string path = Path.Combine(_dir, "test.mdb");
            Task.Run(async () =>
            {
                await using var writer = await AccessWriter.CreateDatabaseAsync(path, DatabaseFormat.Jet4Mdb);
            }).GetAwaiter().GetResult();
            _db = new AccessDatabase(path);

            _db.Execute("CREATE TABLE ktv_Song (Song_Id TEXT(8) PRIMARY KEY, Song_SongName TEXT(80), Song_PlayCount INTEGER, Song_Volume BYTE, Song_Track BYTE)");
            _db.Execute("CREATE TABLE ktv_User (User_Id TEXT(12) PRIMARY KEY, User_Name TEXT(255))");
            _db.Execute("CREATE TABLE ktv_Favorite (User_Id TEXT(12), Song_Id TEXT(8), CONSTRAINT PK_Favorite PRIMARY KEY (User_Id, Song_Id))");
            // 與 SongDatas.CheckAndCreateYoutubeTable 相同
            _db.Execute(@"
                CREATE TABLE YoutubeSongList (
                    Id TEXT(5) PRIMARY KEY,
                    Name TEXT(255),
                    CreatDate DATETIME,
                    Url MEMO,
                    Singer TEXT(50),
                    Lang TEXT(16),
                    PlayCount INTEGER,
                    Length INTEGER,
                    FileName TEXT(255),
                    FileSize INTEGER,
                    Track INTEGER DEFAULT 3,
                    Volume INTEGER,
                    WordCount INTEGER
                )");
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
        }

        private object? Scalar(string sql, params object?[] args) => _db.Query(sql, args).Rows[0][0];

        private void InsertYoutube(string id, string url, object? playCount = null, object? length = null) =>
            _db.Execute(@"INSERT INTO YoutubeSongList
                (Id, Name, CreatDate, Url, Singer, Lang, PlayCount, Length, FileName, FileSize, Track, Volume, WordCount)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
                id, "歌名 " + id, "2026-12-07 10:11:12", url, "", "", playCount, length, id + ".mp4", 1, 3, 30, 0);

        [Fact]
        public void TableList_And_TextLength()
        {
            Assert.Equal(new[] { "ktv_Favorite", "ktv_Song", "ktv_User", "YoutubeSongList" }, _db.GetTableList().OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
            Assert.Equal(255, _db.GetTextColumnLength("YoutubeSongList", "Name"));
            Assert.Equal(12, _db.GetTextColumnLength("ktv_User", "user_id"));
            Assert.Null(_db.GetTextColumnLength("YoutubeSongList", "Url")); // Memo
            Assert.Null(_db.GetTextColumnLength("YoutubeSongList", "Nope"));
        }

        [Fact]
        public void Insert_ThenSelect_KeepsTypesAndEmptyStrings()
        {
            InsertYoutube("Y0001", "aaaaaaaaaaa", 0, 0);
            var row = _db.Query("SELECT * FROM YoutubeSongList WHERE Id = ?", "Y0001").Rows.Cast<DataRow>().Single();
            Assert.Equal("歌名 Y0001", row["Name"]);
            Assert.Equal(new DateTime(2026, 12, 7, 10, 11, 12), row["CreatDate"]);
            Assert.Equal("", row["Singer"]);
            Assert.Equal(3, row["Track"]);
            Assert.IsType<int>(row["PlayCount"]);
        }

        [Fact]
        public void Select_WhereOne_EqualsZero_ReturnsSchemaOnly()
        {
            InsertYoutube("Y0001", "aaaaaaaaaaa");
            var schema = _db.Query("SELECT * FROM YoutubeSongList WHERE 1=0");
            Assert.Empty(schema.Rows);
            Assert.Equal(typeof(DateTime), schema.Columns["CreatDate"]!.DataType);
        }

        [Fact]
        public void Select_OrderBy_MultipleKeys_Descending()
        {
            InsertYoutube("Y0001", "a1", 5);
            InsertYoutube("Y0002", "a2", 9);
            InsertYoutube("Y0003", "a3", 5);
            _db.Execute("UPDATE YoutubeSongList SET CreatDate = ? WHERE Id = ?", "2027-01-01 00:00:00", "Y0003");
            var ids = _db.Query("SELECT * FROM YoutubeSongList ORDER BY PlayCount DESC, CreatDate DESC").Rows.Cast<DataRow>().Select(r => (string)r["Id"]);
            Assert.Equal(new[] { "Y0002", "Y0003", "Y0001" }, ids);
        }

        [Fact]
        public void Count_And_Distinct()
        {
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S1");
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S2");
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "12/07 10:00", "S1");
            Assert.Equal(2, Convert.ToInt32(Scalar("SELECT COUNT(*) FROM ktv_Favorite WHERE User_Id = ? AND Song_Id <> ?", "####", "S3")));
            Assert.Equal(0, Convert.ToInt32(Scalar("SELECT COUNT(*) FROM ktv_Favorite WHERE User_Id = ?", "nobody")));
            var users = _db.Query("SELECT DISTINCT User_Id FROM ktv_Favorite ORDER BY User_Id").Rows.Cast<DataRow>().Select(r => (string)r[0]);
            Assert.Equal(new[] { "####", "12/07 10:00" }, users);
        }

        [Fact]
        public void Update_ByPrimaryKey()
        {
            _db.Execute("INSERT INTO ktv_Song (Song_Id, Song_SongName, Song_PlayCount, Song_Volume, Song_Track) VALUES (?, ?, ?, ?, ?)", "00001", "歌", 3, 60, 1);
            Assert.Equal(1, _db.Execute("UPDATE ktv_Song SET Song_PlayCount = ? WHERE Song_Id = ?", 4, "00001"));
            Assert.Equal(1, _db.Execute("UPDATE ktv_Song SET Song_Volume = ? WHERE Song_Id = ?", 75, "00001"));
            Assert.Equal(0, _db.Execute("UPDATE ktv_Song SET Song_Track = ? WHERE Song_Id = ?", 2, "missing"));
            var row = _db.Query("SELECT Song_PlayCount, Song_Volume FROM ktv_Song WHERE Song_Id = ?", "00001").Rows[0];
            Assert.Equal(4, row["Song_PlayCount"]);
            Assert.Equal((byte)75, row["Song_Volume"]);
        }

        [Fact]
        public void Update_IifPlusOne_WithOr_TouchesEachRowOnce()
        {
            InsertYoutube("Y0001", "Y0001");   // Id 與 Url 都符合的列只能加一次
            InsertYoutube("Y0002", "bbbbbbbbbbb", 7);
            InsertYoutube("Y0003", "ccccccccccc", 1);
            const string sql = "UPDATE YoutubeSongList SET PlayCount = IIF(PlayCount IS NULL, 0, PlayCount) + 1 WHERE Id = ? OR Url = ?";
            Assert.Equal(1, _db.Execute(sql, "Y0001", "Y0001"));
            Assert.Equal(1, _db.Execute(sql, "bbbbbbbbbbb", "bbbbbbbbbbb"));
            Assert.Equal(1, Scalar("SELECT PlayCount FROM YoutubeSongList WHERE Id = ?", "Y0001"));
            Assert.Equal(8, Scalar("SELECT PlayCount FROM YoutubeSongList WHERE Id = ?", "Y0002"));
            Assert.Equal(1, Scalar("SELECT PlayCount FROM YoutubeSongList WHERE Id = ?", "Y0003"));
        }

        [Fact]
        public void Update_WithNullOrEmptyGuard()
        {
            InsertYoutube("Y0001", "", null, null);
            InsertYoutube("Y0002", "bbbbbbbbbbb", null, 200);
            Assert.Equal(1, _db.Execute("UPDATE YoutubeSongList SET Url = ? WHERE Id = ? AND (Url IS NULL OR Url = '')", "aaaaaaaaaaa", "Y0001"));
            Assert.Equal(0, _db.Execute("UPDATE YoutubeSongList SET Url = ? WHERE Id = ? AND (Url IS NULL OR Url = '')", "zzzzzzzzzzz", "Y0002"));
            const string length = "UPDATE YoutubeSongList SET Length = ? WHERE (Id = ? OR Url = ?) AND (Length IS NULL OR Length = 0)";
            Assert.Equal(1, _db.Execute(length, 180, "Y0001", "Y0001"));
            Assert.Equal(0, _db.Execute(length, 999, "bbbbbbbbbbb", "bbbbbbbbbbb"));
            Assert.Equal(1, _db.Execute("UPDATE YoutubeSongList SET Lang = '' WHERE Id = ?", "Y0002"));
            Assert.Equal("aaaaaaaaaaa", Scalar("SELECT Url FROM YoutubeSongList WHERE Id = ?", "Y0001"));
            Assert.Equal(180, Scalar("SELECT Length FROM YoutubeSongList WHERE Id = ?", "Y0001"));
            Assert.Equal(200, Scalar("SELECT Length FROM YoutubeSongList WHERE Url = ?", "bbbbbbbbbbb"));
        }

        [Fact]
        public void Compare_IsCaseSensitive_LikeSQLite()
        {
            InsertYoutube("Y0001", "AbCdEfGhIjK");
            Assert.Empty(_db.Query("SELECT Id FROM YoutubeSongList WHERE Url = ?", "abcdefghijk").Rows);
            Assert.Single(_db.Query("SELECT Id FROM YoutubeSongList WHERE Url = ?", "AbCdEfGhIjK").Rows);
        }

        [Fact]
        public void Delete_ByColumn_ByKeyPair_AndAll()
        {
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S1");
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S2");
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "me", "S1");
            Assert.Equal(2, _db.Execute("DELETE FROM ktv_Favorite WHERE User_Id = ?", "####"));
            Assert.Equal(1, Convert.ToInt32(Scalar("SELECT COUNT(*) FROM ktv_Favorite")));

            InsertYoutube("Y0001", "aaaaaaaaaaa");
            InsertYoutube("Y0002", "bbbbbbbbbbb");
            Assert.Equal(0, _db.Execute("DELETE FROM YoutubeSongList WHERE Id = ? AND Url = ?", "Y0001", "bbbbbbbbbbb"));
            Assert.Equal(1, _db.Execute("DELETE FROM YoutubeSongList WHERE Id = ? AND Url = ?", "Y0001", "aaaaaaaaaaa"));
            Assert.Equal(1, _db.Execute("DELETE FROM YoutubeSongList"));
            Assert.Empty(_db.Query("SELECT Id FROM YoutubeSongList").Rows);
        }

        [Fact]
        public void Delete_WithOr_UsesPrimaryKeyPerRow()
        {
            _db.Execute("INSERT INTO ktv_User (User_Id, User_Name) VALUES (?, ?)", "a", "A");
            _db.Execute("INSERT INTO ktv_User (User_Id, User_Name) VALUES (?, ?)", "b", "B");
            _db.Execute("INSERT INTO ktv_User (User_Id, User_Name) VALUES (?, ?)", "c", "C");
            Assert.Equal(2, _db.Execute("DELETE FROM ktv_User WHERE User_Id = ? OR User_Name = ?", "a", "C"));
            Assert.Equal("b", Scalar("SELECT User_Id FROM ktv_User"));
        }

        [Fact]
        public void CreateTable_CompositePrimaryKey_RejectsDuplicates()
        {
            // 與 SongLibrary.EnsureYoutubeFavoriteTable 相同
            _db.Execute(@"CREATE TABLE YoutubeFavorite (
                User_Id TEXT(50),
                VideoId TEXT(16),
                Name TEXT(255),
                Length INTEGER,
                CreatDate DATETIME,
                CONSTRAINT PK_YoutubeFavorite PRIMARY KEY (User_Id, VideoId)
            )");
            const string insert = "INSERT INTO YoutubeFavorite (User_Id, VideoId, Name, Length, CreatDate) VALUES (?, ?, ?, ?, ?)";
            _db.Execute(insert, "u", "v1", "歌", 120, "2026-12-07 10:00:00");
            _db.Execute(insert, "u", "v2", "歌2", 0, "2026-12-07 09:00:00");
            Assert.ThrowsAny<Exception>(() => _db.Execute(insert, "u", "v1", "重複", 1, "2026-12-07 11:00:00"));
            var videos = _db.Query("SELECT User_Id, VideoId, Name, Length, CreatDate FROM YoutubeFavorite ORDER BY CreatDate, VideoId")
                .Rows.Cast<DataRow>().Select(r => (string)r["VideoId"]);
            Assert.Equal(new[] { "v2", "v1" }, videos);
        }

        [Fact]
        public void SetTextColumnLength_RebuildsTable_KeepingRowsOrderAndKeys()
        {
            _db.Execute("CREATE TABLE OldYoutube (Id TEXT(5) PRIMARY KEY, Name TEXT(50), Url MEMO, Singer TEXT(50), PlayCount INTEGER, CreatDate DATETIME)");
            _db.Execute("INSERT INTO OldYoutube (Id, Name, Url, Singer, PlayCount, CreatDate) VALUES (?, ?, ?, ?, ?, ?)", "Y0001", "歌名", "aaaaaaaaaaa", "", 3, "2026-12-07 10:11:12");
            _db.Execute("INSERT INTO OldYoutube (Id, Name, Url, Singer, PlayCount, CreatDate) VALUES (?, ?, ?, ?, ?, ?)", "Y0002", null, null, null, null, null);
            var before = _db.Query("SELECT * FROM OldYoutube ORDER BY Id");

            Assert.True(_db.SetTextColumnLength("OldYoutube", "Name", 255));
            Assert.False(_db.SetTextColumnLength("OldYoutube", "name", 255)); // 已是 255 不動

            Assert.Equal(255, _db.GetTextColumnLength("OldYoutube", "Name"));
            Assert.Equal(50, _db.GetTextColumnLength("OldYoutube", "Singer"));
            Assert.Null(_db.GetTextColumnLength("OldYoutube", "Url"));
            var after = _db.Query("SELECT * FROM OldYoutube ORDER BY Id");
            Assert.Equal(before.Columns.Cast<DataColumn>().Select(c => (c.ColumnName, c.DataType)), after.Columns.Cast<DataColumn>().Select(c => (c.ColumnName, c.DataType)));
            Assert.Equal(before.Rows.Cast<DataRow>().Select(r => r.ItemArray), after.Rows.Cast<DataRow>().Select(r => r.ItemArray));
            Assert.DoesNotContain(_db.GetTableList(), t => t.Contains("Rebuild"));

            // 加寬後可寫入長歌名、空字串，主鍵仍擋重複
            _db.Execute("INSERT INTO OldYoutube (Id, Name, Singer) VALUES (?, ?, ?)", "Y0003", new string('長', 200), "");
            Assert.ThrowsAny<Exception>(() => _db.Execute("INSERT INTO OldYoutube (Id, Name) VALUES (?, ?)", "Y0001", "重複"));
        }

        [Fact]
        public void SetTextColumnLength_CompositeKeyColumn_ShrinksWhenDataFits()
        {
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "12/07 10:00", "S1");
            _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S1");
            Assert.True(_db.SetTextColumnLength("ktv_Favorite", "User_Id", 30));
            Assert.True(_db.SetTextColumnLength("ktv_Favorite", "User_Id", 11));
            Assert.Equal(11, _db.GetTextColumnLength("ktv_Favorite", "User_Id"));
            Assert.Equal(2, Convert.ToInt32(Scalar("SELECT COUNT(*) FROM ktv_Favorite")));
            Assert.ThrowsAny<Exception>(() => _db.Execute("INSERT INTO ktv_Favorite (User_Id, Song_Id) VALUES (?, ?)", "####", "S1"));
            Assert.Equal(1, _db.Execute("DELETE FROM ktv_Favorite WHERE User_Id = ?", "####"));
        }

        [Fact]
        public void SetTextColumnLength_RefusesTruncation()
        {
            _db.Execute("INSERT INTO ktv_User (User_Id, User_Name) VALUES (?, ?)", "12/07 10:00", "12/07 10:00");
            Assert.Throws<InvalidOperationException>(() => _db.SetTextColumnLength("ktv_User", "User_Id", 5));
            Assert.Equal(12, _db.GetTextColumnLength("ktv_User", "User_Id"));
            Assert.Equal("12/07 10:00", Scalar("SELECT User_Id FROM ktv_User"));
            Assert.Throws<NotSupportedException>(() => _db.SetTextColumnLength("YoutubeSongList", "Url", 100)); // Memo
        }

        [Theory]
        [InlineData("UPDATE YoutubeSongList SET CreatDate = REPLACE(CreatDate, '/', '-') WHERE CreatDate LIKE '____/__/__ __:__:__'")]
        [InlineData("SELECT Id FROM YoutubeSongList WHERE Url LIKE 'a%'")]
        [InlineData("DROP TABLE YoutubeSongList")]
        [InlineData("SELECT a.Id FROM YoutubeSongList a JOIN ktv_Song b ON a.Id = b.Song_Id")]
        public void UnsupportedSql_Throws(string sql)
        {
            Assert.Throws<NotSupportedException>(() =>
            {
                if (sql.StartsWith("SELECT")) _db.Query(sql);
                else _db.Execute(sql);
            });
        }

        [Fact]
        public void UnknownColumn_Throws()
        {
            Assert.Throws<ArgumentException>(() => _db.Query("SELECT Nope FROM YoutubeSongList"));
            Assert.Throws<ArgumentException>(() => _db.Query("SELECT * FROM YoutubeSongList ORDER BY Nope"));
        }
    }
}

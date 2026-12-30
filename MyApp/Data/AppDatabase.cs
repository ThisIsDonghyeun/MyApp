using Microsoft.Data.Sqlite;
using MyApp.Core;

namespace MyApp.Data
{
    // SQLite DB 파일 하나를 다룬다. (테이블 생성 + SQL 실행 도우미)
    // ※ 모든 DB 작업은 WorkThread 에서 실행된다.
    public class AppDatabase
    {
        public string ConnectionString { get; }

        public AppDatabase(string dbFile)
        {
            ConnectionString = new SqliteConnectionStringBuilder { DataSource = dbFile }.ToString();
        }

        public void Initialize()
        {
            Execute(@"
                CREATE TABLE IF NOT EXISTS Topics (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    GroupName TEXT    NOT NULL,
                    Name      TEXT    NOT NULL,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    UNIQUE (GroupName, Name)
                );

                CREATE TABLE IF NOT EXISTS Entries (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    TopicId     INTEGER NOT NULL,
                    Title       TEXT    NOT NULL,
                    Content     TEXT    NOT NULL DEFAULT '',
                    ImagePath   TEXT,
                    Description TEXT    NOT NULL DEFAULT '',
                    CreatedAt   TEXT    NOT NULL,
                    UpdatedAt   TEXT    NOT NULL
                );

                CREATE TABLE IF NOT EXISTS DashboardWidgets (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    TopicId   INTEGER NOT NULL UNIQUE,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    IsWide    INTEGER NOT NULL DEFAULT 0,
                    Kind      TEXT    NOT NULL DEFAULT 'Topic'
                );");

            // 이전 버전 DB 에는 Kind 칼럼이 없으므로 추가 (기존 위젯은 모두 'Topic')
            if (!HasColumn("DashboardWidgets", "Kind"))
                Execute("ALTER TABLE DashboardWidgets ADD COLUMN Kind TEXT NOT NULL DEFAULT 'Topic'");

            if (Scalar("SELECT COUNT(*) FROM Topics") == 0)
                SeedDefaults();

            // 메뉴 그룹 (이름 변경 가능). 이전 버전 DB 는 여기서 기본 그룹으로 채운다
            Execute(@"
                CREATE TABLE IF NOT EXISTS MenuGroups (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name      TEXT    NOT NULL UNIQUE,
                    Icon      TEXT    NOT NULL DEFAULT '',
                    SortOrder INTEGER NOT NULL DEFAULT 0
                );");
            if (Scalar("SELECT COUNT(*) FROM MenuGroups") == 0)
                SeedGroups();

            // 용어 사전 (공부 기록과 별개). 같은 용어는 대소문자 무시하고 하나만
            Execute(@"
                CREATE TABLE IF NOT EXISTS Glossary (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    Term      TEXT    NOT NULL UNIQUE COLLATE NOCASE,
                    Meaning   TEXT    NOT NULL DEFAULT '',
                    CreatedAt TEXT    NOT NULL,
                    UpdatedAt TEXT    NOT NULL,
                    Category  TEXT    NOT NULL DEFAULT ''
                );");

            // 0.1.8 DB 에는 카테고리 칼럼이 없으므로 추가 (기존 용어는 '' = 미분류)
            if (!HasColumn("Glossary", "Category"))
                Execute("ALTER TABLE Glossary ADD COLUMN Category TEXT NOT NULL DEFAULT ''");

            // 0.2.8: 형광펜 · 글자색 서식 (Core/RichNoteFormat 의 JSON). '' = 서식 없음 → Content 글자 그대로 보여 줌
            if (!HasColumn("Entries", "RichContent"))
                Execute("ALTER TABLE Entries ADD COLUMN RichContent TEXT NOT NULL DEFAULT ''");
        }

        // DB 를 처음 만들었을 때 기본 항목과 위젯을 넣어 둔다
        private void SeedDefaults()
        {
            foreach (string groupName in MenuCatalog.StudyGroups)
            {
                string[] names = groupName == "WPF" ? MenuCatalog.DefaultWpfTopics : new[] { MenuCatalog.DefaultTopicName };
                for (int i = 0; i < names.Length; i++)
                {
                    Execute("INSERT INTO Topics (GroupName, Name, SortOrder) VALUES (@g, @n, @o)",
                        ("@g", groupName), ("@n", names[i]), ("@o", i));
                }
            }

            // WPF 그룹 앞쪽 3개 항목을 기본 위젯으로
            Execute(@"
                INSERT INTO DashboardWidgets (TopicId, SortOrder, IsWide)
                SELECT Id, SortOrder, CASE WHEN SortOrder = 0 THEN 1 ELSE 0 END
                FROM Topics WHERE GroupName = 'WPF' AND SortOrder < 3");
        }

        private bool HasColumn(string table, string column)
        {
            return Query($"PRAGMA table_info({table})", r => r.GetString(1)).Contains(column);
        }

        private void SeedGroups()
        {
            var names = new List<string>(MenuCatalog.StudyGroups);
            // 혹시 Topics 에만 있는 그룹 이름도 함께
            names.AddRange(Query("SELECT DISTINCT GroupName FROM Topics", r => r.GetString(0)).Where(n => !names.Contains(n)));

            for (int i = 0; i < names.Count; i++)
            {
                Execute("INSERT OR IGNORE INTO MenuGroups (Name, Icon, SortOrder) VALUES (@n, @i, @o)",
                    ("@n", names[i]), ("@i", MenuCatalog.GroupIcons.GetValueOrDefault(names[i], string.Empty)), ("@o", i));
            }
        }

        // ── SQL 실행 도우미 ──────────────────────────────────────────
        //  사용 예) Execute("DELETE FROM Entries WHERE Id = @id", ("@id", 3));

        public SqliteConnection Open()
        {
            var connection = new SqliteConnection(ConnectionString);
            connection.Open();
            return connection;
        }

        public int Execute(string sql, params (string Name, object? Value)[] args)
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = CreateCommand(connection, sql, args);
            return command.ExecuteNonQuery();
        }

        public long Scalar(string sql, params (string Name, object? Value)[] args)
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = CreateCommand(connection, sql, args);
            object? value = command.ExecuteScalar();
            return value == null || value is DBNull ? 0 : Convert.ToInt64(value);
        }

        public List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object? Value)[] args)
        {
            var rows = new List<T>();
            using SqliteConnection connection = Open();
            using SqliteCommand command = CreateCommand(connection, sql, args);
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
                rows.Add(map(reader));
            return rows;
        }

        private static SqliteCommand CreateCommand(SqliteConnection connection, string sql, (string Name, object? Value)[] args)
        {
            SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            foreach ((string name, object? value) in args)
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            return command;
        }
    }
}

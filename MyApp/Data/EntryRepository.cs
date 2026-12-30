using Microsoft.Data.Sqlite;
using MyApp.Models;
using System.Globalization;

namespace MyApp.Data
{
    // Entries 테이블 (공부 기록)
    public class EntryRepository
    {
        private const string SelectSql = @"
            SELECT e.Id, e.TopicId, t.Name, t.GroupName, e.Title, e.Content, e.ImagePath, e.Description, e.CreatedAt, e.UpdatedAt, e.RichContent
            FROM Entries e
            JOIN Topics t ON t.Id = e.TopicId";

        public AppDatabase Db { get; }

        public EntryRepository(AppDatabase db)
        {
            Db = db;
        }

        public List<EntryModel> GetAll()
        {
            return Db.Query(SelectSql + " ORDER BY e.CreatedAt DESC", Read);
        }

        public List<EntryModel> GetByTopic(long topicId)
        {
            return Db.Query(SelectSql + " WHERE e.TopicId = @t ORDER BY e.CreatedAt DESC", Read, ("@t", topicId));
        }

        public List<EntryModel> GetRecentByTopic(long topicId, int count)
        {
            return Db.Query(SelectSql + " WHERE e.TopicId = @t ORDER BY e.CreatedAt DESC LIMIT @n", Read,
                ("@t", topicId), ("@n", count));
        }

        // 제목/내용/설명/항목 이름/저장 날짜(예: 2026-11-10)에 글자가 들어간 기록
        public List<EntryModel> Search(string text)
        {
            return Db.Query(SelectSql + @"
                WHERE e.Title LIKE @q OR e.Content LIKE @q OR e.Description LIKE @q OR t.Name LIKE @q OR e.CreatedAt LIKE @q
                ORDER BY e.CreatedAt DESC", Read, ("@q", $"%{text}%"));
        }

        public long CountSince(DateTime from)
        {
            return Db.Scalar("SELECT COUNT(*) FROM Entries WHERE CreatedAt >= @from", ("@from", ToText(from)));
        }

        // Id 가 0 이면 새로 추가, 아니면 수정
        public void Save(EntryModel entry)
        {
            entry.UpdatedAt = DateTime.Now;

            if (entry.Id == 0)
            {
                entry.CreatedAt = entry.UpdatedAt;
                entry.Id = Db.Scalar(@"
                    INSERT INTO Entries (TopicId, Title, Content, ImagePath, Description, CreatedAt, UpdatedAt, RichContent)
                    VALUES (@topic, @title, @content, @image, @desc, @created, @updated, @rich);
                    SELECT last_insert_rowid();",
                    ("@topic", entry.TopicId), ("@title", entry.Title), ("@content", entry.Content), ("@rich", entry.RichContent),
                    ("@image", entry.ImagePath), ("@desc", entry.Description),
                    ("@created", ToText(entry.CreatedAt)), ("@updated", ToText(entry.UpdatedAt)));
            }
            else
            {
                Db.Execute(@"
                    UPDATE Entries
                    SET TopicId = @topic, Title = @title, Content = @content, ImagePath = @image,
                        Description = @desc, UpdatedAt = @updated, RichContent = @rich
                    WHERE Id = @id",
                    ("@id", entry.Id), ("@topic", entry.TopicId), ("@title", entry.Title), ("@content", entry.Content), ("@rich", entry.RichContent),
                    ("@image", entry.ImagePath), ("@desc", entry.Description), ("@updated", ToText(entry.UpdatedAt)));
            }
        }

        // 읽기 화면에서 형광펜 · 글자색만 칠했을 때 (글자는 그대로라 수정 일시는 바꾸지 않음)
        public void SaveMarks(long id, string richContent)
        {
            Db.Execute("UPDATE Entries SET RichContent = @rich WHERE Id = @id", ("@rich", richContent), ("@id", id));
        }

        // 다른 항목(카테고리)으로 옮기기
        public void Move(long id, long topicId)
        {
            Db.Execute("UPDATE Entries SET TopicId = @t, UpdatedAt = @u WHERE Id = @id",
                ("@t", topicId), ("@u", ToText(DateTime.Now)), ("@id", id));
        }

        public void Delete(long id)
        {
            Db.Execute("DELETE FROM Entries WHERE Id = @id", ("@id", id));
        }

        private static EntryModel Read(SqliteDataReader r)
        {
            return new EntryModel
            {
                Id = r.GetInt64(0),
                TopicId = r.GetInt64(1),
                TopicName = r.GetString(2),
                GroupName = r.GetString(3),
                Title = r.GetString(4),
                Content = r.GetString(5),
                ImagePath = r.IsDBNull(6) ? null : r.GetString(6),
                Description = r.GetString(7),
                CreatedAt = FromText(r.GetString(8)),
                UpdatedAt = FromText(r.GetString(9)),
                RichContent = r.GetString(10),
            };
        }

        // 날짜는 "2026-11-10T14:30:00" 형태 글자로 저장 (정렬/비교가 그대로 된다)
        private static string ToText(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        private static DateTime FromText(string text) => DateTime.Parse(text, CultureInfo.InvariantCulture);
    }
}

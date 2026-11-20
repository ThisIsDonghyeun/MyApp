using Microsoft.Data.Sqlite;
using MyApp.Models;

namespace MyApp.Data
{
    // Topics 테이블 (공부 항목)
    public class TopicRepository
    {
        private const string SelectSql = @"
            SELECT t.Id, t.GroupName, t.Name, t.SortOrder, COUNT(e.Id) AS EntryCount
            FROM Topics t
            LEFT JOIN Entries e ON e.TopicId = t.Id";

        public AppDatabase Db { get; }

        public TopicRepository(AppDatabase db)
        {
            Db = db;
        }

        public List<TopicModel> GetAll()
        {
            return Db.Query(SelectSql + " GROUP BY t.Id ORDER BY t.GroupName, t.SortOrder, t.Id", Read);
        }

        public TopicModel? GetById(long id)
        {
            return Db.Query(SelectSql + " WHERE t.Id = @id GROUP BY t.Id", Read, ("@id", id)).FirstOrDefault();
        }

        // 같은 이름이 이미 있으면 그걸 돌려준다
        public TopicModel Add(string groupName, string name)
        {
            long nextOrder = Db.Scalar("SELECT IFNULL(MAX(SortOrder), -1) + 1 FROM Topics WHERE GroupName = @g", ("@g", groupName));

            Db.Execute("INSERT OR IGNORE INTO Topics (GroupName, Name, SortOrder) VALUES (@g, @n, @o)",
                ("@g", groupName), ("@n", name), ("@o", nextOrder));

            long id = Db.Scalar("SELECT Id FROM Topics WHERE GroupName = @g AND Name = @n", ("@g", groupName), ("@n", name));
            return GetById(id)!;
        }

        // 항목 이름 변경. 같은 그룹에 같은 이름이 있으면 예외
        public void Rename(long id, string name)
        {
            Db.Execute("UPDATE Topics SET Name = @n WHERE Id = @id", ("@n", name), ("@id", id));
        }

        // 항목 삭제 (그 항목의 기록, 대시보드 위젯도 같이). 지워야 할 이미지 파일 목록을 돌려준다
        public List<string> Delete(long id)
        {
            List<string> images = Db.Query("SELECT ImagePath FROM Entries WHERE TopicId = @id AND ImagePath IS NOT NULL", r => r.GetString(0), ("@id", id));
            Db.Execute("DELETE FROM Entries WHERE TopicId = @id", ("@id", id));
            Db.Execute("DELETE FROM DashboardWidgets WHERE TopicId = @id AND Kind = 'Topic'", ("@id", id));
            Db.Execute("DELETE FROM Topics WHERE Id = @id", ("@id", id));
            return images;
        }

        private static TopicModel Read(SqliteDataReader r)
        {
            return new TopicModel
            {
                Id = r.GetInt64(0),
                GroupName = r.GetString(1),
                Name = r.GetString(2),
                SortOrder = r.GetInt32(3),
                EntryCount = r.GetInt32(4),
            };
        }
    }
}

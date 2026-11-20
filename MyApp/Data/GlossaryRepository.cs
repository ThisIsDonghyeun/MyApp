using MyApp.Models;
using System.Globalization;

namespace MyApp.Data
{
    // Glossary 테이블 (용어 사전: 용어 = 설명). 같은 용어는 대소문자 무시하고 하나만
    public class GlossaryRepository
    {
        public AppDatabase Db { get; }

        public GlossaryRepository(AppDatabase db)
        {
            Db = db;
        }

        public List<TermModel> GetAll()
        {
            return Db.Query("SELECT Id, Term, Meaning, CreatedAt, UpdatedAt, Category FROM Glossary ORDER BY Term COLLATE NOCASE", r => new TermModel
            {
                Id = r.GetInt64(0),
                Term = r.GetString(1),
                Meaning = r.GetString(2),
                CreatedAt = FromText(r.GetString(3)),
                UpdatedAt = FromText(r.GetString(4)),
                Category = r.GetString(5),
            });
        }

        // 여러 개 한 번에 등록. 이미 있는 용어는 설명을 덮어쓴다. (새로 추가 수, 덮어쓴 수)
        // category: 이번에 등록하는 용어 전체에 붙일 카테고리. 비어 있으면 새 용어는 미분류, 기존 용어는 카테고리 유지
        public (int Added, int Updated) AddMany(IReadOnlyList<(string Term, string Meaning)> terms, string category)
        {
            int added = 0, updated = 0;
            string now = ToText(DateTime.Now);

            using var connection = Db.Open();
            using var transaction = connection.BeginTransaction();
            foreach ((string term, string meaning) in terms)
            {
                using var update = connection.CreateCommand();
                update.CommandText = @"UPDATE Glossary SET Meaning = @m, UpdatedAt = @now,
                                         Category = CASE WHEN @c = '' THEN Category ELSE @c END
                                       WHERE Term = @t";
                update.Parameters.AddWithValue("@t", term);
                update.Parameters.AddWithValue("@m", meaning);
                update.Parameters.AddWithValue("@c", category);
                update.Parameters.AddWithValue("@now", now);
                if (update.ExecuteNonQuery() > 0)
                {
                    updated++;
                    continue;
                }

                using var insert = connection.CreateCommand();
                insert.CommandText = "INSERT INTO Glossary (Term, Meaning, Category, CreatedAt, UpdatedAt) VALUES (@t, @m, @c, @now, @now)";
                insert.Parameters.AddWithValue("@t", term);
                insert.Parameters.AddWithValue("@m", meaning);
                insert.Parameters.AddWithValue("@c", category);
                insert.Parameters.AddWithValue("@now", now);
                insert.ExecuteNonQuery();
                added++;
            }
            transaction.Commit();

            return (added, updated);
        }

        // 한 개 수정. 다른 용어와 이름이 겹치면 예외
        public void Update(long id, string term, string meaning, string category)
        {
            Db.Execute("UPDATE Glossary SET Term = @t, Meaning = @m, Category = @c, UpdatedAt = @now WHERE Id = @id",
                ("@t", term), ("@m", meaning), ("@c", category), ("@now", ToText(DateTime.Now)), ("@id", id));
        }

        public void Delete(long id)
        {
            Db.Execute("DELETE FROM Glossary WHERE Id = @id", ("@id", id));
        }

        private static string ToText(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        private static DateTime FromText(string text) => DateTime.Parse(text, CultureInfo.InvariantCulture);
    }
}

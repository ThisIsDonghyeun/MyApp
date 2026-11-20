using Microsoft.Data.Sqlite;
using MyApp.Models;

namespace MyApp.Data
{
    // DashboardWidgets 테이블 (대시보드에 올린 위젯)
    public class WidgetRepository
    {
        // 날씨 위젯은 TopicId 를 0 으로 저장 (TopicId 가 UNIQUE 라 날씨 위젯은 하나만 생긴다)
        private const long WeatherTopicId = 0;
        private const long StocksTopicId = -1;

        public AppDatabase Db { get; }

        public WidgetRepository(AppDatabase db)
        {
            Db = db;
        }

        public List<WidgetModel> GetAll()
        {
            return Db.Query("SELECT Id, TopicId, SortOrder, IsWide, Kind FROM DashboardWidgets ORDER BY SortOrder, Id", Read);
        }

        // 이미 올라가 있는 항목이면 false
        public bool Add(long topicId)
        {
            return Insert(topicId, WidgetKind.Topic);
        }

        // 이미 날씨 위젯이 있으면 false
        public bool AddWeather()
        {
            return Insert(WeatherTopicId, WidgetKind.Weather);
        }

        // 이미 주식 위젯이 있으면 false
        public bool AddStocks()
        {
            return Insert(StocksTopicId, WidgetKind.Stocks);
        }

        public void Remove(long widgetId)
        {
            Db.Execute("DELETE FROM DashboardWidgets WHERE Id = @id", ("@id", widgetId));
        }

        // 화면에서 바꾼 순서/크기를 한 번에 저장
        public void SaveLayout(IReadOnlyList<WidgetModel> widgets)
        {
            for (int i = 0; i < widgets.Count; i++)
            {
                widgets[i].SortOrder = i;
                Db.Execute("UPDATE DashboardWidgets SET SortOrder = @o, IsWide = @w WHERE Id = @id",
                    ("@o", i), ("@w", widgets[i].IsWide ? 1 : 0), ("@id", widgets[i].Id));
            }
        }

        private bool Insert(long topicId, WidgetKind kind)
        {
            long nextOrder = Db.Scalar("SELECT IFNULL(MAX(SortOrder), -1) + 1 FROM DashboardWidgets");
            int added = Db.Execute("INSERT OR IGNORE INTO DashboardWidgets (TopicId, SortOrder, IsWide, Kind) VALUES (@t, @o, 0, @k)",
                ("@t", topicId), ("@o", nextOrder), ("@k", kind.ToString()));
            return added > 0;
        }

        private static WidgetModel Read(SqliteDataReader r)
        {
            return new WidgetModel
            {
                Id = r.GetInt64(0),
                TopicId = r.GetInt64(1),
                SortOrder = r.GetInt32(2),
                IsWide = r.GetInt32(3) == 1,
                Kind = Enum.TryParse(r.GetString(4), out WidgetKind kind) ? kind : WidgetKind.Topic,
            };
        }
    }
}
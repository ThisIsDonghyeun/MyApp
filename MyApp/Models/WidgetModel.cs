namespace MyApp.Models
{
    // 대시보드에 올린 위젯 한 개 (무엇을 보여줄지 + 순서 + 크기)
    public class WidgetModel
    {
        public long Id { get; set; }

        public WidgetKind Kind { get; set; } = WidgetKind.Topic;

        // Kind 가 Topic 일 때 보여줄 항목 (날씨 위젯 0, 주식 위젯 -1)
        public long TopicId { get; set; }

        public int SortOrder { get; set; }

        // true 면 가로 2칸짜리 넓은 카드
        public bool IsWide { get; set; }
    }

    public enum WidgetKind
    {
        Topic,      // 공부 항목의 최근 기록
        Weather,    // 날씨
        Stocks,     // 미국 주식 시세
    }
}
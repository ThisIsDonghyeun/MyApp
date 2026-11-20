namespace MyApp.Models
{
    // 공부 항목 한 개 (예: "WPF" 그룹 안의 "MVVM")
    public class TopicModel
    {
        public long Id { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int SortOrder { get; set; }

        // 이 항목에 등록된 기록 수 (조회할 때 같이 계산됨)
        public int EntryCount { get; set; }

        public string FullName => $"{GroupName} › {Name}";

        public override string ToString() => FullName;
    }
}

namespace MyApp.Models
{
    // 내가 등록한 공부 기록 한 건 (DB Entries 테이블의 한 줄)
    public class EntryModel
    {
        public long Id { get; set; }
        public long TopicId { get; set; }
        public string TopicName { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? ImagePath { get; set; }
        public string Description { get; set; } = string.Empty;

        // 형광펜 · 글자색 서식 (Core/RichNoteFormat 의 JSON). 비어 있으면 서식 없음 → Content 그대로.
        // Content 는 항상 "글자만" 이라 검색 · AI · 미리보기는 서식과 상관없이 그대로 쓴다
        public string RichContent { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public bool HasImage => !string.IsNullOrEmpty(ImagePath);
        public bool HasContent => !string.IsNullOrWhiteSpace(Content);
        public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

        public string CreatedText => CreatedAt.ToString("yyyy-MM-dd HH:mm");

        // 저장 / 수정 일시 표시용
        public string SavedText => $"저장 {CreatedAt:yyyy-MM-dd HH:mm}";
        public bool IsEdited => (UpdatedAt - CreatedAt).TotalSeconds >= 1;
        public string UpdatedText => IsEdited ? $"수정 {UpdatedAt:yyyy-MM-dd HH:mm}" : string.Empty;
        public string TopicFullName => $"{GroupName} › {TopicName}";

        // 항목(Topic) 안에서 저장한 순서 (1 = 가장 먼저). DB 칼럼이 아니라 목록을 읽을 때 계산해서 넣는다 (0 = 계산 안 함)
        public int Number { get; set; }
        public string NumberPrefix => Number > 0 ? $"{Number}. " : string.Empty;
        public string NumberText => Number > 0 ? $" · {Number}번째 기록" : string.Empty;
        public string NumberTag => Number > 0 ? $"#{Number}" : string.Empty;

        // 목록에 보여줄 한 줄 요약
        public string Preview
        {
            get
            {
                string text = HasContent ? Content : Description;
                text = text.Replace("\r", " ").Replace("\n", " ").Trim();
                return text.Length > 80 ? text.Substring(0, 80) + "…" : text;
            }
        }
    }
}

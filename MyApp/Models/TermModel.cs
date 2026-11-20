namespace MyApp.Models
{
    // 용어 사전의 용어 한 개 (DB Glossary 테이블의 한 줄). 공부 기록(Entries)과는 완전히 별개
    public class TermModel
    {
        private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

        public long Id { get; set; }
        public string Term { get; set; } = string.Empty;
        public string Meaning { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        // 카테고리 (예: 설비, 공정, 품질). 비어 있으면 미분류
        public string Category { get; set; } = string.Empty;

        public const string NoCategory = "미분류";

        public bool HasCategory => Category.Length > 0;

        public string CategoryText => HasCategory ? Category : NoCategory;

        // 색인 (ㄱ ~ ㅎ, A ~ Z, #). 된소리는 기본 자음으로 묶는다 (ㄲ → ㄱ)
        public string Index => IndexOf(Term);

        // 초성 (예: "업데이트" → "ㅇㄷㅇㅌ")
        public string InitialsText => ToInitials(Term);

        public string SavedText => $"{UpdatedAt:yyyy-MM-dd HH:mm}";

        // 복사용 한 줄
        public string CopyText => $"{Term} : {Meaning}";

        // 용어 / 설명에 글자가 들어 있거나, 초성만 쳤을 때 초성이 맞으면 true
        public bool Matches(string query)
        {
            query = query.Trim();
            if (query.Length == 0)
                return true;

            if (Term.Contains(query, StringComparison.OrdinalIgnoreCase) || Meaning.Contains(query, StringComparison.OrdinalIgnoreCase))
                return true;

            return IsInitialsOnly(query) && InitialsText.Contains(query.Replace(" ", string.Empty));
        }

        // 검색어에서 용어 이름이 맞는 쪽을 먼저 (정확히 같음 → 앞부분 같음 → 나머지)
        public int Rank(string query)
        {
            query = query.Trim();
            if (Term.Equals(query, StringComparison.OrdinalIgnoreCase)) return 0;
            if (Term.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 1;
            if (Term.Contains(query, StringComparison.OrdinalIgnoreCase)) return 2;
            return 3;
        }

        public static string IndexOf(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
                return "#";

            char c = term.Trim()[0];
            if (c >= '가' && c <= '힣')
                return BaseInitial(Initials[(c - '가') / 588]).ToString();
            if (Initials.Contains(c))
                return BaseInitial(c).ToString();
            if (char.IsAsciiLetter(c))
                return char.ToUpperInvariant(c).ToString();
            return "#";
        }

        public static string ToInitials(string text)
        {
            var chars = text.Select(c => c >= '가' && c <= '힣' ? Initials[(c - '가') / 588] : c)
                            .Where(c => c != ' ');
            return new string(chars.ToArray());
        }

        public static bool IsInitialsOnly(string text)
        {
            return text.Any(c => c != ' ') && text.All(c => c == ' ' || Initials.Contains(c));
        }

        private static char BaseInitial(char c) => c switch
        {
            'ㄲ' => 'ㄱ',
            'ㄸ' => 'ㄷ',
            'ㅃ' => 'ㅂ',
            'ㅆ' => 'ㅅ',
            'ㅉ' => 'ㅈ',
            _ => c,
        };
    }
}

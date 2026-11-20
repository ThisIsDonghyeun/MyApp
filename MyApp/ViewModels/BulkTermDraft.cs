using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 용어 여러 개 한 번에 등록하는 입력칸.
    // 한 줄에 하나씩 "용어 = 설명" (구분: Tab, =, :). 엑셀에서 두 칸을 복사해 붙여넣어도 된다.
    // 입력하는 동안 줄마다 새 용어 / 덮어쓰기 / 중복 / 형식 오류를 미리 보여준다.
    public partial class BulkTermDraft : ObservableObject
    {
        // DB 에 이미 있는 용어 (대소문자 무시)
        public HashSet<string> Existing { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public ObservableCollection<BulkTermLine> Lines { get; } = new ObservableCollection<BulkTermLine>();

        [ObservableProperty]
        private string _text = string.Empty;

        // 이번에 등록하는 용어 전체에 붙일 카테고리 (비우면 미분류 / 기존 용어는 카테고리 유지)
        [ObservableProperty]
        private string _category = string.Empty;

        [ObservableProperty]
        private int _validCount;

        [ObservableProperty]
        private string _summaryText = string.Empty;

        [ObservableProperty]
        private bool _hasLines;

        public string RegisterText => ValidCount > 0 ? $"{ValidCount}개 등록" : "등록";

        partial void OnTextChanged(string value) => Parse();

        partial void OnValidCountChanged(int value) => OnPropertyChanged(nameof(RegisterText));

        public void SetExisting(IEnumerable<TermModel> terms)
        {
            Existing = new HashSet<string>(terms.Select(t => t.Term), StringComparer.OrdinalIgnoreCase);
            Parse();
        }

        [RelayCommand]
        public void Clear() => Text = string.Empty;

        // 등록할 것만 (같은 용어가 여러 줄이면 마지막 줄)
        public List<(string Term, string Meaning)> GetValid()
        {
            return Lines.Where(l => l.Kind is BulkLineKind.New or BulkLineKind.Update)
                        .Select(l => (l.Term, l.Meaning))
                        .ToList();
        }

        private void Parse()
        {
            Lines.Clear();
            string[] rows = Text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < rows.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(rows[i]))
                    continue;
                Lines.Add(ParseLine(i + 1, rows[i]));
            }

            // 같은 용어가 여러 줄이면 아래 줄을 쓴다
            foreach (IGrouping<string, BulkTermLine> same in Lines.Where(l => l.Kind != BulkLineKind.Error)
                                                                     .GroupBy(l => l.Term, StringComparer.OrdinalIgnoreCase))
            {
                foreach (BulkTermLine line in same.SkipLast(1))
                    line.Kind = BulkLineKind.Duplicate;
            }

            ValidCount = Lines.Count(l => l.Kind is BulkLineKind.New or BulkLineKind.Update);
            HasLines = Lines.Count > 0;

            int added = Lines.Count(l => l.Kind == BulkLineKind.New);
            int updated = Lines.Count(l => l.Kind == BulkLineKind.Update);
            int skipped = Lines.Count - added - updated;
            SummaryText = HasLines
                ? $"새 용어 {added} · 덮어쓰기 {updated}" + (skipped > 0 ? $" · 제외 {skipped}" : string.Empty)
                : string.Empty;
        }

        private BulkTermLine ParseLine(int lineNo, string row)
        {
            string text = row.Trim();
            // 글머리 기호 "- ", "• " 는 떼고
            if (text.StartsWith("- ") || text.StartsWith("• "))
                text = text.Substring(2).Trim();

            // 구분: Tab 이 있으면 Tab (엑셀 붙여넣기), 없으면 = 또는 : 중 앞에 있는 것
            int separator = text.IndexOf('\t');
            if (separator < 0)
                separator = text.IndexOfAny(new[] { '=', ':' });

            string term = separator > 0 ? text.Substring(0, separator).Trim() : text;
            string meaning = separator > 0 ? text.Substring(separator + 1).Trim() : string.Empty;

            BulkLineKind kind = term.Length == 0 || meaning.Length == 0
                ? BulkLineKind.Error
                : Existing.Contains(term) ? BulkLineKind.Update : BulkLineKind.New;

            return new BulkTermLine { LineNo = lineNo, Term = term, Meaning = meaning, Kind = kind };
        }
    }

    public enum BulkLineKind
    {
        New,
        Update,
        Duplicate,
        Error,
    }

    // 미리보기 한 줄
    public class BulkTermLine
    {
        public int LineNo { get; set; }
        public string Term { get; set; } = string.Empty;
        public string Meaning { get; set; } = string.Empty;
        public BulkLineKind Kind { get; set; }

        public string StatusText => Kind switch
        {
            BulkLineKind.New => "새 용어",
            BulkLineKind.Update => "덮어쓰기",
            BulkLineKind.Duplicate => "중복 · 제외",
            _ => "형식 오류",
        };

        public string MeaningText => Kind == BulkLineKind.Error ? "\"용어 = 설명\" 형식으로 입력하세요" : Meaning;
    }
}

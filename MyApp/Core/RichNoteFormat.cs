using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace MyApp.Core
{
    // 형광펜 · 글자색 · 굵게가 들어간 기록 본문 ↔ 저장용 글자(JSON).
    //
    // WPF 의 RichTextBox 는 FlowDocument(문단 Paragraph → 글 조각 Run) 를 편집한다.
    // FlowDocument 를 XAML 로 통째로 저장할 수도 있지만,
    //   · 그때의 테마 글자색/글꼴까지 같이 저장돼 다크 테마로 바꾸면 글자가 안 보이고
    //   · 붙여 넣은 웹 글의 온갖 서식이 섞인다
    // → "정해 둔 색 이름(yellow, red …) + 굵게" 만 뽑아서 작은 JSON 으로 저장하고, 읽을 때 다시 FlowDocument 로 만든다.
    //
    //   {"v":1,"lines":[[{"t":"MVVM 은 "},{"t":"바인딩","hl":"yellow","b":true},{"t":" 이 핵심"}],[{"t":"둘째 줄"}]]}
    //
    // 줄 = 문단 하나, 줄 안의 조각 = 같은 모양의 글자 묶음. 본문 글자만(Content)은 따로 저장해서 검색 · AI 가 그대로 쓴다.
    public static class RichNoteFormat
    {
        // 형광펜: 반투명이라 밝은/어두운 테마 모두에서 글자가 보인다
        public static readonly IReadOnlyList<RichNoteColor> Highlights = new[]
        {
            new RichNoteColor("yellow", "노랑 형광펜", "#99FFD54F"),
            new RichNoteColor("green", "초록 형광펜", "#8069F0AE"),
            new RichNoteColor("pink", "분홍 형광펜", "#80FF80AB"),
            new RichNoteColor("blue", "파랑 형광펜", "#8064B5F6"),
        };

        // 글자색: 밝은/어두운 바탕 모두에서 읽히는 중간 밝기
        public static readonly IReadOnlyList<RichNoteColor> TextColors = new[]
        {
            new RichNoteColor("red", "빨강 글자", "#E53935"),
            new RichNoteColor("blue", "파랑 글자", "#1E88E5"),
            new RichNoteColor("green", "초록 글자", "#43A047"),
            new RichNoteColor("orange", "주황 글자", "#FB8C00"),
            new RichNoteColor("purple", "보라 글자", "#8E24AA"),
        };

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // 한글을 \uXXXX 로 바꾸지 않고 그대로 (DB 에서 읽기 쉽게)
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        // ── 저장된 글 → FlowDocument ──

        // json 이 비어 있으면(예전 기록, 서식 없음) 본문 글자(plain)로 만든다
        public static FlowDocument ToDocument(string? json, string? plain)
        {
            var document = new FlowDocument
            {
                PagePadding = new Thickness(0),
                // 읽기 화면(ReadOnlyBodyText)과 같은 줄 간격
                LineHeight = 26,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            };

            List<List<RichNoteRun>> lines = Parse(json) ?? FromPlain(plain);
            foreach (List<RichNoteRun> line in lines)
            {
                var paragraph = new Paragraph { Margin = new Thickness(0) };
                foreach (RichNoteRun part in line)
                {
                    var run = new Run(part.Text);
                    if (Find(Highlights, part.Highlight) is RichNoteColor hl)
                        run.Background = hl.Brush;
                    if (Find(TextColors, part.Color) is RichNoteColor fg)
                        run.Foreground = fg.Brush;
                    if (part.Bold == true)
                        run.FontWeight = FontWeights.Bold;
                    paragraph.Inlines.Add(run);
                }
                document.Blocks.Add(paragraph);
            }

            return document;
        }

        private static List<List<RichNoteRun>>? Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                return JsonSerializer.Deserialize<RichNoteData>(json, Json)?.Lines;
            }
            catch (JsonException)
            {
                return null; // 깨진 값이면 본문 글자로
            }
        }

        private static List<List<RichNoteRun>> FromPlain(string? plain) =>
            (plain ?? string.Empty).Replace("\r\n", "\n").Split('\n')
                .Select(line => new List<RichNoteRun> { new RichNoteRun { Text = line } })
                .ToList();

        // ── FlowDocument → 저장할 글 ──

        // 반환: Json (서식 포함) + Plain (본문 글자만, 줄은 \r\n)
        public static (string Json, string Plain) FromDocument(FlowDocument document)
        {
            var lines = new List<List<RichNoteRun>>();
            foreach (Block block in document.Blocks)
                ReadBlock(block, lines);

            // 붙여 넣기 등으로 끝에 생긴 빈 줄 하나는 버림 (RichTextBox 는 문서 끝에 빈 문단을 하나 둔다)
            while (lines.Count > 1 && lines[^1].All(r => r.Text.Length == 0))
                lines.RemoveAt(lines.Count - 1);

            string plain = string.Join("\r\n", lines.Select(l => string.Concat(l.Select(r => r.Text))));
            bool hasMarks = lines.Any(l => l.Any(r => r.Highlight != null || r.Color != null || r.Bold == true));

            // 서식이 하나도 없으면 JSON 을 저장하지 않는다 → 그냥 글자 기록과 똑같이 취급
            string json = hasMarks ? JsonSerializer.Serialize(new RichNoteData { Lines = lines }, Json) : string.Empty;
            return (json, plain);
        }

        private static void ReadBlock(Block block, List<List<RichNoteRun>> lines)
        {
            switch (block)
            {
                case Paragraph paragraph:
                    var line = new List<RichNoteRun>();
                    lines.Add(line);
                    foreach (Inline inline in paragraph.Inlines)
                        ReadInline(inline, lines);
                    break;
                case Section section:
                    foreach (Block child in section.Blocks)
                        ReadBlock(child, lines);
                    break;
                case List list:
                    foreach (ListItem item in list.ListItems)
                        foreach (Block child in item.Blocks)
                            ReadBlock(child, lines);
                    break;
                default:
                    // 표 등: 글자만
                    string text = new TextRange(block.ContentStart, block.ContentEnd).Text;
                    foreach (string t in text.Replace("\r\n", "\n").Split('\n'))
                        lines.Add(new List<RichNoteRun> { new RichNoteRun { Text = t } });
                    break;
            }
        }

        private static void ReadInline(Inline inline, List<List<RichNoteRun>> lines)
        {
            switch (inline)
            {
                case Run run:
                    Append(lines[^1], new RichNoteRun
                    {
                        Text = run.Text,
                        Highlight = KeyOf(Highlights, LocalValue(run, TextElement.BackgroundProperty)),
                        Color = KeyOf(TextColors, LocalValue(run, TextElement.ForegroundProperty)),
                        Bold = LocalValue(run, TextElement.FontWeightProperty) is FontWeight w && w >= FontWeights.SemiBold ? true : null,
                    });
                    break;
                case LineBreak:
                    lines.Add(new List<RichNoteRun>());
                    break;
                case Span span:
                    foreach (Inline child in span.Inlines)
                        ReadInline(child, lines);
                    break;
            }
        }

        // 앞 조각과 모양이 같으면 이어 붙인다 (Run 이 잘게 쪼개져도 저장 결과는 짧게)
        private static void Append(List<RichNoteRun> line, RichNoteRun part)
        {
            if (part.Text.Length == 0)
                return;

            RichNoteRun? last = line.LastOrDefault();
            if (last != null && last.Highlight == part.Highlight && last.Color == part.Color && last.Bold == part.Bold)
                last.Text += part.Text;
            else
                line.Add(part);
        }

        // 그 글자에 "직접" 칠한 값 (Run → 감싼 Span → 문단 순으로 올라가며 찾기).
        // 그냥 run.Foreground 를 읽으면 테마에서 물려받은 글자색까지 나와서 "빨강을 칠했는지" 구분이 안 된다
        private static object? LocalValue(TextElement element, DependencyProperty property)
        {
            for (DependencyObject? d = element; d is TextElement current; d = current.Parent)
            {
                object value = current.ReadLocalValue(property);
                if (value != DependencyProperty.UnsetValue)
                    return value;
            }
            return null;
        }

        private static string? KeyOf(IReadOnlyList<RichNoteColor> palette, object? value) =>
            value is SolidColorBrush brush ? palette.FirstOrDefault(c => c.Brush.Color == brush.Color)?.Key : null;

        private static RichNoteColor? Find(IReadOnlyList<RichNoteColor> palette, string? key) =>
            key == null ? null : palette.FirstOrDefault(c => c.Key == key);

        public static RichNoteColor? FindHighlight(string key) => Find(Highlights, key);

        public static RichNoteColor? FindTextColor(string key) => Find(TextColors, key);
    }

    // 팔레트의 색 하나 (툴바 버튼에도 바인딩)
    public class RichNoteColor
    {
        public string Key { get; }
        public string Name { get; }
        public SolidColorBrush Brush { get; }

        public RichNoteColor(string key, string name, string hex)
        {
            Key = key;
            Name = name;
            Brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            Brush.Freeze(); // 여러 화면이 같이 쓰므로 고정 (노트 20)
        }
    }

    // 저장 형식
    public class RichNoteData
    {
        [JsonPropertyName("v")]
        public int Version { get; set; } = 1;

        [JsonPropertyName("lines")]
        public List<List<RichNoteRun>> Lines { get; set; } = new List<List<RichNoteRun>>();
    }

    public class RichNoteRun
    {
        [JsonPropertyName("t")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("hl")]
        public string? Highlight { get; set; }

        [JsonPropertyName("fg")]
        public string? Color { get; set; }

        [JsonPropertyName("b")]
        public bool? Bold { get; set; }
    }
}

using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MyApp.Core
{
    // 파일에서 글자만 뽑아내기 (AI 공부 관리 → 파일 가져오기)
    //
    //  - 메모장 · 코드 · Markdown · CSV … : 그냥 글자 파일. 인코딩만 맞추면 된다 (UTF-8 이 아니면 한국어 Windows 의 CP949)
    //  - docx · pptx · xlsx · hwpx : 사실은 **zip 파일** 안에 XML 여러 개 (Office Open XML / OWPML).
    //    zip 을 열어 본문 XML 에서 글자 요소(w:t, a:t, hp:t …)만 읽는다 → 라이브러리 없이 가능
    //  - pdf : 글자 위치가 좌표로 흩어져 있어 직접 읽기 어렵다 → PdfPig 라이브러리
    //  - 옛 형식(doc · ppt · xls · hwp)은 zip 이 아닌 이진 형식이라 못 읽음 → 새 형식으로 저장하라고 안내
    //
    // 모든 메서드는 작업 스레드(Task.Run)에서 부른다 (큰 파일은 수 초 걸릴 수 있음)
    public static class FileTextReader
    {
        // 이 앱이 저장해 둘 원문 최대 글자 수 (엑셀 큰 표 등)
        public const int MaxChars = 60_000;

        private static readonly HashSet<string> PlainTextExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".txt", ".md", ".markdown", ".log", ".csv", ".tsv", ".json", ".xml", ".xaml", ".yaml", ".yml", ".ini", ".cfg",
            ".cs", ".py", ".js", ".ts", ".java", ".c", ".cpp", ".h", ".hpp", ".sql", ".css", ".sh", ".ps1", ".bat",
            ".go", ".rs", ".kt", ".swift", ".rb", ".php", ".html", ".htm",
        };

        // 파일 고르기 창의 필터
        public const string DialogFilter =
            "읽을 수 있는 파일|*.txt;*.md;*.log;*.csv;*.json;*.xml;*.cs;*.py;*.js;*.sql;*.html;*.docx;*.pptx;*.xlsx;*.hwpx;*.pdf|모든 파일|*.*";

        public const string SupportedText = "메모장 · Markdown · 코드 · CSV · Word(docx) · PowerPoint(pptx) · Excel(xlsx) · 한글(hwpx) · PDF";

        static FileTextReader()
        {
            // .NET 8 은 기본으로 UTF-8/UTF-16 만 안다. CP949(EUC-KR) 메모장 파일을 읽으려면 코드 페이지를 등록해야 한다
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        // 파일 → (종류 이름, 글자, 한 줄 정보). 못 읽으면 NotSupportedException (사용자에게 보여 줄 문장)
        public static FileText Read(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            FileText result;
            try
            {
                result = ReadByKind(path, ext);
            }
            catch (InvalidDataException)
            {
                // zip 이 아니면: 파일이 깨졌거나, 암호가 걸린 Office 파일(암호 파일은 zip 이 아닌 다른 형식으로 싸여 있음)
                throw new NotSupportedException("파일이 깨졌거나 암호가 걸려 있어서 못 읽어요");
            }

            result.Text = Tidy(result.Text);
            if (result.Text.Length == 0)
                throw new NotSupportedException(ext == ".pdf"
                    ? "글자가 없는 PDF 예요 (스캔한 그림 PDF 는 OCR 이 필요)"
                    : "파일에서 글자를 찾지 못했어요");

            if (result.Text.Length > MaxChars)
            {
                result.Detail += $" · 앞 {MaxChars:N0}자만";
                result.Text = result.Text.Substring(0, MaxChars);
            }
            foreach (FileSection section in result.Sections.Where(s => s.Text.Length > MaxChars))
            {
                section.Detail += $" · 앞 {MaxChars:N0}자만";
                section.Text = section.Text.Substring(0, MaxChars);
            }
            return result;
        }

        // 확장자 → 읽는 방법
        private static FileText ReadByKind(string path, string ext) => ext switch
        {
            ".docx" => ReadDocx(path),
            ".pptx" => ReadPptx(path),
            ".xlsx" => ReadXlsx(path),
            ".hwpx" => ReadHwpx(path),
            ".pdf" => ReadPdf(path),
            ".doc" or ".ppt" or ".xls" => throw new NotSupportedException(
                "옛 Office 형식이라 못 읽어요. Office 에서 '다른 이름으로 저장' → docx / pptx / xlsx 로 저장해 주세요"),
            ".hwp" => throw new NotSupportedException("hwp 는 못 읽어요. 한글에서 hwpx 나 PDF 로 저장해 주세요"),
            ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" => throw new NotSupportedException(
                "그림 속 글자 읽기(OCR)는 아직 안 돼요"),
            _ => ReadPlain(path, ext),
        };

        // ── 글자 파일 ──

        private static FileText ReadPlain(string path, string ext)
        {
            byte[] bytes = File.ReadAllBytes(path);

            // 확장자를 모르는 파일은 앞부분에 0 바이트가 있으면 이진 파일로 본다
            if (!PlainTextExtensions.Contains(ext) && bytes.Take(4096).Any(b => b == 0))
                throw new NotSupportedException($"{ext} 파일은 글자 파일이 아니라서 못 읽어요");

            string text = DecodeText(bytes);
            if (ext is ".html" or ".htm")
                text = Regex.Replace(Regex.Replace(text, @"<(script|style)[\s\S]*?</\1>", " ", RegexOptions.IgnoreCase), "<[^>]+>", " ");

            string kind = ext switch
            {
                ".md" or ".markdown" => "Markdown",
                ".csv" or ".tsv" => "CSV",
                ".txt" or ".log" => "메모장",
                _ => PlainTextExtensions.Contains(ext) ? "코드 · 글자" : "글자 파일",
            };
            return new FileText { Kind = kind, Text = text, Detail = $"{text.Length:N0}자" };
        }

        // BOM 이 있으면 그대로, 없으면 UTF-8 로 엄격하게 읽어 보고 깨지면 CP949
        private static string DecodeText(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(949).GetString(bytes);
            }
        }

        // ── zip + XML (docx / pptx / xlsx / hwpx) ──

        // Word: word/document.xml 의 w:p(문단) 안 w:t(글자)
        private static FileText ReadDocx(string path)
        {
            using ZipArchive zip = ZipFile.OpenRead(path);
            string text = XmlText(zip.GetEntry("word/document.xml"), paragraph: "p", textElement: "t");
            return new FileText { Kind = "Word", Text = text, Detail = $"{text.Length:N0}자" };
        }

        // PowerPoint: ppt/slides/slideN.xml (번호 순) + 그 슬라이드의 발표자 노트
        private static FileText ReadPptx(string path)
        {
            using ZipArchive zip = ZipFile.OpenRead(path);
            var slides = NumberedEntries(zip, @"^ppt/slides/slide(\d+)\.xml$");
            var sb = new StringBuilder();
            foreach ((int number, ZipArchiveEntry entry) in slides)
            {
                sb.AppendLine($"[슬라이드 {number}]");
                sb.AppendLine(XmlText(entry, "p", "t"));

                // 노트는 슬라이드의 관계 파일(_rels)에 연결되어 있다
                string? notesPath = NotesPathOf(zip, number);
                string notes = notesPath != null ? XmlText(zip.GetEntry(notesPath), "p", "t") : string.Empty;
                // 노트 화면의 슬라이드 번호 칸("2")은 빼기
                notes = string.Join("\n", notes.Split('\n').Where(l => l.Trim().Length > 0 && !Regex.IsMatch(l.Trim(), @"^\d+$"))).Trim();
                if (notes.Length > 0)
                    sb.AppendLine("(노트) " + notes);
            }
            return new FileText { Kind = "PowerPoint", Text = sb.ToString(), Detail = $"슬라이드 {slides.Count}장" };
        }

        private static string? NotesPathOf(ZipArchive zip, int slideNumber)
        {
            ZipArchiveEntry? rels = zip.GetEntry($"ppt/slides/_rels/slide{slideNumber}.xml.rels");
            if (rels == null)
                return null;
            using var reader = XmlReader.Create(rels.Open());
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Relationship" &&
                    (reader.GetAttribute("Type") ?? string.Empty).EndsWith("/notesSlide"))
                {
                    // "../notesSlides/notesSlide3.xml" → "ppt/notesSlides/notesSlide3.xml"
                    return "ppt/" + (reader.GetAttribute("Target") ?? string.Empty).Replace("../", string.Empty);
                }
            }
            return null;
        }

        // Excel: 글자는 xl/sharedStrings.xml 에 한 번씩만 저장되고, 시트의 칸은 그 번호(t="s")를 가리킨다
        //  (openpyxl 같은 프로그램은 칸 안에 바로 쓰기도 한다: t="inlineStr" → <is><t>)
        // 시트(탭)마다 Sections 에 따로 담는다 → AI 공부 관리에서 "탭별로 따로 정리"
        private static FileText ReadXlsx(string path)
        {
            using ZipArchive zip = ZipFile.OpenRead(path);
            List<string> shared = SharedStrings(zip);

            var result = new FileText { Kind = "Excel" };
            var sb = new StringBuilder();
            List<(string Name, string Path)> sheets = VisibleSheets(zip);
            foreach ((string name, string sheetPath) in sheets)
            {
                string rows = SheetRows(zip.GetEntry(sheetPath), shared);
                if (rows.Trim().Length == 0)
                    continue;   // 빈 시트는 건너뛴다

                string text = $"[시트 {name}]\n{rows}";
                result.Sections.Add(new FileSection { Name = name, Text = Tidy(text), Detail = $"시트 '{name}' · {rows.Count(c => c == '\n')}행" });
                sb.AppendLine(text);
            }

            result.Text = sb.ToString();
            result.Detail = $"시트 {result.Sections.Count}개";
            return result;
        }

        private static List<string> SharedStrings(ZipArchive zip)
        {
            var shared = new List<string>();
            ZipArchiveEntry? entry = zip.GetEntry("xl/sharedStrings.xml");
            if (entry == null)
                return shared;

            using var reader = XmlReader.Create(entry.Open());
            var current = new StringBuilder();
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t" && !reader.IsEmptyElement)
                {
                    current.Append(reader.ReadElementContentAsString());   // 이미 다음 노드로 넘어감 → Read() 하지 않음
                    continue;
                }
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si")
                    current.Clear();
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "si")
                    shared.Add(current.ToString());
                reader.Read();
            }
            return shared;
        }

        // 시트 하나 → "칸 | 칸 | 칸" 줄들 (빈 줄은 빼고, 최대 1500줄)
        private static string SheetRows(ZipArchiveEntry? entry, List<string> shared)
        {
            const int maxRows = 1500;
            if (entry == null)
                return string.Empty;

            var sb = new StringBuilder();
            int rows = 0;
            using var reader = XmlReader.Create(entry.Open());
            var cells = new List<string>();
            var cell = new StringBuilder();
            string? type = null;
            while (!reader.EOF && rows < maxRows)
            {
                // 값: <v>(숫자 또는 공유 문자열 번호) 또는 inlineStr 의 <t>(서식이 섞이면 여러 개 → 이어 붙임)
                if (reader.NodeType == XmlNodeType.Element && (reader.LocalName == "v" || reader.LocalName == "t") && !reader.IsEmptyElement)
                {
                    string value = reader.ReadElementContentAsString();
                    if (type == "s" && int.TryParse(value, out int index) && index < shared.Count)
                        value = shared[index];
                    cell.Append(value);
                    continue;
                }

                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "c")
                {
                    type = reader.GetAttribute("t");
                    cell.Clear();
                    if (reader.IsEmptyElement)
                        cells.Add(string.Empty);
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "c")
                {
                    cells.Add(cell.ToString().Trim());
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "row")
                {
                    if (cells.Any(c => c.Length > 0))
                    {
                        sb.AppendLine(string.Join(" | ", cells.Where(c => c.Length > 0)));
                        rows++;
                    }
                    cells.Clear();
                }
                reader.Read();
            }
            return sb.ToString();
        }

        // 보이는 시트를 탭 순서대로 (이름, zip 안 경로).
        // workbook.xml 의 <sheet name r:id> → xl/_rels/workbook.xml.rels 의 Id → Target(worksheets/sheet3.xml) 로 찾아간다.
        // (sheet1.xml 이 꼭 첫 탭인 것은 아니다: 탭 순서를 바꾸면 파일 번호와 달라짐)
        private static List<(string Name, string Path)> VisibleSheets(ZipArchive zip)
        {
            var targets = new Dictionary<string, string>();
            ZipArchiveEntry? rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (rels != null)
            {
                using var reader = XmlReader.Create(rels.Open());
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Relationship")
                    {
                        string target = reader.GetAttribute("Target") ?? string.Empty;
                        targets[reader.GetAttribute("Id") ?? string.Empty] = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
                    }
                }
            }

            var sheets = new List<(string, string)>();
            ZipArchiveEntry? workbook = zip.GetEntry("xl/workbook.xml");
            if (workbook != null)
            {
                using var reader = XmlReader.Create(workbook.Open());
                int n = 0;
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "sheet")
                        continue;
                    n++;
                    string name = reader.GetAttribute("name") ?? n.ToString();
                    string state = reader.GetAttribute("state") ?? "visible";
                    // r:id 는 네임스페이스가 붙은 속성 → 접두사 없이 이름이 "id" 인 속성을 찾는다
                    string? id = null;
                    for (int i = 0; i < reader.AttributeCount; i++)
                    {
                        reader.MoveToAttribute(i);
                        if (reader.LocalName == "id")
                            id = reader.Value;
                    }
                    reader.MoveToElement();

                    if (state != "visible")
                        continue;   // 숨긴 시트(내부용 · 계산용)는 빼기
                    sheets.Add((name, id != null && targets.TryGetValue(id, out string? target) ? target : $"xl/worksheets/sheet{n}.xml"));
                }
            }

            // workbook.xml 이 없거나 이상하면 파일 번호 순서로
            if (sheets.Count == 0)
                sheets = NumberedEntries(zip, @"^xl/worksheets/sheet(\d+)\.xml$").Select(x => (x.Number.ToString(), x.Entry.FullName)).ToList();
            return sheets;
        }

        // 한글 hwpx: Contents/section0.xml … 의 hp:p(문단) 안 hp:t(글자)
        private static FileText ReadHwpx(string path)
        {
            using ZipArchive zip = ZipFile.OpenRead(path);
            var sb = new StringBuilder();
            foreach ((_, ZipArchiveEntry entry) in NumberedEntries(zip, @"^Contents/section(\d+)\.xml$"))
                sb.AppendLine(XmlText(entry, "p", "t"));
            string text = sb.ToString();
            return new FileText { Kind = "한글", Text = text, Detail = $"{text.Length:N0}자" };
        }

        // XML 안에서 paragraph 요소가 끝날 때마다 줄을 바꾸고, textElement 요소의 글자만 모은다 (네임스페이스 접두사는 무시)
        private static string XmlText(ZipArchiveEntry? entry, string paragraph, string textElement)
        {
            if (entry == null)
                return string.Empty;

            var sb = new StringBuilder();
            using var reader = XmlReader.Create(entry.Open());
            // ReadElementContentAsString 은 끝 태그 다음 노드로 이미 넘어가므로, 그때는 Read() 를 건너뛴다
            // (while (reader.Read()) 로 쓰면 바로 뒤 노드 하나를 놓친다)
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == textElement && !reader.IsEmptyElement)
                {
                    sb.Append(reader.ReadElementContentAsString());
                    continue;
                }

                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (reader.LocalName == "tab")
                        sb.Append('\t');
                    else if (reader.LocalName is "br" or "lineBreak")
                        sb.Append('\n');
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == paragraph)
                {
                    sb.Append('\n');
                }
                reader.Read();
            }
            return sb.ToString();
        }

        // "slide10.xml" 이 "slide2.xml" 보다 앞에 오지 않게 숫자로 정렬
        private static List<(int Number, ZipArchiveEntry Entry)> NumberedEntries(ZipArchive zip, string pattern)
        {
            var regex = new Regex(pattern, RegexOptions.IgnoreCase);
            return zip.Entries
                .Select(e => (Match: regex.Match(e.FullName), Entry: e))
                .Where(x => x.Match.Success)
                .Select(x => (int.Parse(x.Match.Groups[1].Value), x.Entry))
                .OrderBy(x => x.Item1)
                .ToList();
        }

        // ── PDF (PdfPig) ──

        private static FileText ReadPdf(string path)
        {
            var sb = new StringBuilder();
            using PdfDocument document = PdfDocument.Open(path);
            foreach (var page in document.GetPages())
            {
                // 글자를 읽는 순서대로 이어 붙이고 띄어쓰기 · 줄바꿈을 추정해 준다
                sb.AppendLine(ContentOrderTextExtractor.GetText(page));
                if (sb.Length > MaxChars)
                    break;
            }
            return new FileText { Kind = "PDF", Text = sb.ToString(), Detail = $"{document.NumberOfPages}쪽" };
        }

        // 빈 줄이 3줄 이상 이어지면 2줄로, 줄 끝 공백 제거
        private static string Tidy(string text)
        {
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            text = Regex.Replace(text, @"[ \t]+\n", "\n");
            text = Regex.Replace(text, @"\n{3,}", "\n\n");
            return text.Trim().Replace("\n", "\r\n");
        }
    }

    // 파일에서 뽑은 글자
    public class FileText
    {
        public string Kind { get; set; } = string.Empty;    // "PowerPoint", "Excel" …
        public string Text { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;  // "슬라이드 12장" …

        // 따로 나눌 수 있는 부분 (지금은 Excel 시트 = 탭). 2개 이상이면 AI 공부 관리가 탭마다 따로 정리할 수 있다
        public List<FileSection> Sections { get; } = new List<FileSection>();

        // 부분 하나를 파일처럼 (종류는 그대로, 글자 · 정보만 그 부분)
        public FileText ForSection(FileSection section) => new FileText { Kind = Kind, Text = section.Text, Detail = section.Detail };
    }

    public class FileSection
    {
        public string Name { get; set; } = string.Empty;    // 시트 이름
        public string Text { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;  // "시트 '센서' · 12행"
    }
}

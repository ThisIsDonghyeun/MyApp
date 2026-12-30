using MyApp.Models;
using System.Text;

namespace MyApp.Core
{
    // ① 공부 도움형 AI (AI 공부 도우미) 에게 보내는 글(프롬프트)을 한곳에 모아 둔다.
    //    역할 나눔은 AiManagePrompts 맨 위 설명 (② 공부 관리형, ③ 앱 관리형)
    // 답이 마음에 안 들면 여기 문장을 고쳐 보는 것이 가장 쉬운 실험 (프롬프트 엔지니어링).
    //
    // 작은 모델일수록 규칙을 짧고 분명하게, 출력 모양(Markdown 제목/목록)을 정해 주는 편이 결과가 안정적이다.
    public static class AiPrompts
    {
        public const string System =
            "너는 사용자의 공부 기록을 함께 복습하는 한국어 튜터다. " +
            "항상 한국어로, Markdown 으로 답한다. 코드/명령/영어 용어는 원래 이름 그대로 쓴다. " +
            "[기록] 에 있는 내용을 우선 근거로 삼고, 기록에 없는 내용을 보충할 때는 문장 끝에 '(일반 지식)' 이라고 표시한다. " +
            "모르면 지어내지 말고 모른다고 말한다. 한자나 중국어는 쓰지 않는다.";

        // 질문 → 검색어 넓히기 (답이 짧아야 빠름: 단어만 쉼표로)
        public static string Keywords(string question) =>
            "아래 질문과 관련된 공부 기록을 찾으려 한다. 검색에 쓸 핵심 단어를 한국어와 영어로 8개 이하만, " +
            "쉼표로 구분해서 한 줄로만 출력해. 설명은 쓰지 마.\n\n" +
            $"질문: {question}";

        // 검색 결과를 근거로 질문에 답
        public static string Answer(string question, IReadOnlyList<AiHit> hits, int maxChars)
        {
            var sb = new StringBuilder();
            sb.AppendLine("[기록]");
            AppendRecords(sb, hits, maxChars);
            sb.AppendLine();
            sb.AppendLine($"[질문] {question}");
            sb.AppendLine();
            sb.AppendLine("위 기록을 근거로 질문에 답해. 근거로 쓴 기록 번호를 [1] 처럼 문장 뒤에 붙여. " +
                          "기록에 답이 없으면 먼저 '기록에서 찾지 못했어요' 라고 말한 뒤 일반 지식으로 짧게 설명해.");
            return sb.ToString();
        }

        // 기록 하나로 하는 일 (요약 / 재설명 / 복습 문제 / 심화)
        public static string ForEntry(AiTask task, EntryModel entry, int maxChars)
        {
            string order = task switch
            {
                AiTask.Summary =>
                    "이 기록을 요약해.\n" +
                    "## 한 줄 요약\n## 핵심 정리 (3~5개 목록)\n## 키워드 (쉼표로)\n" +
                    "위 제목 순서 그대로 써.",
                AiTask.Explain =>
                    "이 기록의 핵심 개념을 처음 배우는 사람에게 다시 설명해.\n" +
                    "## 쉽게 말하면 (비유 하나)\n## 왜 필요할까\n## 작은 예시 (가능하면 C# / WPF 코드 몇 줄)\n## 헷갈리기 쉬운 점\n" +
                    "위 제목 순서 그대로, 짧은 문장으로.",
                AiTask.Quiz =>
                    "이 기록으로 복습 문제 5개를 만들어. 객관식 2개(보기 4개), 단답형 2개, 서술형 1개.\n" +
                    "## 문제\n1. … 형식으로 문제만 먼저 모두 쓰고,\n## 정답과 해설\n에서 번호별로 정답과 한두 줄 해설을 써. " +
                    "기록에 있는 내용에서만 출제해.",
                AiTask.Deeper =>
                    "이 기록 다음에 공부하면 좋은 심화 개념 3개를 골라 설명해.\n" +
                    "각 개념마다 '### 개념 이름' 제목 아래에 무엇인지, 이 기록과 어떻게 이어지는지, 공부 방법 한 줄을 써. " +
                    "기록에 없는 내용이므로 (일반 지식) 표시는 생략해도 된다.",
                _ => "이 기록을 설명해.",
            };

            var sb = new StringBuilder();
            sb.AppendLine("[기록]");
            AppendEntry(sb, entry, maxChars);
            sb.AppendLine();
            sb.AppendLine(order);
            return sb.ToString();
        }

        // 기록 + 관련 기록 → 어떻게 이어지는지, 복습 순서
        public static string Related(EntryModel entry, IReadOnlyList<AiHit> related, int maxChars)
        {
            var sb = new StringBuilder();
            sb.AppendLine("[지금 기록]");
            AppendEntry(sb, entry, maxChars / 2);
            sb.AppendLine();
            sb.AppendLine("[관련 기록]");
            AppendRecords(sb, related, maxChars / 2);
            sb.AppendLine();
            sb.AppendLine("지금 기록과 관련 기록들이 어떻게 이어지는지 설명해.\n" +
                          "## 연결 관계 (관련 기록마다 [번호] 와 함께 한두 줄)\n## 같이 복습할 순서 (번호 목록)\n" +
                          "관련이 약한 기록은 '관련 약함' 이라고 솔직히 써.");
            return sb.ToString();
        }

        // ── 기록을 글로 ──

        // 글자 수 예산을 기록 수로 나눠 각 기록을 자른다 (CPU 에서는 프롬프트가 길수록 답이 늦게 시작됨)
        private static void AppendRecords(StringBuilder sb, IReadOnlyList<AiHit> hits, int maxChars)
        {
            if (hits.Count == 0)
            {
                sb.AppendLine("(찾은 기록 없음)");
                return;
            }

            int each = Math.Max(200, maxChars / hits.Count);
            foreach (AiHit hit in hits)
            {
                sb.Append($"[{hit.Ref}] ");
                AppendEntry(sb, hit.Entry, each);
            }
        }

        private static void AppendEntry(StringBuilder sb, EntryModel e, int maxChars)
        {
            sb.AppendLine($"제목: {e.Title} ({e.TopicFullName}, {e.CreatedAt:yyyy-MM-dd})");
            string body = e.Content.Trim();
            if (e.HasDescription)
                body += "\n설명: " + e.Description.Trim();
            if (body.Length > maxChars)
                body = body.Substring(0, maxChars) + " …(생략)";
            sb.AppendLine(body);
        }

        // "MVVM, 바인딩, INotifyPropertyChanged" → 단어 목록
        public static List<string> ParseKeywords(string text)
        {
            string firstLine = text.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? string.Empty;
            return firstLine
                .Split(new[] { ',', '、', '，', '/', '·' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim().Trim('.', '-', '*', '"', '\'', '`'))
                .Where(w => w.Length is >= 2 and <= 30)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }
    }
}

using MyApp.Models;
using System.Text;
using System.Text.RegularExpressions;

namespace MyApp.Core
{
    // AI 는 역할별로 나눠 둔다 (모델 · LocalLlmService 는 하나를 같이 씀)
    //   ① 공부 도움형  : AiPrompts        + StudyAiViewModel        — 찾기 · 요약 · 재설명 · 복습 문제 …
    //   ② 공부 관리형  : AiManagePrompts  + StudyManageAiViewModel  — 파일을 읽어 기록으로 정리 · 항목 자동 매칭 / 새 항목 제안
    //   ③ 앱 관리형    : (계획 중)
    //
    // 공부 관리형 프롬프트의 요령: 작은 모델이 "고르기" 를 잘하도록 항목을 **번호 목록**으로 주고 번호로 답하게 한다.
    // 답 모양을 "제목: / 위치: / 이유: / 키워드: / --- / 본문" 으로 정해 두면 코드가 줄 단위로 읽기 쉽다 (ParseImport)
    public static class AiManagePrompts
    {
        public const string System =
            "너는 사용자의 공부 자료를 정리해 주는 한국어 공부 관리자다. " +
            "자료에 있는 내용만 정리하고 지어내지 않는다. 코드/명령/영어 용어는 원래 이름 그대로 쓴다. " +
            "정해 준 출력 형식을 정확히 지킨다. 한자나 중국어는 쓰지 않는다.";

        // 답의 첫머리 (LocalLlmService.GenerateAsync 의 prefill)
        public const string Prefill = "제목:";

        // 파일 → 기록 하나로 정리 + 어느 항목에 넣을지
        public static string Import(string fileName, FileText file, string text, IReadOnlyList<TopicModel> candidates,
            IReadOnlyList<string> groups, int maxChars)
        {
            if (text.Length > maxChars)
                text = text.Substring(0, maxChars) + "\n…(생략)";

            var sb = new StringBuilder();
            sb.AppendLine($"[파일] {fileName} ({file.Kind}, {file.Detail})");
            sb.AppendLine("[내용]");
            sb.AppendLine(text);
            sb.AppendLine();
            sb.AppendLine("[내 공부 항목 후보]");
            // 0번 = "맞는 후보 없음". 고를 수 있는 '없음' 이 없으면 모델은 주제가 달라도 아무 번호나 고른다 (7B 로 확인)
            sb.AppendLine("0. 주제가 같은 후보 없음 → 새 항목");
            for (int i = 0; i < candidates.Count; i++)
                sb.AppendLine($"{i + 1}. {candidates[i].FullName}");
            sb.AppendLine();
            sb.AppendLine($"[그룹 목록] {string.Join(", ", groups)}");
            sb.AppendLine();
            sb.AppendLine(
                "이 파일을 내 공부 기록 하나로 정리해. 아래 형식 그대로, 다른 말은 쓰지 마.\n" +
                "제목: (내용을 나타내는 제목, 30자 이내)\n" +
                "위치: (후보 번호 하나. 내용의 주제와 같은 후보가 없으면 0)\n" +
                "새 항목: (위치가 0 일 때만. '그룹 › 항목이름' — 그룹은 그룹 목록에서 그대로 고르고, 항목이름은 주제를 나타내는 짧은 말. 위치가 0 이 아니면 '없음')\n" +
                "이유: (위치를 고른 이유 한 줄)\n" +
                "키워드: (쉼표로 5개 이하)\n" +
                "---\n" +
                "## 핵심 요약\n(3줄 이내)\n" +
                "## 주요 내용\n(목록으로, 자료의 순서대로)\n" +
                "## 복습 포인트\n(2~3개)");
            return sb.ToString();
        }

        // 모델의 답 → ImportPlan. 형식이 조금 어긋나도(굵게 표시, 전각 기호 등) 최대한 읽는다
        public static ImportPlan ParseImport(string output)
        {
            var plan = new ImportPlan();
            string[] lines = output.Replace("\r", string.Empty).Split('\n');
            int bodyStart = -1;

            for (int i = 0; i < lines.Length; i++)
            {
                // "**제목**: …" 처럼 굵게 쓴 경우가 많아서 * 는 모두 지우고 읽는다
                string line = lines[i].Replace("*", string.Empty).Trim();
                if (line.StartsWith("---") || line.StartsWith("#"))
                {
                    bodyStart = line.StartsWith("---") ? i + 1 : i;
                    break;
                }

                string? value;
                if ((value = After(line, "제목")) != null)
                    plan.Title = NoHanzi(value).Trim('"', '\'', '「', '」');
                else if ((value = After(line, "위치")) != null)
                    ReadPlace(plan, value);
                else if ((value = After(line, "새 항목")) != null || (value = After(line, "새항목")) != null)
                {
                    if (value.Length > 0 && !value.StartsWith("없음"))
                        ReadPlace(plan, "새 항목: " + value);
                }
                else if ((value = After(line, "이유")) != null)
                    plan.Reason = NoHanzi(value);
                else if ((value = After(line, "키워드")) != null)
                    plan.Keywords = NoHanzi(value.Length > 0 ? value : ListBelow(lines, i));
            }

            if (bodyStart >= 0)
            {
                // 본문 뒤에 '---' 를 또 쓰고 프롬프트를 되풀이하는 경우가 있다 (작은 모델) → 두 번째 '---' 에서 자른다
                var body = lines.Skip(bodyStart).TakeWhile(l => l.Trim() != "---");
                plan.Body = string.Join("\r\n", body).Trim();
            }
            return plan;
        }

        // "위치: 3", "위치: 3. WPF › MVVM", "위치: 새 항목: WPF › 비동기"
        private static void ReadPlace(ImportPlan plan, string value)
        {
            Match number = Regex.Match(value, @"^\s*(\d+)");
            if (!value.Contains("새") && number.Success)
            {
                plan.CandidateNumber = int.Parse(number.Groups[1].Value);
                return;
            }

            string rest = Regex.Replace(value, @"^.*?새\s*항목\s*[:：\-–]?\s*", string.Empty);
            string[] parts = rest.Split(new[] { '›', '>', '/', '»' }, 2);
            if (parts.Length == 2)
            {
                plan.NewGroup = parts[0].Trim();
                plan.NewTopic = parts[1].Trim().Trim('\'', '"', '.', ')');
            }
            else if (number.Success)
            {
                plan.CandidateNumber = int.Parse(number.Groups[1].Value);
            }
        }

        // Qwen 은 한국어로 쓰다가 가끔 중국어로 넘어간다 ("카테고리에到…分：") → 한 줄 값은 첫 한자에서 자른다
        private static string NoHanzi(string text)
        {
            Match han = Regex.Match(text, @"[\u4E00-\u9FFF\u3400-\u4DBF]");
            return han.Success ? text.Substring(0, han.Index).TrimEnd(' ', ',', '.', ':', '：') : text;
        }

        // "키워드:" 다음 줄들이 "- a", "- b" 목록이면 쉼표로 이어 붙인다
        private static string ListBelow(string[] lines, int index)
        {
            var items = lines.Skip(index + 1)
                .Select(l => l.Trim())
                .TakeWhile(l => l.StartsWith("-") && !l.StartsWith("---"))
                .Select(l => l.TrimStart('-', ' ').Replace("*", string.Empty))
                .Where(l => l.Length > 0)
                .Take(5);
            return string.Join(", ", items);
        }

        // "제목: …" / "제목 : …" / "제목：…" → "…"
        private static string? After(string line, string label)
        {
            if (!line.StartsWith(label))
                return null;
            string rest = line.Substring(label.Length).TrimStart();
            if (rest.StartsWith(":") || rest.StartsWith("："))
                return rest.Substring(1).Trim().Trim('*').Trim();
            return null;
        }
    }
}

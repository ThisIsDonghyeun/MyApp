using MyApp.Models;
using System.Text.RegularExpressions;

namespace MyApp.Core
{
    // 공부 기록 찾기 (AI 도우미의 "R" = Retrieval).
    //
    // 언어 모델은 내 기록을 모른다 → 질문과 가까운 기록을 먼저 찾아서 프롬프트에 같이 넣어 준다 (RAG).
    // 찾는 방법은 검색 엔진의 고전 BM25:
    //   점수 = Σ (그 단어가 드문 정도 IDF) × (이 기록에 자주 나오는 정도, 길이 보정)
    //
    // 한국어는 "비동기로", "비동기는" 처럼 조사가 붙으므로 단어 대신 **글자 두 개씩(바이그램)** 으로 자른다.
    //   "비동기로" → 비동, 동기, 기로   /  "비동기는" → 비동, 동기, 기는   → 비동 · 동기 가 겹친다
    // 영어/숫자는 단어 그대로 (async, mvvm, 3d …)
    // 바이그램으로도 놓치는 활용형("멈추게" ↔ "멈춤")을 위해 한 글자 토큰도 넣되 점수는 낮게(UnigramWeight)
    public static class StudySearch
    {
        private const double K1 = 1.2;   // 같은 말이 여러 번 나올 때 점수가 얼마나 더 오를지
        private const double B = 0.75;   // 긴 기록을 얼마나 깎을지
        private const double UnigramWeight = 0.3;

        private static readonly Regex WordPattern = new Regex(@"[\p{L}\p{N}#+]+", RegexOptions.Compiled);

        // 질문(자연어) → 가까운 기록 top 개. extraWords: AI 가 넓혀 준 검색어 (없어도 됨)
        // unigrams: 한 글자 토큰도 쓸지. 짧은 질문에는 도움이 되지만(활용형), 긴 글(파일 내용)을 질문으로 쓰면
        //           한 글자 우연 일치가 쌓여 상관없는 기록이 올라온다 → SuggestTopics 는 끈다
        public static List<AiHit> Search(IReadOnlyList<EntryModel> entries, string query, IEnumerable<string>? extraWords, int top,
            long excludeId = 0, bool unigrams = true)
        {
            var queryWords = Words(query).ToList();
            if (extraWords != null)
                queryWords.AddRange(extraWords.SelectMany(Words));

            List<string> queryTokens = queryWords.SelectMany(Tokens).Where(t => unigrams || t.Length > 1).Distinct().ToList();
            if (queryTokens.Count == 0 || entries.Count == 0)
                return new List<AiHit>();

            // 기록마다 토큰 → 개수 (제목과 항목 이름은 두 번 넣어 무게를 더 준다)
            var docs = entries.Where(e => e.Id != excludeId).Select(e => (Entry: e, Counts: Count(DocTokens(e)))).ToList();
            if (docs.Count == 0)
                return new List<AiHit>();

            double avgLength = docs.Average(d => d.Counts.Total);

            // IDF: 많은 기록에 나오는 말("하는", "에서")은 낮게, 드문 말("바이그", "async")은 높게
            var idf = new Dictionary<string, double>();
            foreach (string token in queryTokens)
            {
                int df = docs.Count(d => d.Counts.Map.ContainsKey(token));
                idf[token] = Math.Log(1 + (docs.Count - df + 0.5) / (df + 0.5));
            }

            var hits = new List<AiHit>();
            foreach ((EntryModel entry, (Dictionary<string, int> map, int total)) in docs)
            {
                double score = 0;
                foreach (string token in queryTokens)
                {
                    if (!map.TryGetValue(token, out int tf))
                        continue;
                    double norm = tf * (K1 + 1) / (tf + K1 * (1 - B + B * total / avgLength));
                    double weight = token.Length == 1 ? UnigramWeight : 1.0;
                    score += weight * idf[token] * norm;
                }

                if (score <= 0)
                    continue;

                string text = FullText(entry).ToLowerInvariant();
                hits.Add(new AiHit
                {
                    Entry = entry,
                    Score = score,
                    Matched = queryWords.Select(w => w.ToLowerInvariant()).Where(w => Appears(w, text)).Distinct().ToList(),
                });
            }

            // 1등의 15% 도 안 되는 결과는 우연히 한두 글자 겹친 것 → 버린다
            double best = hits.Count > 0 ? hits.Max(h => h.Score) : 0;
            return hits.Where(h => h.Score >= best * 0.15).OrderByDescending(h => h.Score).Take(top).ToList();
        }

        // 이 기록과 내용이 가까운 다른 기록 (기록 자체를 질문처럼 써서 찾는다)
        public static List<AiHit> Related(IReadOnlyList<EntryModel> entries, EntryModel target, int top)
        {
            string body = target.Content.Length > 600 ? target.Content.Substring(0, 600) : target.Content;
            string query = $"{target.Title} {target.Title} {body}";
            return Search(entries, query, null, top, excludeId: target.Id);
        }

        // AI 공부 관리: 가져온 파일 글이 어느 항목(Topic)에 어울리는지 (모델 없이 바로)
        //   ① 파일 앞부분을 질문처럼 써서 기록을 찾고(BM25) ② 항목별로 위쪽 3개 기록 점수를 더한다
        //   ③ 항목 이름이 파일에 그대로 나오면 덤 (기록이 아직 없는 항목도 찾을 수 있게)
        public static List<TopicSuggestion> SuggestTopics(IReadOnlyList<EntryModel> entries, IReadOnlyList<TopicModel> topics,
            string title, string text, int top)
        {
            string body = text.Length > 1500 ? text.Substring(0, 1500) : text;
            List<AiHit> hits = Search(entries, $"{title} {title} {body}", null, 40, unigrams: false);

            string lower = $"{title} {text}".ToLowerInvariant();
            var list = new List<TopicSuggestion>();
            foreach (TopicModel topic in topics)
            {
                List<AiHit> mine = hits.Where(h => h.Entry.TopicId == topic.Id).Take(3).ToList();
                double score = mine.Sum(h => h.Score);

                // "기본" 처럼 흔한 이름이나 한 글자 이름은 덤을 주지 않는다
                string name = topic.Name.ToLowerInvariant();
                bool nameInText = name.Length >= 2 && name != MenuCatalog.DefaultTopicName && lower.Contains(name);
                if (nameInText)
                    score += 3;

                // 우연히 한두 글자 겹친 정도(점수 1 미만)는 추천하지 않는다 → 맞는 항목이 없으면 새 항목 제안으로
                if (score < 1.0)
                    continue;

                list.Add(new TopicSuggestion
                {
                    Topic = topic,
                    Score = score,
                    Reason = nameInText ? "항목 이름이 파일에 나옴" : $"비슷한 기록 {mine.Count}개",
                    Examples = mine.Select(h => h.Entry.Title).ToList(),
                });
            }

            return list.OrderByDescending(t => t.Score).Take(top).ToList();
        }

        // ── 글 → 토큰 ──

        public static IEnumerable<string> Words(string text) =>
            WordPattern.Matches(text ?? string.Empty).Select(m => m.Value);

        // 단어 하나 → 검색 토큰 (한글이 있으면 바이그램, 아니면 소문자 단어)
        public static IEnumerable<string> Tokens(string word)
        {
            string w = word.ToLowerInvariant();
            if (!w.Any(IsHangul))
            {
                if (w.Length >= 2)
                    yield return w;
                yield break;
            }

            if (w.Length == 1)
            {
                yield return w;
                yield break;
            }

            for (int i = 0; i < w.Length - 1; i++)
                yield return w.Substring(i, 2);

            foreach (char c in w.Where(IsHangul))
                yield return c.ToString();
        }

        // "겹친 말" 표시용: 단어 그대로, 또는 조사 한 글자를 뗀 형태("비동기로" → "비동기")가 기록에 있는지
        private static bool Appears(string word, string text)
        {
            if (word.Length < 2)
                return false;
            if (text.Contains(word))
                return true;
            return word.Length >= 3 && IsHangul(word[^1]) && text.Contains(word[..^1]);
        }

        private static bool IsHangul(char c) => c >= '가' && c <= '힣';

        private static string FullText(EntryModel e) => $"{e.GroupName} {e.TopicName} {e.Title} {e.Content} {e.Description}";

        private static IEnumerable<string> DocTokens(EntryModel e)
        {
            string text = $"{e.Title} {e.Title} {e.TopicName} {e.TopicName} {e.GroupName} {e.Content} {e.Description}";
            return Words(text).SelectMany(Tokens);
        }

        private static (Dictionary<string, int> Map, int Total) Count(IEnumerable<string> tokens)
        {
            var map = new Dictionary<string, int>();
            int total = 0;
            foreach (string t in tokens)
            {
                map[t] = map.GetValueOrDefault(t) + 1;
                total++;
            }
            return (map, total);
        }
    }
}

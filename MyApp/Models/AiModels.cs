namespace MyApp.Models
{
    // 받을 수 있는 언어 모델 (HuggingFace 의 GGUF 파일 하나)
    //  - GGUF: llama.cpp 가 읽는 모델 파일 형식. 가중치 + 토크나이저 + 채팅 틀이 한 파일에 들어 있다
    //  - Q4_K_M: 숫자를 4비트 정도로 줄인(양자화) 버전. 원본(16비트)보다 4배 작고 품질은 조금만 떨어진다
    public class AiModelPreset
    {
        public string Name { get; init; } = string.Empty;
        public string FileName { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public long Bytes { get; init; }
        public string Note { get; init; } = string.Empty;

        // HuggingFace 화면과 같게 1GB = 10억 바이트
        public string SizeText => $"{Bytes / 1e9:0.0}GB";
        public string ButtonText => $"{Name} 받기 ({SizeText})";
    }

    // 모델 파일 / 메모리 상태 (상단 모델 카드에 표시)
    public enum AiModelState
    {
        Missing,      // 파일 없음 → [받기]
        Downloading,  // 받는 중
        OnDisk,       // 파일 있음, 아직 메모리에 안 올림 (처음 쓸 때 자동으로 올림)
        Loading,      // 메모리에 올리는 중
        Ready,        // 바로 쓸 수 있음
        Error,
    }

    // AI 도우미가 하는 일
    public enum AiTask
    {
        Answer,   // 질문에 답 (찾은 기록 근거)
        Summary,  // 요약
        Explain,  // 개념 다시 설명
        Quiz,     // 복습 문제
        Related,  // 관련 기록 연결
        Deeper,   // 심화 개념
    }

    // 검색 결과 한 줄 (기록 + 점수 + 겹친 단어)
    public class AiHit
    {
        public EntryModel Entry { get; init; } = new EntryModel();
        public double Score { get; init; }
        public List<string> Matched { get; init; } = new List<string>();

        // 답의 근거로 쓸 때 붙이는 번호 [1], [2] …
        public int Ref { get; set; }

        public string RefText => Ref > 0 ? $"[{Ref}]" : string.Empty;
        public string MatchedText => Matched.Count > 0 ? "겹친 말: " + string.Join(", ", Matched.Take(6)) : string.Empty;
    }

    // AI 공부 관리: 가져온 파일이 들어갈 만한 항목 (BM25 점수)
    public class TopicSuggestion
    {
        public TopicModel Topic { get; init; } = new TopicModel();
        public double Score { get; init; }
        public string Reason { get; init; } = string.Empty;
        public List<string> Examples { get; init; } = new List<string>();

        public string Text => $"{Topic.FullName} · {Reason}";
        public string ExamplesText => Examples.Count > 0 ? "비슷한 기록: " + string.Join(", ", Examples) : Reason;
    }

    // AI 공부 관리: 모델이 정해 준 정리 결과 (AiManagePrompts.ParseImport)
    public class ImportPlan
    {
        public string Title { get; set; } = string.Empty;
        public int CandidateNumber { get; set; }       // 후보 번호 (1부터). 0 = 없음
        public string NewGroup { get; set; } = string.Empty;   // 새 항목 제안 (그룹 › 이름)
        public string NewTopic { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Keywords { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;     // Markdown 정리 노트
    }
}

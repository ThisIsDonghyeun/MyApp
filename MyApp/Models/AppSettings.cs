using System.Text.Json.Serialization;

namespace MyApp.Models
{
    // settings.json 에 저장되는 설정 전체
    public class AppSettings
    {
        public ThemeSettings Theme { get; set; } = new ThemeSettings();

        public WeatherSettings Weather { get; set; } = new WeatherSettings();

        public StockSettings Stocks { get; set; } = new StockSettings();

        public SecuritySettings Security { get; set; } = new SecuritySettings();

        public GitSettings Git { get; set; } = new GitSettings();

        public AiSettings Ai { get; set; } = new AiSettings();

        public WindowSettings Window { get; set; } = new WindowSettings();
    }

    // 창 설정: 투명도, Lite Mode (검색 → 기록 + AI 도우미만 보이는 작은 창)
    public class WindowSettings
    {
        // 창 불투명도 (1 = 불투명, 0.3 = 많이 비침). 너무 낮으면 창을 못 찾으니 0.3 아래로는 안 내려간다
        public double Opacity { get; set; } = 1.0;

        // 마지막에 Lite Mode였으면 다음 실행도 Lite Mode로
        public bool CompactMode { get; set; }

        // Lite Mode 창 크기 / 위치 (0 = 자동: 화면 넓이의 1/5 크기, 오른쪽 아래)
        public double CompactWidth { get; set; }
        public double CompactHeight { get; set; }
        public double CompactLeft { get; set; }
        public double CompactTop { get; set; }
    }

    // AI 공부 도우미 (LLamaSharp, PC 안에서 직접 돌리는 언어 모델)
    public class AiSettings
    {
        // 쓸 모델 파일(GGUF) 경로. 비어 있으면 기본 모델(Qwen2.5 7B)을 앱 폴더 Models 에서 찾는다
        public string ModelFile { get; set; } = string.Empty;

        // 한 번에 다룰 수 있는 토큰 수 (질문 + 기록 + 답). 클수록 메모리를 더 씀
        public int ContextSize { get; set; } = 4096;

        // 계산에 쓸 CPU 스레드 수 (0 = 자동)
        public int Threads { get; set; }

        // 답의 최대 길이 (토큰)
        public int MaxAnswerTokens { get; set; } = 700;

        // 질문에 근거로 넣을 기록 글자 수 합계. CPU 에서는 프롬프트가 길수록 답이 늦게 시작된다
        public int MaxRecordChars { get; set; } = 2400;

        // AI 공부 관리: 파일 내용을 모델에게 보여 줄 글자 수 (한국어는 대략 1~1.5자 = 1토큰, 문맥 4096 안에 답까지 들어가게)
        public int MaxImportChars { get; set; } = 2800;

        // AI 공부 관리: 정리 노트의 최대 길이 (토큰)
        public int MaxImportTokens { get; set; } = 900;
    }

    // 형상 관리 (Git) 설정
    public class GitSettings
    {
        // 관리할 저장소 폴더. 비어 있으면 실행 파일 위쪽에서 .git / .sln 폴더를 찾아 자동으로
        public string RepoPath { get; set; } = string.Empty;

        // 상단 바 상태를 몇 분마다 새로 볼지
        public int RefreshMinutes { get; set; } = 1;
    }

    // 색상/테마 설정
    public class ThemeSettings
    {
        public string PrimaryColor { get; set; } = "#673AB7";
        public string SecondaryColor { get; set; } = "#9C27B0";
        public bool IsDark { get; set; }

        // 메뉴(상단 바 / 사이드 메뉴) 디자인 스타일
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public DesignStyle DesignStyle { get; set; } = DesignStyle.Glassmorphism;
    }

    // 디자인 스타일 = Themes/Styles/<이름>.xaml
    public enum DesignStyle
    {
        Normal,
        Glassmorphism,
        Neumorphism,
        Claymorphism,
        Minimalism,
    }

    // 날씨 설정
    public class WeatherSettings
    {
        public WeatherLocation Location { get; set; } = new WeatherLocation();

        // 몇 분마다 새로 받을지
        public int RefreshMinutes { get; set; } = 10;
    }

    // 미국 주식 설정
    public class StockSettings
    {
        // 보여줄 티커 (위젯에 이 순서대로)
        public List<string> Symbols { get; set; } = new List<string> { "AAPL", "MSFT", "NVDA" };

        // 몇 분마다 새로 받을지
        public int RefreshMinutes { get; set; } = 5;
    }

    // 로그인 비밀번호 (해시로만 저장. 비어 있으면 기본 비밀번호 사용)
    public class SecuritySettings
    {
        public string PasswordHash { get; set; } = string.Empty;
        public string PasswordSalt { get; set; } = string.Empty;
    }
}

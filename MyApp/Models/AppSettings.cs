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

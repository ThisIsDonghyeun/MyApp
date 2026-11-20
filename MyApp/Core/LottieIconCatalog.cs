using MyApp.Models;

namespace MyApp.Core
{
    // 메뉴(탭)에 입힐 수 있는 Lottie 아이콘 목록 (Assets/Lottie/Menu/<Key>.json).
    // 새 아이콘 파일을 넣으면 여기에 한 줄 추가. Category 순서대로 고르기 팝업에 묶여서 나온다.
    public static class LottieIconCatalog
    {
        public static readonly IReadOnlyList<LottieIconInfo> All = new List<LottieIconInfo>
        {
            // 장비
            new("gear", "기어", "장비"),
            new("robotarm", "로봇 암", "장비"),
            new("conveyor", "컨베이어", "장비"),
            new("nozzle", "픽업 노즐", "장비"),
            new("chip", "칩", "장비"),
            new("sensor", "센서", "장비"),
            new("fan", "팬 / 쿨링", "장비"),
            new("wrench", "정비", "장비"),
            new("hw", "하드웨어", "장비"),
            new("htr", "HTR", "장비"),

            // 환경안전
            new("warning", "경고", "환경안전"),
            new("helmet", "안전모", "환경안전"),
            new("shield", "보호 / 인증", "환경안전"),
            new("fire", "화재", "환경안전"),
            new("leaf", "환경", "환경안전"),
            new("drop", "용수 / 케미컬", "환경안전"),

            // 공부
            new("book", "책", "공부"),
            new("pencil", "필기", "공부"),
            new("bulb", "아이디어", "공부"),
            new("gradcap", "학습", "공부"),
            new("note", "메모", "공부"),
            new("flask", "실험", "공부"),
            new("knowledge", "지식", "공부"),

            // 개발
            new("code", "코드", "개발"),
            new("terminal", "터미널", "개발"),
            new("bug", "버그", "개발"),
            new("database", "데이터베이스", "개발"),
            new("cloud", "클라우드", "개발"),
            new("branch", "Git 브랜치", "개발"),
            new("wpf", "WPF", "개발"),
            new("arc", "아키텍처", "개발"),

            // 일반
            new("star", "즐겨찾기", "일반"),
            new("folder", "폴더", "일반"),
            new("calendar", "일정", "일반"),
            new("home", "홈", "일반"),
            new("chat", "대화", "일반"),
            new("private", "개인", "일반"),
            new("stats", "통계", "일반"),
            new("settings", "설정", "일반"),
        };

        public static LottieIconInfo? Find(string? key) => All.FirstOrDefault(i => i.Key == key);
    }
}

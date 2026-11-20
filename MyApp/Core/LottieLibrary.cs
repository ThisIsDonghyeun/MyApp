using MyApp.Models;

namespace MyApp.Core
{
    // 앱에 들어 있는 Lottie 애니메이션 전체 목록 (UI Assets → Lottie 갤러리에서 사용).
    //   - 상태: Assets/Lottie/*.json (로딩, 비어 있음, 완료)
    //   - FX:   Assets/Lottie/Fx/*.json  ← tools/lottie/gen_fx.py 로 만든 컬러 애니메이션
    //   - 메뉴 아이콘: Assets/Lottie/Menu/*.json (LottieIconCatalog, 흰 선이라 색 바탕 위에서)
    // XAML 에서는 Themes/UiAssets/Lottie.xaml 의 키로 바로 쓴다:  ResourcePath="{StaticResource Lottie.Fx.success_check}"
    public static class LottieLibrary
    {
        public const string MenuCategory = "메뉴 아이콘";

        private const string Root = "pack://application:,,,/MyApp;component/Assets/Lottie/";

        // 새 FX 를 만들면 gen_fx.py 가 출력하는 줄을 여기에 붙여 넣는다
        private static readonly (string Key, string Name, string Category, string Hint)[] Fx =
        {
            ("spinner_arc", "스피너", "로딩", "불러오는 중 (작은 영역)"),
            ("dots_bounce", "점 튀기기", "로딩", "처리 중 (버튼 안 / 줄 안)"),
            ("bars_wave", "막대 물결", "로딩", "음성 / 데이터 수신 중"),
            ("pulse_ring", "퍼지는 링", "로딩", "연결 / 검색 / 위치 찾는 중"),
            ("orbit_dots", "궤도", "로딩", "동기화 / 연결 대기"),
            ("progress_done", "진행 → 완료", "로딩", "업로드 / 저장 진행 후 완료"),
            ("success_check", "성공", "피드백", "저장 / 등록 완료"),
            ("error_cross", "실패", "피드백", "오류 / 실패 안내"),
            ("warning_alert", "경고", "피드백", "주의 / 확인 필요"),
            ("info_bubble", "안내", "피드백", "도움말 / 정보"),
            ("heart_like", "좋아요", "피드백", "좋아요 / 즐겨찾기 누를 때"),
            ("star_rating", "별점", "피드백", "평가 / 중요 표시"),
            ("confetti", "축하", "피드백", "목표 달성 / 첫 등록"),
            ("bell_ring", "알림 종", "인터랙션", "새 알림 도착"),
            ("upload_cloud", "업로드", "인터랙션", "파일 올리는 중"),
            ("download_tray", "다운로드", "인터랙션", "내려받는 중 / 저장"),
            ("sync_rotate", "동기화", "인터랙션", "동기화 / 새로고침"),
            ("search_scan", "검색", "인터랙션", "찾는 중 / 결과 없음"),
            ("paper_plane", "보내기", "인터랙션", "메일 / 메시지 전송"),
            ("trash_delete", "삭제", "인터랙션", "삭제 / 비우기"),
            ("lock_unlock", "잠금 해제", "인터랙션", "로그인 / 권한 열림"),
            ("toggle_switch", "스위치", "인터랙션", "켜기 / 끄기"),
            ("wifi_signal", "신호", "인터랙션", "네트워크 / 연결 상태"),
            ("battery_charge", "충전", "인터랙션", "충전 / 용량 / 진행"),
            ("chat_typing", "입력 중", "인터랙션", "상대가 입력 중"),
            ("rocket_launch", "출발", "인터랙션", "시작 / 배포 / 업그레이드"),
            ("hourglass", "모래시계", "인터랙션", "대기 / 예약 / 시간"),
            ("checklist", "체크리스트", "인터랙션", "할 일 완료 / 단계 진행"),
        };

        public static readonly IReadOnlyList<LottieAssetInfo> All = Build();

        private static List<LottieAssetInfo> Build()
        {
            var list = new List<LottieAssetInfo>
            {
                new("loading", "로딩 (기본)", "로딩", "작업 스레드가 일하는 동안 (상단 바)", Root + "loading.json", "LottieLoading", false),
                new("empty", "비어 있음", "피드백", "목록 / 검색 결과가 없을 때", Root + "empty.json", "LottieEmpty", false),
                new("success", "완료 (기본)", "피드백", "저장 완료 팝업", Root + "success.json", "LottieSuccess", false),
            };

            list.AddRange(Fx.Select(f => new LottieAssetInfo(f.Key, f.Name, f.Category, f.Hint, $"{Root}Fx/{f.Key}.json", $"Lottie.Fx.{f.Key}", false)));

            list.AddRange(LottieIconCatalog.All.Select(i => new LottieAssetInfo(
                i.Key, i.Name, MenuCategory, $"메뉴 아이콘 · {i.Category}", i.IconPath, null, true)));

            return list;
        }
    }
}

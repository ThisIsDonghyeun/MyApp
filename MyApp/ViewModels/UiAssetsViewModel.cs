using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LottieSharp.WPF;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace MyApp.ViewModels
{
    // UI Assets 화면: 직접 디자인한 에셋을 실물로 보고, 상태를 바꿔 보고, XAML 을 복사하는 카탈로그.
    //
    // 에셋 자체는 Themes/UiAssets/*.xaml (어느 화면에서든 Style 키로 사용),
    // 샘플 배치는 Views/UiAssets/Ui*Section.xaml. ViewModel 은 구역 전환 / Lottie 갤러리 / 시험용 상태만 맡는다.
    public partial class UiAssetsViewModel : PageViewModelBase
    {
        public const string AllCategory = "전체";

        // ── 구역 (위쪽 세그먼트 = 메뉴와 같은 목록) ──
        public List<UiSectionItem> SectionItems { get; } =
            MenuCatalog.UiAssetItems.Select(i => new UiSectionItem(i.Section, i.Title, i.SubTitle)).ToList();

        [ObservableProperty]
        private UiSectionItem _selectedSection;

        public UiAssetSection Section => SelectedSection.Section;

        [ObservableProperty]
        private string _subTitle = string.Empty;

        // ── Lottie 갤러리 ──
        public ObservableCollection<LottieAssetInfo> LottieItems { get; } = new ObservableCollection<LottieAssetInfo>();

        public List<string> LottieCategories { get; }

        [ObservableProperty]
        private string _selectedLottieCategory = AllCategory;

        [ObservableProperty]
        private string _lottieFilter = string.Empty;

        [ObservableProperty]
        private LottieAssetInfo _selectedLottie;

        // 크게 보기 설정 (바뀌면 Preview 를 새로 만들어 처음부터 재생)
        [ObservableProperty]
        private bool _playOnce;

        [ObservableProperty]
        private bool _reverse;

        [ObservableProperty]
        private double _previewSize = 180;

        public List<PreviewStage> Stages { get; } = new List<PreviewStage>
        {
            new("밝게", new SolidColorBrush(Color.FromRgb(0xF4, 0xF5, 0xF8))),
            new("어둡게", new SolidColorBrush(Color.FromRgb(0x1B, 0x1D, 0x24))),
            new("테마색", null),
            new("체크", null, true),
        };

        [ObservableProperty]
        private PreviewStage _selectedStage;

        // 크게 보기에 띄울 것 (새 객체 = 새 LottieAnimationView = 처음부터 재생)
        [ObservableProperty]
        private LottiePreview? _preview;

        // ── 시험용 상태 (처리 중 버튼 / 덮개 / 진행) ──
        [ObservableProperty]
        private bool _isDemoBusy;

        [ObservableProperty]
        private double _demoProgress = 64;

        private readonly List<LottieAssetInfo> _allLottie = LottieLibrary.All.ToList();

        public UiAssetsViewModel(PageRequest request)
        {
            Title = "UI Assets";

            LottieCategories = new List<string> { AllCategory };
            LottieCategories.AddRange(_allLottie.Select(l => l.Category).Distinct());

            _selectedSection = SectionItems.First(s => s.Section == request.Section);
            _selectedStage = Stages[0];
            _selectedLottie = _allLottie.First(l => l.Category != LottieLibrary.MenuCategory && l.Key == "success_check");
            ApplyLottieFilter();
            RebuildPreview();
            UpdateSubTitle();
        }

        partial void OnSelectedSectionChanged(UiSectionItem value)
        {
            OnPropertyChanged(nameof(Section));
            UpdateSubTitle();
        }

        partial void OnSelectedLottieCategoryChanged(string value) => ApplyLottieFilter();

        partial void OnLottieFilterChanged(string value) => ApplyLottieFilter();

        partial void OnSelectedLottieChanged(LottieAssetInfo value)
        {
            // 흰 선 아이콘은 테마색 바탕에서 봐야 보인다
            if (value != null && value.OnColor && SelectedStage.Name == "밝게")
                SelectedStage = Stages[2];
            RebuildPreview();
        }

        partial void OnPlayOnceChanged(bool value) => RebuildPreview();

        partial void OnReverseChanged(bool value) => RebuildPreview();

        private void ApplyLottieFilter()
        {
            string query = LottieFilter.Trim();
            LottieItems.Clear();
            foreach (LottieAssetInfo item in _allLottie.Where(l =>
                         (SelectedLottieCategory == AllCategory || l.Category == SelectedLottieCategory) &&
                         (query.Length == 0 || l.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                                            || l.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
                                            || l.Hint.Contains(query, StringComparison.OrdinalIgnoreCase))))
            {
                LottieItems.Add(item);
            }
        }

        private void RebuildPreview()
        {
            if (SelectedLottie == null)
                return;
            Preview = new LottiePreview(SelectedLottie, PlayOnce ? 0 : -1, Reverse ? RepeatMode.Reverse : RepeatMode.Restart);
        }

        // [다시 재생]
        [RelayCommand]
        private void Replay() => RebuildPreview();

        private void UpdateSubTitle()
        {
            SubTitle = Section switch
            {
                UiAssetSection.Lottie => $"Lottie {_allLottie.Count}개 · 마우스를 올리면 재생, 누르면 크게 보기 (한 번 / 반복 / 되감기 / 배경)",
                UiAssetSection.LottieKit => "Lottie 를 바로 쓰는 부품 · Tag 에 애니메이션만 넣으면 됨",
                UiAssetSection.Motion => "Style 하나로 붙이는 Storyboard 효과 + 시간차 조합",
                UiAssetSection.Buttons => "색 / 크기 / 아이콘 / 처리 중 상태를 속성으로 바꾸는 버튼",
                UiAssetSection.Selection => "스위치 · 체크박스 · 라디오 · 선택 카드 · 세그먼트 · 탭 · 칩 · 색",
                UiAssetSection.Inputs => "MaterialDesign 입력 기능(지우기 · 안내 · 글자 수 · 오류)을 그대로 쓰는 입력칸",
                UiAssetSection.Progress => "슬라이더 · 진행 바 · 원형 진행 · 로딩 표시",
                UiAssetSection.Feedback => "알림 배너 · 토스트 · 배지 · 태그 · 아바타 · 스켈레톤 · 툴팁",
                _ => "카드 (떠오르기 · 유리 · 그라데이션 · 뉴모피즘 · 숫자 · 기능 소개 · 놓기 영역)",
            };
        }

        // 2초 동안 "처리 중" (버튼 IsBusy, 덮개 등을 실제로 확인)
        [RelayCommand]
        private async Task SimulateBusy()
        {
            if (IsDemoBusy)
                return;
            IsDemoBusy = true;
            await Task.Delay(2000);
            IsDemoBusy = false;
            Host.Toast.Enqueue("처리가 끝났습니다");
        }

        // 화면 아래 토스트 (앱 공용 Snackbar)
        [RelayCommand]
        private void ShowToast(string? message) => Host.Toast.Enqueue(string.IsNullOrEmpty(message) ? "알림 메시지입니다" : message);

        // [복사] : 카드의 XAML 예시를 클립보드로
        [RelayCommand]
        private void CopyXaml(string? xaml)
        {
            if (string.IsNullOrEmpty(xaml))
                return;
            try
            {
                Clipboard.SetText(xaml);
                Host.Toast.Enqueue("XAML 을 복사했습니다");
            }
            catch (Exception ex)
            {
                Host.Log.Error("UiAssets", "클립보드 복사 실패", ex);
            }
        }
    }

    public record UiSectionItem(UiAssetSection Section, string Title, string SubTitle);

    // 크게 보기 무대 배경. Brush 가 null 이면 테마색(Primary) 또는 체크무늬
    public record PreviewStage(string Name, Brush? Brush, bool IsChecker = false);

    // 크게 보기 한 번 (값이 바뀔 때마다 새로 만든다)
    public record LottiePreview(LottieAssetInfo Info, int RepeatCount, RepeatMode Mode);
}

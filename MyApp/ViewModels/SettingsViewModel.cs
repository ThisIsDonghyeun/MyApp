using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Windows.Media;

namespace MyApp.ViewModels
{
    // 설정 화면
    //  - 테마 색: 바꾸는 즉시 미리보기, [저장]을 눌러야 다음 실행에도 유지된다.
    //  - 날씨: 지역 검색/선택, 업데이트 간격 (WeatherSettingsEditor)
    //  - 미국 주식: 티커 목록, 업데이트 간격 (StockSettingsEditor)
    public partial class SettingsViewModel : PageViewModelBase
    {
        [ObservableProperty]
        private Color _primaryColor;

        [ObservableProperty]
        private Color _secondaryColor;

        [ObservableProperty]
        private bool _isDark;

        // 메뉴 디자인 스타일 (Normal / 글래스모피즘 / 뉴모피즘 / 클레이모피즘 / 미니멀리즘)
        [ObservableProperty]
        private DesignStyleOption? _selectedDesignStyle;

        public List<DesignStyleOption> DesignStyles { get; } = DesignStyleOption.CreateAll();

        [ObservableProperty]
        private bool _hasUnsavedChanges;

        public List<ColorPreset> Presets { get; } = ColorPreset.CreateDefaults();

        // 날씨 지역 / 업데이트 간격
        public WeatherSettingsEditor Weather { get; } = new WeatherSettingsEditor();

        // 미국 주식 티커 / 업데이트 간격
        public StockSettingsEditor Stocks { get; } = new StockSettingsEditor();

        // 로그인 비밀번호 변경
        public PasswordChangeEditor Password { get; } = new PasswordChangeEditor();

        // 값을 한꺼번에 채우는 동안은 미리보기를 잠시 끈다
        public bool IsPreviewPaused { get; private set; }

        public SettingsViewModel()
        {
            Title = "설정";
            LoadFrom(Host.Settings.Current.Theme);
            HasUnsavedChanges = false;
        }

        partial void OnPrimaryColorChanged(Color value) => Preview();

        partial void OnSecondaryColorChanged(Color value) => Preview();

        partial void OnIsDarkChanged(bool value) => Preview();

        partial void OnSelectedDesignStyleChanged(DesignStyleOption? value) => Preview();

        private void Preview()
        {
            if (IsPreviewPaused)
                return;

            Host.Theme.Apply(ToSettings());
            HasUnsavedChanges = true;
        }

        private void LoadFrom(ThemeSettings theme)
        {
            IsPreviewPaused = true;
            PrimaryColor = ThemeService.ToColor(theme.PrimaryColor, Colors.MediumPurple);
            SecondaryColor = ThemeService.ToColor(theme.SecondaryColor, Colors.Purple);
            IsDark = theme.IsDark;
            SelectedDesignStyle = DesignStyles.FirstOrDefault(o => o.Style == theme.DesignStyle) ?? DesignStyles[0];
            IsPreviewPaused = false;
            Preview();
        }

        private ThemeSettings ToSettings()
        {
            return new ThemeSettings
            {
                PrimaryColor = ThemeService.ToHex(PrimaryColor),
                SecondaryColor = ThemeService.ToHex(SecondaryColor),
                IsDark = IsDark,
                DesignStyle = SelectedDesignStyle?.Style ?? DesignStyle.Glassmorphism,
            };
        }

        [RelayCommand]
        private void ApplyPreset(ColorPreset preset)
        {
            IsPreviewPaused = true;
            PrimaryColor = preset.Primary;
            SecondaryColor = preset.Secondary;
            IsPreviewPaused = false;
            Preview();
        }

        [RelayCommand]
        private void Save()
        {
            Host.Settings.Current.Theme = ToSettings();
            Host.Settings.Save();
            Host.Log.Write("Settings", $"테마 저장: Primary {Host.Settings.Current.Theme.PrimaryColor}, Secondary {Host.Settings.Current.Theme.SecondaryColor}, 다크 {IsDark}, 스타일 {SelectedDesignStyle?.Name}");
            HasUnsavedChanges = false;
            Host.Toast.Enqueue("설정을 저장했습니다");
        }

        // 저장된 값으로 되돌리기
        [RelayCommand]
        private void Revert()
        {
            LoadFrom(Host.Settings.Current.Theme);
            HasUnsavedChanges = false;
        }

        // 처음 기본 색으로
        [RelayCommand]
        private void ResetToDefault()
        {
            LoadFrom(new ThemeSettings());
        }

        // 저장하지 않고 화면을 나가면 원래 색으로 돌려놓는다
        public override void OnLeave()
        {
            if (HasUnsavedChanges)
                Host.Theme.Apply(Host.Settings.Current.Theme);
        }
    }

    // 디자인 스타일 선택지 (설정 화면 칩)
    public class DesignStyleOption
    {
        public DesignStyle Style { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;

        public static List<DesignStyleOption> CreateAll()
        {
            return new List<DesignStyleOption>
            {
                new DesignStyleOption { Style = DesignStyle.Normal, Name = "Normal", Description = "꽉 찬 테마 색 상단 바와 사이드 메뉴 (처음 디자인)" },
                new DesignStyleOption { Style = DesignStyle.Glassmorphism, Name = "글래스모피즘", Description = "테마 색이 비치는 반투명 유리 + 흐릿한 배경" },
                new DesignStyleOption { Style = DesignStyle.Neumorphism, Name = "뉴모피즘", Description = "바탕과 같은 색이 부드럽게 튀어나온 면 (밝은/어두운 그림자)" },
                new DesignStyleOption { Style = DesignStyle.Claymorphism, Name = "클레이모피즘", Description = "점토처럼 통통하고 둥근 파스텔 면 + 색 그림자" },
                new DesignStyleOption { Style = DesignStyle.Minimalism, Name = "미니멀리즘", Description = "장식 없이 평평한 면과 얇은 구분선" },
            };
        }
    }

    // 미리 만들어 둔 색 조합
    public class ColorPreset
    {
        public string Name { get; init; } = string.Empty;
        public Color Primary { get; init; }
        public Color Secondary { get; init; }

        public SolidColorBrush PrimaryBrush => new SolidColorBrush(Primary);
        public SolidColorBrush SecondaryBrush => new SolidColorBrush(Secondary);

        public static List<ColorPreset> CreateDefaults()
        {
            return new List<ColorPreset>
            {
                Create("Deep Purple", "#673AB7", "#9C27B0"),
                Create("Indigo", "#3F51B5", "#FF4081"),
                Create("Ocean", "#0277BD", "#00BFA5"),
                Create("Forest", "#2E7D32", "#FFB300"),
                Create("Sunset", "#E65100", "#AD1457"),
                Create("Slate", "#455A64", "#26A69A"),
                Create("Rose", "#C2185B", "#7C4DFF"),
                Create("Mono", "#212121", "#FF6E40"),
            };
        }

        private static ColorPreset Create(string name, string primary, string secondary)
        {
            return new ColorPreset
            {
                Name = name,
                Primary = ThemeService.ToColor(primary, Colors.Gray),
                Secondary = ThemeService.ToColor(secondary, Colors.Gray),
            };
        }
    }
}

using MaterialDesignThemes.Wpf;
using MyApp.Models;
using System.Windows;
using System.Windows.Media;

namespace MyApp.Core
{
    // 테마(색 / 밝기 / 디자인 스타일)를 실행 중에 바꾼다.
    //  1) MaterialDesign 색 → DynamicResource 로 쓴 MaterialDesign.Brush.* 가 바로 바뀜
    //  2) 디자인 스타일별 색(Glass.* / Neu.* / Clay.*)을 테마 색으로 계산해서 넣음
    //  3) 디자인 스타일 사전(Themes/Styles/<스타일>.xaml)을 갈아 끼움
    public class ThemeService
    {
        private const string StyleFolder = "Themes/Styles/";

        public void Apply(ThemeSettings settings)
        {
            Color primary = ToColor(settings.PrimaryColor, Colors.MediumPurple);
            Color secondary = ToColor(settings.SecondaryColor, Colors.Purple);

            var helper = new PaletteHelper();
            Theme theme = helper.GetTheme();
            theme.SetBaseTheme(settings.IsDark ? BaseTheme.Dark : BaseTheme.Light);
            theme.SetPrimaryColor(primary);
            theme.SetSecondaryColor(secondary);
            helper.SetTheme(theme);

            ResourceDictionary res = Application.Current.Resources;
            ApplyGlass(res, primary, secondary, settings.IsDark);
            ApplyNeumorphism(res, primary, settings.IsDark);
            ApplyClaymorphism(res, primary, secondary, settings.IsDark);
            ApplyAccent(res, primary, secondary);
            ApplyDesignStyle(settings.DesignStyle);
        }

        // 스타일 사전 교체 (App.xaml 에 들어 있는 Themes/Styles/*.xaml 하나를 바꿔 끼움)
        private static void ApplyDesignStyle(DesignStyle style)
        {
            var source = new Uri($"pack://application:,,,/MyApp;component/{StyleFolder}{style}.xaml");
            IList<ResourceDictionary> dictionaries = Application.Current.Resources.MergedDictionaries;

            ResourceDictionary? current = dictionaries.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains(StyleFolder));
            if (current?.Source != null && current.Source.OriginalString.EndsWith($"{style}.xaml"))
                return;

            var next = new ResourceDictionary { Source = source };
            if (current == null)
                dictionaries.Add(next);
            else
                dictionaries[dictionaries.IndexOf(current)] = next;
        }

        // 글래스모피즘: 테마 색이 비치는 반투명 유리 + 배경의 흐릿한 색 덩어리
        private static void ApplyGlass(ResourceDictionary res, Color primary, Color secondary, bool isDark)
        {
            res["Glass.Tint"] = Solid(WithAlpha(primary, 0xA6));
            res["Glass.Item"] = Solid(WithAlpha(Mix(primary, Colors.White, 0.25), 0xF5));
            res["Glass.ItemHover"] = Solid(WithAlpha(Mix(secondary, primary, 0.3), 0xF2));
            res["Glass.Border"] = Solid(Color.FromArgb(isDark ? (byte)0x40 : (byte)0x8C, 255, 255, 255));
            res["Glass.Highlight"] = Gradient(Color.FromArgb(0x59, 255, 255, 255), Color.FromArgb(0x08, 255, 255, 255), new Point(0, 0), new Point(1, 1));

            res["Backdrop.Blob1"] = Solid(WithAlpha(primary, isDark ? (byte)0x55 : (byte)0x66));
            res["Backdrop.Blob2"] = Solid(WithAlpha(secondary, isDark ? (byte)0x45 : (byte)0x55));
            res["Backdrop.Blob3"] = Solid(WithAlpha(Mix(primary, secondary, 0.5), isDark ? (byte)0x40 : (byte)0x4D));
        }

        // 뉴모피즘: 바탕과 같은 색의 면 + 밝은 그림자(왼쪽 위) / 어두운 그림자(오른쪽 아래)
        private static void ApplyNeumorphism(ResourceDictionary res, Color primary, bool isDark)
        {
            Color baseColor = isDark ? Mix(Color.FromRgb(0x2A, 0x2D, 0x33), primary, 0.06) : Mix(Color.FromRgb(0xE6, 0xE9, 0xEF), primary, 0.05);
            res["Neu.Base"] = Solid(baseColor);
            res["Neu.BaseHover"] = Solid(isDark ? Mix(baseColor, Colors.White, 0.06) : Mix(baseColor, primary, 0.10));
            res["Neu.LightColor"] = isDark ? Mix(baseColor, Colors.White, 0.10) : Colors.White;
            res["Neu.DarkColor"] = isDark ? Mix(baseColor, Colors.Black, 0.55) : Mix(baseColor, Color.FromRgb(0x60, 0x6E, 0x88), 0.55);
            // 버튼 가장자리: 왼쪽 위 밝게 → 오른쪽 아래 어둡게
            res["Neu.Edge"] = Gradient((Color)res["Neu.LightColor"], (Color)res["Neu.DarkColor"], new Point(0, 0), new Point(1, 1));
            res["Neu.Accent"] = Gradient(Mix(primary, Colors.White, 0.18), primary, new Point(0, 0), new Point(1, 1));
        }

        // 클레이모피즘: 통통한 파스텔 면 + 색이 있는 큰 그림자 + 안쪽 빛 / 안쪽 그림자
        private static void ApplyClaymorphism(ResourceDictionary res, Color primary, Color secondary, bool isDark)
        {
            res["Clay.Base"] = Solid(isDark ? Mix(primary, Colors.Black, 0.80) : Mix(primary, Colors.White, 0.88));
            res["Clay.Fill"] = Gradient(Mix(primary, Colors.White, 0.30), Mix(primary, Colors.Black, 0.05), new Point(0, 0), new Point(0.3, 1));
            res["Clay.Item"] = Gradient(Mix(primary, Colors.White, 0.40), Mix(primary, Colors.White, 0.12), new Point(0, 0), new Point(0.3, 1));
            res["Clay.ItemHover"] = Gradient(Mix(secondary, Colors.White, 0.35), Mix(secondary, Colors.White, 0.05), new Point(0, 0), new Point(0.3, 1));
            res["Clay.ShadowColor"] = Mix(primary, Colors.Black, 0.35);
        }

        // UI Assets 카탈로그 (Themes/UiAssets.xaml): 그라데이션 버튼 / 빛나는 그림자 / 진행 바
        private static void ApplyAccent(ResourceDictionary res, Color primary, Color secondary)
        {
            res["Accent.Gradient"] = Gradient(primary, secondary, new Point(0, 0), new Point(1, 1));
            res["Accent.GradientHover"] = Gradient(Mix(primary, Colors.White, 0.18), Mix(secondary, Colors.White, 0.18), new Point(0, 0), new Point(1, 1));
            res["Accent.GradientHorizontal"] = Gradient(primary, secondary, new Point(0, 0.5), new Point(1, 0.5));
            res["Accent.GlowColor"] = primary;
            res["Accent.SecondaryColor"] = secondary;
        }

        public static Color ToColor(string hex, Color fallback)
        {
            try
            {
                return (Color)ColorConverter.ConvertFromString(hex);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

        // a 와 b 를 amount(0~1) 만큼 섞기
        private static Color Mix(Color a, Color b, double amount) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * amount),
            (byte)(a.G + (b.G - a.G) * amount),
            (byte)(a.B + (b.B - a.B) * amount));

        private static SolidColorBrush Solid(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush Gradient(Color from, Color to, Point start, Point end)
        {
            var brush = new LinearGradientBrush(from, to, start, end);
            brush.Freeze();
            return brush;
        }
    }
}
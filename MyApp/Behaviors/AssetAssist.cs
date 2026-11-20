using MaterialDesignThemes.Wpf;
using System.Windows;

namespace MyApp.Behaviors
{
    // UI Assets(Themes/UiAssets/*.xaml) 스타일에 값을 넘기는 첨부 속성.
    // MaterialDesign 의 ButtonAssist, HintAssist 와 같은 방식이다. 스타일 하나로 아이콘/둥글기/안내 문구/바쁨 상태를 바꿔 쓸 수 있다.
    //
    //   <Button Style="{StaticResource GradientButton}" Content="저장"
    //           ui:AssetAssist.Icon="ContentSave" ui:AssetAssist.IsBusy="{Binding IsSaving}" />
    //   <TextBox Style="{StaticResource PillSearchBox}" ui:AssetAssist.Hint="검색어 입력" />
    public static class AssetAssist
    {
        // 앞쪽 아이콘 (없으면 아이콘 칸이 사라짐)
        public static readonly DependencyProperty IconProperty =
            DependencyProperty.RegisterAttached("Icon", typeof(PackIconKind?), typeof(AssetAssist), new PropertyMetadata(null));

        public static PackIconKind? GetIcon(DependencyObject element) => (PackIconKind?)element.GetValue(IconProperty);

        public static void SetIcon(DependencyObject element, PackIconKind? value) => element.SetValue(IconProperty, value);

        // 모서리 둥글기 (스타일마다 기본값이 있음)
        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.RegisterAttached("CornerRadius", typeof(CornerRadius), typeof(AssetAssist), new PropertyMetadata(new CornerRadius(12)));

        public static CornerRadius GetCornerRadius(DependencyObject element) => (CornerRadius)element.GetValue(CornerRadiusProperty);

        public static void SetCornerRadius(DependencyObject element, CornerRadius value) => element.SetValue(CornerRadiusProperty, value);

        // 안내 문구 (입력칸 placeholder, 카탈로그 카드 설명)
        public static readonly DependencyProperty HintProperty =
            DependencyProperty.RegisterAttached("Hint", typeof(string), typeof(AssetAssist), new PropertyMetadata(string.Empty));

        public static string GetHint(DependencyObject element) => (string)element.GetValue(HintProperty);

        public static void SetHint(DependencyObject element, string value) => element.SetValue(HintProperty, value);

        // 처리 중 (true 면 스피너 + 클릭 막힘). ViewModel 의 IsBusy 같은 값에 바인딩
        public static readonly DependencyProperty IsBusyProperty =
            DependencyProperty.RegisterAttached("IsBusy", typeof(bool), typeof(AssetAssist), new PropertyMetadata(false));

        public static bool GetIsBusy(DependencyObject element) => (bool)element.GetValue(IsBusyProperty);

        public static void SetIsBusy(DependencyObject element, bool value) => element.SetValue(IsBusyProperty, value);
    }
}

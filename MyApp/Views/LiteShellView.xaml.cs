using MyApp.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MyApp.Views
{
    // Lite Mode 전용 화면의 "움직임" 만 담당 (데이터 · 명령은 LiteShellViewModel)
    //  - 탭 표시(색 알약): 고른 탭 쪽으로 미끄러짐
    //  - 탭 화면: 오른쪽 탭으로 가면 새 화면이 오른쪽에서 들어오고 옛 화면은 왼쪽으로 나감 (반대도 같음)
    //  - 자세히 화면: 오른쪽에서 들어오고 [뒤로] 누르면 오른쪽으로 나감
    // 애니메이션은 화면 위치(TranslateTransform.X) 와 Opacity 를 DoubleAnimation + 감속 곡선(Easing) 으로
    public partial class LiteShellView : UserControl
    {
        private static readonly Duration TabSlide = TimeSpan.FromMilliseconds(380);
        private static readonly Duration PageSlide = TimeSpan.FromMilliseconds(320);
        private const double PageOffset = 70;   // 탭 화면이 옆에서 들어오는 거리

        private static readonly IEasingFunction EaseOut = new QuarticEase { EasingMode = EasingMode.EaseOut };

        private LiteShellViewModel? _viewModel;
        private int _shownTab = LiteShellViewModel.UploadTab;

        // 알약 모양(둥근 사각형). 알약과 같은 TranslateTransform 을 써서 같이 움직인다
        //  - 흰 글자 겹: 이 모양 안만 보임 / 어두운 글자 겹: 이 모양만 빼고 보임
        private readonly RectangleGeometry _pillShape;
        private readonly RectangleGeometry _barShape = new RectangleGeometry();

        public LiteShellView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;

            _pillShape = new RectangleGeometry { Transform = IndicatorShift };
            LightLabels.Clip = _pillShape;
            DarkLabels.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, _barShape, _pillShape);
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_viewModel != null)
                _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel = DataContext as LiteShellViewModel;
            if (_viewModel != null)
                _viewModel.PropertyChanged += OnViewModelChanged;
            ShowTabNow();
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(LiteShellViewModel.SelectedTab):
                    SlideToTab(_viewModel!.SelectedTab);
                    break;
                case nameof(LiteShellViewModel.Upload):
                    // Lite Mode 를 새로 켬 → 애니메이션 없이 지금 탭으로
                    ShowTabNow();
                    break;
                case nameof(LiteShellViewModel.Detail):
                    if (_viewModel!.Detail != null)
                        SlideDetailIn();
                    else
                        DetailPanel.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        // ── 탭 ──

        private FrameworkElement HostOf(int tab) => tab == LiteShellViewModel.UploadTab ? UploadHost : AnswerHost;

        private double TabWidth => TabGrid.ActualWidth / 2;

        // 창 크기가 바뀌면 표시 크기 · 위치도 다시 (애니메이션 없이)
        private void TabGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Indicator.Width = TabWidth;
            Indicator.Height = TabGrid.ActualHeight;

            // 글자 겹을 자를 모양도 같은 크기로 (모서리 = 알약 둥글기)
            double radius = Indicator.CornerRadius.TopLeft;
            _pillShape.Rect = new Rect(0, 0, TabWidth, TabGrid.ActualHeight);
            _pillShape.RadiusX = radius;
            _pillShape.RadiusY = radius;
            _barShape.Rect = new Rect(0, 0, TabGrid.ActualWidth, TabGrid.ActualHeight);
            IndicatorShift.BeginAnimation(TranslateTransform.XProperty, null);
            IndicatorShift.X = _shownTab * TabWidth;
        }

        private void ShowTabNow()
        {
            int tab = _viewModel?.SelectedTab ?? LiteShellViewModel.UploadTab;
            _shownTab = tab;
            foreach (int t in new[] { LiteShellViewModel.UploadTab, LiteShellViewModel.AnswerTab })
            {
                FrameworkElement host = HostOf(t);
                host.BeginAnimation(UIElement.OpacityProperty, null);
                host.Opacity = 1;
                Shift(host).BeginAnimation(TranslateTransform.XProperty, null);
                Shift(host).X = 0;
                host.Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
            }
            IndicatorShift.BeginAnimation(TranslateTransform.XProperty, null);
            IndicatorShift.X = tab * TabWidth;
        }

        private void SlideToTab(int tab)
        {
            if (tab == _shownTab)
                return;

            int direction = tab > _shownTab ? 1 : -1;
            FrameworkElement incoming = HostOf(tab);
            FrameworkElement outgoing = HostOf(_shownTab);
            _shownTab = tab;

            // 표시: 지금 있는 곳에서 고른 탭 자리로
            IndicatorShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(tab * TabWidth, TabSlide) { EasingFunction = EaseOut });

            // 새 화면: 옆에서 들어오며 나타남
            incoming.Visibility = Visibility.Visible;
            Animate(Shift(incoming), TranslateTransform.XProperty, direction * PageOffset, 0, null);
            Animate(incoming, UIElement.OpacityProperty, 0, 1, null);

            // 옛 화면: 반대쪽으로 나가며 사라지고, 끝나면 접음 (그사이 다시 그 탭을 골랐으면 그대로 둠)
            Animate(Shift(outgoing), TranslateTransform.XProperty, 0, -direction * PageOffset, null);
            Animate(outgoing, UIElement.OpacityProperty, 1, 0, () =>
            {
                if (HostOf(_shownTab) != outgoing)
                    outgoing.Visibility = Visibility.Collapsed;
            });
        }

        // ── 자세히 ──

        private void SlideDetailIn()
        {
            DetailPanel.Visibility = Visibility.Visible;
            Animate(Shift(DetailPanel), TranslateTransform.XProperty, ActualWidth, 0, null);
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            Animate(Shift(DetailPanel), TranslateTransform.XProperty, 0, ActualWidth,
                () => _viewModel?.CloseDetailCommand.Execute(null));
        }

        // ── 도우미 ──

        private static TranslateTransform Shift(UIElement element) => (TranslateTransform)element.RenderTransform;

        private static void Animate(IAnimatable target, DependencyProperty property, double? from, double to, Action? completed)
        {
            var animation = new DoubleAnimation(to, PageSlide) { EasingFunction = EaseOut };
            if (from != null)
                animation.From = from;
            if (completed != null)
                animation.Completed += (_, _) => completed();
            target.BeginAnimation(property, animation);
        }
    }
}

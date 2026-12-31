using MyApp.Core;
using MyApp.Models;
using MyApp.ViewModels;
using System.ComponentModel;
using System.Windows;

namespace MyApp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel _viewModel;

        // 보통 모드의 최소 크기 (MainWindow.xaml 의 MinWidth / MinHeight)
        private double _normalMinWidth;
        private double _normalMinHeight;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainWindowViewModel();
            this.DataContext = _viewModel;

            _normalMinWidth = MinWidth;
            _normalMinHeight = MinHeight;

            // 마지막에 Lite Mode 였으면 창을 띄우기 전에 작은 창으로 (SourceInitialized 에서 바꾸면
            // XAML 의 WindowState="Maximized" 와 엉켜서 나중에 보통 모드로 돌아갈 때 최대화가 안 됐다)
            if (_viewModel.IsCompact)
                EnterCompact();

            // 자동 시험(MYAPP_HIDDEN_TEST=1): 처음부터 안 보이고, 활성 창이 되지 않게 (Core/WindowOpacity.ApplyHiddenTest)
            // ShowActivated=false(뜰 때 포커스 안 가져감)는 최대화 상태로 띄울 수 없어서(InvalidOperationException)
            // 보통 크기로 띄운 뒤 다 뜨면 최대화한다. 누를 때의 포커스는 WS_EX_NOACTIVATE 로 막는다
            if (WindowOpacity.IsHiddenTest)
            {
                ShowInTaskbar = false;
                ShowActivated = false;
                if (WindowState == WindowState.Maximized)
                {
                    WindowState = WindowState.Normal;
                    ContentRendered += (_, _) => { if (!_viewModel.IsCompact) WindowState = WindowState.Maximized; };
                }
            }

            // 창 핸들(HWND)이 생겨야 투명도를 걸 수 있다 (보이기 전이라 깜빡임 없음)
            SourceInitialized += (_, _) =>
            {
                if (WindowOpacity.IsHiddenTest)
                    WindowOpacity.ApplyHiddenTest(this);
                else
                    WindowOpacity.Apply(this, _viewModel.WindowOpacity);
            };
            _viewModel.PropertyChanged += OnViewModelChanged;
            Closing += (_, _) => RememberCompactBounds();
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainWindowViewModel.WindowOpacity) && !WindowOpacity.IsHiddenTest)
                WindowOpacity.Apply(this, _viewModel.WindowOpacity);
            else if (e.PropertyName == nameof(MainWindowViewModel.IsCompact))
            {
                if (_viewModel.IsCompact)
                    EnterCompact();
                else
                    LeaveCompact();
            }
        }

        // Lite Mode: 작은 창으로. 기본 = 최소 크기 = 화면(작업 영역) 가로 42% × 세로 60% (넓이 약 1/4, "1/5 이상").
        // 화면이 세로로 짧아서 세로를 더 남긴다 (상단 바를 빼고도 AI 도우미 · 검색 결과가 들어가게).
        // 사용자가 키운 크기 / 옮긴 위치는 기억한다.
        // ※ 크기는 WPF 단위(DIP). 배율 125% 화면이면 실제 픽셀은 1.25배
        public const double LiteWidthRatio = 0.42;
        public const double LiteHeightRatio = 0.60;

        private void EnterCompact()
        {
            Rect work = SystemParameters.WorkArea;
            double minWidth = Math.Round(work.Width * LiteWidthRatio);
            double minHeight = Math.Round(work.Height * LiteHeightRatio);

            WindowSettings saved = AppHost.Instance.Settings.Current.Window;
            double width = Math.Clamp(saved.CompactWidth > 0 ? saved.CompactWidth : minWidth, minWidth, work.Width);
            double height = Math.Clamp(saved.CompactHeight > 0 ? saved.CompactHeight : minHeight, minHeight, work.Height);
            double left = saved.CompactWidth > 0 ? saved.CompactLeft : work.Right - width - 16;
            double top = saved.CompactHeight > 0 ? saved.CompactTop : work.Bottom - height - 16;

            // 화면 밖으로 나가 있으면 안으로 (모니터를 뺐을 때 등)
            left = Math.Clamp(left, work.Left, work.Right - width);
            top = Math.Clamp(top, work.Top, work.Bottom - height);

            WindowState = WindowState.Normal;
            MinWidth = minWidth;
            MinHeight = minHeight;
            Width = width;
            Height = height;
            Left = left;
            Top = top;
        }

        private void LeaveCompact()
        {
            RememberCompactBounds(force: true);
            MinWidth = _normalMinWidth;
            MinHeight = _normalMinHeight;
            WindowState = WindowState.Maximized;
        }

        private void RememberCompactBounds(bool force = false)
        {
            if ((!_viewModel.IsCompact && !force) || WindowState != WindowState.Normal)
                return;

            WindowSettings saved = AppHost.Instance.Settings.Current.Window;
            saved.CompactWidth = Width;
            saved.CompactHeight = Height;
            saved.CompactLeft = Left;
            saved.CompactTop = Top;
            AppHost.Instance.Settings.Save();
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

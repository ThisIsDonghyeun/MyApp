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

            // 창 핸들(HWND)이 생겨야 투명도를 걸 수 있다
            SourceInitialized += (_, _) =>
            {
                WindowOpacity.Apply(this, _viewModel.WindowOpacity);
                if (_viewModel.IsCompact)
                    EnterCompact();
            };
            _viewModel.PropertyChanged += OnViewModelChanged;
            Closing += (_, _) => RememberCompactBounds();
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainWindowViewModel.WindowOpacity))
                WindowOpacity.Apply(this, _viewModel.WindowOpacity);
            else if (e.PropertyName == nameof(MainWindowViewModel.IsCompact))
            {
                if (_viewModel.IsCompact)
                    EnterCompact();
                else
                    LeaveCompact();
            }
        }

        // 간추린 모드: 작은 창으로. 기본 크기는 화면(작업 영역) 넓이의 1/5 (가로 · 세로 비율은 화면과 같게),
        // 이보다 작게는 줄일 수 없고, 사용자가 키운 크기 / 옮긴 위치는 기억한다
        private void EnterCompact()
        {
            Rect work = SystemParameters.WorkArea;
            double scale = Math.Sqrt(1.0 / 5);
            double minWidth = Math.Round(work.Width * scale);
            double minHeight = Math.Round(work.Height * scale);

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

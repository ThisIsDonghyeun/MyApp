using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using MyApp.Services;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MyApp.Views
{
    // AI 모델 카드 (받기 · 멈추기 · 파일 고르기 · 폴더 열기).
    // 여러 AI 화면이 같이 쓰는 작은 부품이라 ViewModel 을 따로 두지 않고, 버튼 Click 에서 서비스(LocalLlmService)를 바로 부른다.
    // (파일 고르기 창처럼 "화면이 하는 일" 은 코드 비하인드에 두어도 MVVM 에 어긋나지 않는다)
    public partial class AiModelCard : UserControl
    {
        public AiModelCard()
        {
            InitializeComponent();
        }

        private LocalLlmService? Ai => DataContext as LocalLlmService;

        // 모델 목록 버튼: DataContext 가 그 버튼의 AiModelPreset
        private async void OnDownload(object sender, RoutedEventArgs e)
        {
            if (Ai != null && (sender as FrameworkElement)?.DataContext is AiModelPreset preset)
                await Ai.DownloadAsync(preset);
        }

        private void OnCancelDownload(object sender, RoutedEventArgs e) => Ai?.CancelDownload();

        private void OnPickModel(object sender, RoutedEventArgs e)
        {
            if (Ai == null)
                return;

            var dialog = new OpenFileDialog
            {
                Title = "GGUF 모델 파일 선택",
                Filter = "GGUF 모델|*.gguf",
                InitialDirectory = Ai.ModelFolder,
            };
            if (dialog.ShowDialog() == true)
            {
                Ai.UseModelFile(dialog.FileName);
                AppHost.Instance.Log.Write("AI", $"모델 바꿈: {dialog.FileName}");
            }
        }

        private void OnOpenFolder(object sender, RoutedEventArgs e)
        {
            if (Ai == null)
                return;
            Directory.CreateDirectory(Ai.ModelFolder);
            Process.Start(new ProcessStartInfo(Ai.ModelFolder) { UseShellExecute = true });
        }
    }
}

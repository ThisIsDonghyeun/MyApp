using MyApp.Core;
using System.Windows;
using System.Windows.Threading;

namespace MyApp
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += OnUnhandledException;

            // 싱글톤 생성 + 설정/테마 적용 + 작업 스레드 시작 + DB 준비
            AppHost.Instance.Start();
            AppHost.Instance.Log.Write("App", $"프로그램 실행 ({AppHost.Instance.Revisions.Current.VersionText})");

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            AppHost.Instance.Log.Write("App", "프로그램 종료");
            AppHost.Instance.Stop();
            base.OnExit(e);
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppHost.Instance.Log.Error("App", "처리되지 않은 예외", e.Exception);
            MessageBox.Show(e.Exception.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
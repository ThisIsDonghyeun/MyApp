using MaterialDesignThemes.Wpf;
using MyApp.Models;

namespace MyApp.Core
{
    // 화면 위에 뜨는 팝업 (MainWindow 의 DialogHost "RootDialog" 에 표시)
    public class DialogService
    {
        public const string HostId = "RootDialog";

        // [확인] 을 누르면 true
        public async Task<bool> ConfirmAsync(ConfirmDialogModel dialog)
        {
            object? result = await DialogHost.Show(dialog, HostId);
            return result is bool confirmed && confirmed;
        }
    }
}
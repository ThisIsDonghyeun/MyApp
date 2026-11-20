using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using MyApp.Core;

namespace MyApp.ViewModels
{
    // 로그인 팝업. 비밀번호가 맞으면 닫히고, 틀리면 안내 문구를 보여주고 그대로 둔다. 모양은 Themes/Dialogs.xaml
    public partial class LoginDialogModel : ObservableObject
    {
        [ObservableProperty]
        private string _password = string.Empty;

        [ObservableProperty]
        private string _message = string.Empty;

        [RelayCommand]
        private void Login()
        {
            if (AppHost.Instance.Auth.Login(Password))
            {
                DialogHost.Close(DialogService.HostId, true);
                AppHost.Instance.Toast.Enqueue("로그인했습니다");
                return;
            }

            Message = "비밀번호가 올바르지 않습니다.";
            Password = string.Empty;
        }
    }
}
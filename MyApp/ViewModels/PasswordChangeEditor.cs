using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;

namespace MyApp.ViewModels
{
    // 설정 화면의 "비밀번호 변경" 부분
    public partial class PasswordChangeEditor : ObservableObject
    {
        [ObservableProperty]
        private string _currentPassword = string.Empty;

        [ObservableProperty]
        private string _newPassword = string.Empty;

        [ObservableProperty]
        private string _confirmPassword = string.Empty;

        [ObservableProperty]
        private string _message = string.Empty;

        public string RuleText => $"{AuthService.MinLength}자리 이상 (처음 비밀번호: {AuthService.DefaultPassword})";

        [RelayCommand]
        private void Change()
        {
            string? error = AppHost.Instance.Auth.ChangePassword(CurrentPassword, NewPassword, ConfirmPassword);
            if (error != null)
            {
                Message = error;
                return;
            }

            CurrentPassword = NewPassword = ConfirmPassword = string.Empty;
            Message = string.Empty;
            AppHost.Instance.Toast.Enqueue("비밀번호를 변경했습니다");
        }
    }
}
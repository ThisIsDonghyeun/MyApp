using CommunityToolkit.Mvvm.ComponentModel;
using MaterialDesignThemes.Wpf;
using MyApp.Models;
using MyApp.ViewModels;
using System.Security.Cryptography;

namespace MyApp.Core
{
    // 로그인 (비밀번호만, 사용자 1명).
    //  - 기록 등록/수정/삭제/이동, 항목 추가, 메뉴 관리는 로그인해야 가능 (EnsureLoggedInAsync)
    //  - 비밀번호는 settings.json 에 PBKDF2 해시 + 솔트로만 저장. 비어 있으면 기본 비밀번호(12345678)
    public partial class AuthService : ObservableObject
    {
        public const string DefaultPassword = "12345678";
        public const int MinLength = 8;   // 비밀번호 최소 길이 (8자리 필수)

        private const int Iterations = 100_000;

        public SettingsStore Settings { get; }

        [ObservableProperty]
        private bool _isLoggedIn;

        public AuthService(SettingsStore settings)
        {
            Settings = settings;
        }

        public bool Verify(string password)
        {
            SecuritySettings security = Settings.Current.Security;
            if (string.IsNullOrEmpty(security.PasswordHash))
                return password == DefaultPassword;

            return Hash(password, Convert.FromBase64String(security.PasswordSalt)) == security.PasswordHash;
        }

        public bool Login(string password)
        {
            bool ok = Verify(password);
            IsLoggedIn = ok;
            AppHost.Instance.Log.Write("Auth", ok ? "로그인" : "로그인 실패 (비밀번호 불일치)");
            return ok;
        }

        public void Logout()
        {
            IsLoggedIn = false;
            AppHost.Instance.Log.Write("Auth", "로그아웃");
        }

        // 문제가 있으면 안내 문구, 성공하면 null
        public string? ChangePassword(string current, string next, string confirm)
        {
            if (!Verify(current))
                return "현재 비밀번호가 올바르지 않습니다.";
            if (next.Length < MinLength)
                return $"새 비밀번호는 {MinLength}자리 이상이어야 합니다.";
            if (next != confirm)
                return "새 비밀번호와 확인이 다릅니다.";

            byte[] salt = RandomNumberGenerator.GetBytes(16);
            Settings.Current.Security.PasswordSalt = Convert.ToBase64String(salt);
            Settings.Current.Security.PasswordHash = Hash(next, salt);
            Settings.Save();
            AppHost.Instance.Log.Write("Auth", "비밀번호 변경");
            return null;
        }

        // 로그인되어 있으면 바로 true, 아니면 로그인 팝업을 띄우고 결과를 돌려준다
        public async Task<bool> EnsureLoggedInAsync()
        {
            if (IsLoggedIn)
                return true;

            await DialogHost.Show(new LoginDialogModel(), DialogService.HostId);
            return IsLoggedIn;
        }

        private static string Hash(string password, byte[] salt)
        {
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
            return Convert.ToBase64String(hash);
        }
    }
}
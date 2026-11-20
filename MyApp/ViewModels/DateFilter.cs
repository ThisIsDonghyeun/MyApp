using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyApp.ViewModels
{
    // 기록 목록의 날짜 필터 (저장 일시 기준, 시작일 ~ 종료일. 비워 두면 제한 없음)
    public partial class DateFilter : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsActive))]
        private DateTime? _from;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsActive))]
        private DateTime? _to;

        public bool IsActive => From != null || To != null;

        // 날짜가 바뀌면 목록을 다시 거른다
        public event Action? Changed;

        partial void OnFromChanged(DateTime? value) => Changed?.Invoke();

        partial void OnToChanged(DateTime? value) => Changed?.Invoke();

        public bool Matches(DateTime time)
        {
            return (From == null || time.Date >= From.Value.Date)
                && (To == null || time.Date <= To.Value.Date);
        }

        public void SetRange(DateTime? from, DateTime? to)
        {
            From = from;
            To = to;
        }

        [RelayCommand]
        private void Today() => SetRange(DateTime.Today, DateTime.Today);

        [RelayCommand]
        private void Last7Days() => SetRange(DateTime.Today.AddDays(-6), DateTime.Today);

        [RelayCommand]
        private void ThisMonth() => SetRange(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);

        [RelayCommand]
        private void Clear() => SetRange(null, null);
    }
}
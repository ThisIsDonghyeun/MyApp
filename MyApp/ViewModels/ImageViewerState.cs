using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 이미지 뷰어(전체 화면 오버레이)의 상태: 열림 여부, 보고 있는 이미지, 배율
    public partial class ImageViewerState : ObservableObject
    {
        public const double MinZoom = 0.1;
        public const double MaxZoom = 8.0;

        [ObservableProperty]
        private bool _isOpen;

        [ObservableProperty]
        private string? _imagePath;

        [ObservableProperty]
        private string _caption = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ZoomText))]
        private double _zoom = 1.0;

        public string ZoomText => $"{Zoom * 100:0}%";

        public void Open(EntryModel entry)
        {
            ImagePath = entry.ImagePath;
            Caption = entry.HasDescription ? entry.Description : entry.Title;
            Zoom = 1.0;
            IsOpen = true;
        }

        [RelayCommand]
        private void Close() => IsOpen = false;

        [RelayCommand]
        public void ZoomIn() => Zoom = Math.Min(MaxZoom, Zoom * 1.2);

        [RelayCommand]
        public void ZoomOut() => Zoom = Math.Max(MinZoom, Zoom / 1.2);

        [RelayCommand]
        private void ResetZoom() => Zoom = 1.0;
    }
}

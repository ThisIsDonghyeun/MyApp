using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 메뉴 아이콘 고르기 팝업 (분류별로 묶어서 보여줌). 모양은 Themes/Dialogs.xaml
    public partial class LottieIconPickerModel : ObservableObject
    {
        public string Title { get; }

        public List<LottieIconGroup> Groups { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedText))]
        private LottieIconChoice? _selected;

        public string SelectedText => Selected == null ? "아이콘을 고르세요" : $"{Selected.Info.Category} · {Selected.Info.Name}";

        public LottieIconPickerModel(string title, string? currentKey)
        {
            Title = title;
            Groups = LottieIconCatalog.All
                .GroupBy(i => i.Category)
                .Select(g => new LottieIconGroup(g.Key, g.Select(i => new LottieIconChoice(i)).ToList()))
                .ToList();

            LottieIconChoice? current = Groups.SelectMany(g => g.Icons).FirstOrDefault(c => c.Info.Key == currentKey);
            if (current != null)
                Choose(current);
        }

        [RelayCommand]
        private void Choose(LottieIconChoice choice)
        {
            if (Selected != null)
                Selected.IsSelected = false;
            choice.IsSelected = true;
            Selected = choice;
        }
    }

    public record LottieIconGroup(string Category, List<LottieIconChoice> Icons);

    public partial class LottieIconChoice : ObservableObject
    {
        public LottieIconInfo Info { get; }

        [ObservableProperty]
        private bool _isSelected;

        public LottieIconChoice(LottieIconInfo info)
        {
            Info = info;
        }
    }
}

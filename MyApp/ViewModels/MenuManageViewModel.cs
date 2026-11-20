using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 메뉴 관리: 그룹(탭) 이름 변경, 그 안의 항목(서브 메뉴) 이름 변경 / 삭제 / 추가.
    // 바꾸는 작업은 로그인해야 가능.
    public partial class MenuManageViewModel : PageViewModelBase
    {
        public ObservableCollection<GroupEditor> Groups { get; } = new ObservableCollection<GroupEditor>();

        public MenuManageViewModel()
        {
            Title = "메뉴 관리";
        }

        public override void Load()
        {
            Host.Worker.Run(() => (Groups: Host.Groups.GetAll(), Topics: Host.Topics.GetAll()), data =>
            {
                Groups.Clear();
                foreach (StudyGroupModel group in data.Groups)
                    Groups.Add(new GroupEditor(group, data.Topics.Where(t => t.GroupName == group.Name)));
            });
        }

        [RelayCommand]
        private async Task RenameGroup(GroupEditor editor)
        {
            string name = editor.Name.Trim();
            string oldName = editor.Group.Name;
            if (name.Length == 0 || name == oldName || !await EnsureLoginAsync())
                return;

            Host.Worker.Run(() => Host.Groups.Rename(editor.Group.Id, oldName, name),
                () => AfterChange($"메뉴 이름 변경: {oldName} → {name}"),
                ex => Host.Toast.Enqueue("이미 같은 이름의 메뉴가 있습니다"));
        }

        [RelayCommand]
        private async Task RenameTopic(TopicEditor editor)
        {
            string name = editor.Name.Trim();
            string oldName = editor.Topic.FullName;
            if (name.Length == 0 || name == editor.Topic.Name || !await EnsureLoginAsync())
                return;

            Host.Worker.Run(() => Host.Topics.Rename(editor.Topic.Id, name),
                () => AfterChange($"항목 이름 변경: {oldName} → {editor.Topic.GroupName} › {name}"),
                ex => Host.Toast.Enqueue("같은 메뉴 안에 같은 이름의 항목이 있습니다"));
        }

        [RelayCommand]
        private async Task DeleteTopic(TopicEditor editor)
        {
            if (!await EnsureLoginAsync())
                return;

            TopicModel topic = editor.Topic;
            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "항목 삭제",
                Message = topic.EntryCount > 0
                    ? $"'{topic.FullName}' 항목을 삭제할까요?\n안에 있는 기록 {topic.EntryCount}개와 이미지도 함께 지워집니다."
                    : $"'{topic.FullName}' 항목을 삭제할까요?",
                ConfirmText = "삭제",
                Icon = "DeleteOutline",
            });
            if (!confirmed)
                return;

            Host.Worker.Run(() =>
            {
                foreach (string image in Host.Topics.Delete(topic.Id))
                    Host.Images.Delete(image);
            },
            () => AfterChange($"항목 삭제: {topic.FullName} (기록 {topic.EntryCount}개 포함)"));
        }

        [RelayCommand]
        private async Task AddTopic(GroupEditor editor)
        {
            string name = editor.NewTopicName.Trim();
            if (name.Length == 0 || !await EnsureLoginAsync())
                return;

            string groupName = editor.Group.Name;
            Host.Worker.Run(() => Host.Topics.Add(groupName, name),
                topic => AfterChange($"항목 생성: {topic.FullName}"));
        }

        // 메뉴(탭) 아이콘 고르기: Lottie 목록 팝업 → DB(MenuGroups.Icon) 저장
        [RelayCommand]
        private async Task ChangeIcon(GroupEditor editor)
        {
            if (!await EnsureLoginAsync())
                return;

            var picker = new LottieIconPickerModel($"'{editor.Group.Name}' 메뉴 아이콘", editor.Group.Icon);
            object? result = await DialogHost.Show(picker, DialogService.HostId);
            if (result is not true || picker.Selected == null || picker.Selected.Info.Key == editor.Group.Icon)
                return;

            LottieIconInfo icon = picker.Selected.Info;
            long id = editor.Group.Id;
            Host.Worker.Run(() => Host.Groups.SetIcon(id, icon.Key),
                () => AfterChange($"메뉴 아이콘 변경: {editor.Group.Name} → {icon.Name} ({icon.Key})"));
        }

        // 바뀐 내용 기록 → 메뉴/화면 새로고침
        private void AfterChange(string logMessage)
        {
            Host.Log.Write("Menu", logMessage);
            Host.Toast.Enqueue("반영했습니다");
            Host.Events.RaiseTopicsChanged();
            Load();
        }
    }

    // 그룹 한 개 편집 상태
    public partial class GroupEditor : ObservableObject
    {
        public StudyGroupModel Group { get; }
        public ObservableCollection<TopicEditor> Topics { get; } = new ObservableCollection<TopicEditor>();

        [ObservableProperty]
        private string _name = string.Empty;

        [ObservableProperty]
        private string _newTopicName = string.Empty;

        // 메뉴 Lottie 아이콘 (비어 있으면 폴더 아이콘으로 표시)
        public string IconPath => (LottieIconCatalog.Find(Group.Icon) ?? LottieIconCatalog.Find("folder"))!.IconPath;

        public string IconName => LottieIconCatalog.Find(Group.Icon)?.Name ?? "아이콘 없음";

        public GroupEditor(StudyGroupModel group, IEnumerable<TopicModel> topics)
        {
            Group = group;
            Name = group.Name;
            foreach (TopicModel topic in topics)
                Topics.Add(new TopicEditor(topic));
        }
    }

    // 항목 한 개 편집 상태
    public partial class TopicEditor : ObservableObject
    {
        public TopicModel Topic { get; }

        [ObservableProperty]
        private string _name = string.Empty;

        public string CountText => $"기록 {Topic.EntryCount}개";

        public TopicEditor(TopicModel topic)
        {
            Topic = topic;
            Name = topic.Name;
        }
    }
}
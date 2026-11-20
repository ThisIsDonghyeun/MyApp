using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 기록 이동 팝업: 옮길 그룹 → 항목 선택. 모양은 Themes/Dialogs.xaml
    public partial class MoveEntryDialogModel : ObservableObject
    {
        public EntryModel Entry { get; }
        public List<TopicModel> AllTopics { get; }

        public List<string> Groups { get; }
        public ObservableCollection<TopicModel> TopicsInGroup { get; } = new ObservableCollection<TopicModel>();

        [ObservableProperty]
        private string? _selectedGroup;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanMove))]
        private TopicModel? _selectedTopic;

        // 지금과 다른 항목을 골랐을 때만 [이동] 가능
        public bool CanMove => SelectedTopic != null && SelectedTopic.Id != Entry.TopicId;

        public MoveEntryDialogModel(EntryModel entry, List<string> groups, List<TopicModel> allTopics)
        {
            Entry = entry;
            Groups = groups;
            AllTopics = allTopics;
            SelectedGroup = entry.GroupName;
        }

        partial void OnSelectedGroupChanged(string? value)
        {
            TopicsInGroup.Clear();
            foreach (TopicModel topic in AllTopics.Where(t => t.GroupName == value))
                TopicsInGroup.Add(topic);

            SelectedTopic = TopicsInGroup.FirstOrDefault(t => t.Id != Entry.TopicId) ?? TopicsInGroup.FirstOrDefault();
        }
    }
}
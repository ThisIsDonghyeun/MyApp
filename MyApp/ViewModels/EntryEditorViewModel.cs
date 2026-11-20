using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 기록 등록/수정 화면
    //  1) 그룹 → 항목 선택 (없으면 새 항목 추가)
    //  2) 제목, 내용 입력
    //  3) 이미지 업로드 + 부가 설명
    public partial class EntryEditorViewModel : PageViewModelBase
    {
        public PageRequest Request { get; }

        public EntryDraft Draft { get; } = new EntryDraft();

        // 수정 중일 때 원래 저장/수정 일시 (새 기록이면 빈 값)
        public string SavedInfo => Request.Entry == null
            ? string.Empty
            : string.Join("  ·  ", new[] { Request.Entry.SavedText, Request.Entry.UpdatedText }.Where(t => t.Length > 0));

        // 그룹 이름 (DB MenuGroups)
        public ObservableCollection<string> Groups { get; } = new ObservableCollection<string>();

        // 선택한 그룹에 속한 항목만
        public ObservableCollection<TopicModel> TopicsInGroup { get; } = new ObservableCollection<TopicModel>();

        public List<TopicModel> AllTopics { get; private set; } = new List<TopicModel>();

        [ObservableProperty]
        private string? _selectedGroup;

        [ObservableProperty]
        private TopicModel? _selectedTopic;

        [ObservableProperty]
        private string _newTopicName = string.Empty;

        // 입력 오류 안내
        [ObservableProperty]
        private string _message = string.Empty;

        [ObservableProperty]
        private bool _isSaving;

        // 저장 완료 애니메이션 표시
        [ObservableProperty]
        private bool _showSaved;

        public EntryEditorViewModel(PageRequest request)
        {
            Request = request;
            Title = request.Entry == null ? "새 기록 등록" : "기록 수정";

            if (request.Entry != null)
                Draft.LoadFrom(request.Entry);
        }

        public override void Load()
        {
            Host.Worker.Run(() => (Groups: Host.Groups.GetAll(), Topics: Host.Topics.GetAll()), data =>
            {
                Groups.Clear();
                foreach (StudyGroupModel group in data.Groups)
                    Groups.Add(group.Name);
                AllTopics = data.Topics;

                // 처음에 선택해 둘 항목: 수정 중인 기록의 항목 → 넘겨받은 항목 → 넘겨받은 그룹의 첫 항목
                long? wantedTopicId = Request.Entry?.TopicId ?? Request.Topic?.Id;
                TopicModel? wanted = AllTopics.FirstOrDefault(t => t.Id == wantedTopicId);

                SelectedGroup = wanted?.GroupName ?? Request.GroupName ?? Groups.FirstOrDefault();
                if (wanted != null)
                    SelectedTopic = TopicsInGroup.FirstOrDefault(t => t.Id == wanted.Id);
            });
        }

        partial void OnSelectedGroupChanged(string? value)
        {
            TopicsInGroup.Clear();
            foreach (TopicModel topic in AllTopics.Where(t => t.GroupName == value))
                TopicsInGroup.Add(topic);

            SelectedTopic = TopicsInGroup.FirstOrDefault();
        }

        [RelayCommand]
        private async Task AddTopic()
        {
            if (!await EnsureLoginAsync())
                return;

            string name = NewTopicName.Trim();
            string? group = SelectedGroup;
            if (name.Length == 0 || group == null)
            {
                Message = "그룹을 고르고 새 항목 이름을 입력하세요.";
                return;
            }

            Host.Worker.Run(() => Host.Topics.Add(group, name), topic =>
            {
                if (AllTopics.All(t => t.Id != topic.Id))
                    AllTopics.Add(topic);

                OnSelectedGroupChanged(SelectedGroup);
                SelectedTopic = TopicsInGroup.FirstOrDefault(t => t.Id == topic.Id);
                NewTopicName = string.Empty;
                Message = string.Empty;
                Host.Log.Write("Topic", $"항목 생성: {topic.FullName}");
                Host.Events.RaiseTopicsChanged();
            });
        }

        [RelayCommand]
        private void PickImage()
        {
            var dialog = new OpenFileDialog
            {
                Title = "이미지 선택",
                Filter = "이미지 파일|*.png;*.jpg;*.jpeg;*.bmp;*.gif|모든 파일|*.*",
            };

            if (dialog.ShowDialog() == true)
                Draft.SetImage(dialog.FileName);
        }

        // 화면에 파일을 끌어다 놓았을 때 (View 코드비하인드에서 호출)
        public void DropImage(string file)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")
                Draft.SetImage(file);
            else
                Message = "이미지 파일만 올릴 수 있습니다.";
        }

        [RelayCommand]
        private void ClearImage()
        {
            Draft.ClearImage();
        }

        [RelayCommand]
        private void Cancel()
        {
            if (SelectedTopic != null && Request.Entry != null)
                Host.Navigator.Go(PageRequest.TopicEntries(SelectedTopic));
            else
                Host.Navigator.Go(PageRequest.Dashboard());
        }

        [RelayCommand]
        private async Task Save()
        {
            if (!await EnsureLoginAsync())
                return;

            string? error = Draft.Validate(SelectedTopic);
            if (error != null)
            {
                Message = error;
                return;
            }

            TopicModel topic = SelectedTopic!;
            EntryModel entry = Draft.ToEntry(topic.Id);
            bool isNew = entry.Id == 0;
            string? oldTopicName = Request.Entry?.TopicFullName;
            string? pickedFile = Draft.PickedImageFile;
            string? oldImage = Draft.IsOriginalImageReplaced ? Draft.OriginalImagePath : null;

            Message = string.Empty;
            IsSaving = true;

            Host.Worker.Run(() =>
            {
                if (pickedFile != null)
                    entry.ImagePath = Host.Images.Import(pickedFile);

                Host.Entries.Save(entry);
                Host.Images.Delete(oldImage);
            },
            () =>
            {
                if (isNew)
                    Host.Log.Write("Entry", $"기록 생성: '{entry.Title}' ({topic.FullName})");
                else if (oldTopicName != topic.FullName)
                    Host.Log.Write("Entry", $"기록 수정 + 이동: '{entry.Title}' ({oldTopicName} → {topic.FullName})");
                else
                    Host.Log.Write("Entry", $"기록 수정: '{entry.Title}' ({topic.FullName})");
                OnSaved(topic);
            },
            ex =>
            {
                IsSaving = false;
                Message = "저장하지 못했습니다: " + ex.Message;
            });
        }

        private async void OnSaved(TopicModel topic)
        {
            ShowSaved = true;
            Host.Toast.Enqueue("저장했습니다");
            Host.Events.RaiseTopicsChanged();

            // 완료 애니메이션을 잠깐 보여주고 해당 항목 목록으로 이동
            await Task.Delay(1200);
            Host.Navigator.Go(PageRequest.TopicEntries(topic));
        }
    }
}

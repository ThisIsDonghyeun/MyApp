using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;
using System.Windows;

namespace MyApp.ViewModels
{
    // 기록 목록 화면. 한 항목의 기록 / 전체 기록 / 검색 결과 / 날짜별 조회에 같이 쓴다.
    // 왼쪽: 목록, 오른쪽: 선택한 기록 내용, 이미지 클릭 시 이미지 뷰어.
    public partial class EntryListViewModel : PageViewModelBase
    {
        public PageRequest Request { get; }

        // DB 에서 읽어 온 전체 (날짜 필터 적용 전)
        public List<EntryModel> LoadedEntries { get; private set; } = new List<EntryModel>();

        // 화면에 보이는 목록 (날짜 필터 적용 후)
        public ObservableCollection<EntryModel> Entries { get; } = new ObservableCollection<EntryModel>();

        // 저장 날짜로 거르기
        public DateFilter Filter { get; } = new DateFilter();

        public ImageViewerState Viewer { get; } = new ImageViewerState();

        [ObservableProperty]
        private EntryModel? _selectedEntry;

        [ObservableProperty]
        private bool _isEmpty;

        [ObservableProperty]
        private string _subTitle = string.Empty;

        // 정렬: false = 최신순(기본), true = 오래된순(= 번호순)
        [ObservableProperty]
        private bool _isOldestFirst;

        public string SortText => IsOldestFirst ? "오래된순 (번호순)" : "최신순";

        partial void OnIsOldestFirstChanged(bool value)
        {
            OnPropertyChanged(nameof(SortText));
            ApplyFilter();
        }

        [RelayCommand]
        private void ToggleSort() => IsOldestFirst = !IsOldestFirst;

        // 한 항목의 목록일 때만 "대시보드에 추가" 가능
        public bool CanPin => Request.Topic != null;

        // 여러 항목이 섞이는 목록(전체 · 검색 · 날짜별)은 각 기록에 "그룹 › 항목 #번호" 꼬리표를 단다
        public bool ShowTopicTag => Request.Kind != PageKind.TopicEntries;

        // 검색 화면일 때 같이 찾은 용어 사전 용어 (기록과 구역을 나눠서 위에 표시)
        public ObservableCollection<TermModel> MatchedTerms { get; } = new ObservableCollection<TermModel>();

        [ObservableProperty]
        private bool _hasTerms;

        public EntryListViewModel(PageRequest request)
        {
            Request = request;
            Title = request.Kind switch
            {
                PageKind.TopicEntries => request.Topic!.FullName,
                PageKind.Search => $"검색: {request.SearchText}",
                _ when request.Date != null => "날짜별 조회",
                _ => "전체 기록",
            };

            if (request.Date != null)
                Filter.SetRange(request.Date, request.Date);

            Filter.Changed += ApplyFilter;
        }

        public override void Load()
        {
            Host.Worker.Run(ReadEntries, list =>
            {
                LoadedEntries = list;
                ApplyFilter();
            });

            // 간추린 모드 검색은 기록만 (용어 사전은 찾지 않음)
            if (Request.Kind == PageKind.Search && !Host.Settings.Current.Window.CompactMode)
                LoadTerms(Request.SearchText ?? string.Empty);
        }

        private void LoadTerms(string query)
        {
            Host.Worker.Run(() => Host.Glossary.GetAll().Where(t => t.Matches(query)).OrderBy(t => t.Rank(query)).ToList(), terms =>
            {
                MatchedTerms.Clear();
                foreach (TermModel term in terms)
                    MatchedTerms.Add(term);
                HasTerms = MatchedTerms.Count > 0;
            });
        }

        // 용어 칩 → 용어 사전에서 그 용어 보기
        [RelayCommand]
        private void OpenTerm(TermModel term) => Host.Navigator.Go(PageRequest.Glossary(term.Term));

        [RelayCommand]
        private void OpenGlossarySearch() => Host.Navigator.Go(PageRequest.Glossary(Request.SearchText));

        // 날짜 필터에 맞는 기록만, 정해진 정렬로 화면 목록에 넣는다
        private void ApplyFilter()
        {
            EntryModel? previous = SelectedEntry;
            IEnumerable<EntryModel> rows = LoadedEntries.Where(e => Filter.Matches(e.CreatedAt));
            // 저장 시각이 같으면 Id(입력 순서)로 — 번호 매기는 순서와 같게
            rows = IsOldestFirst
                ? rows.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
                : rows.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id);

            Entries.Clear();
            foreach (EntryModel entry in rows)
                Entries.Add(entry);

            UpdateSummary();
            // 처음 열 때 골라 달라고 한 기록이 있으면 그것 (AI 도우미의 [기록 보기])
            if (previous == null && !_selectedRequested && Request.Entry != null)
            {
                _selectedRequested = true;
                previous = Entries.FirstOrDefault(e => e.Id == Request.Entry.Id);
            }

            SelectedEntry = previous != null && Entries.Contains(previous) ? previous : Entries.FirstOrDefault();
        }

        private bool _selectedRequested;

        private void UpdateSummary()
        {
            IsEmpty = Entries.Count == 0;
            string count = Filter.IsActive
                ? $"{Entries.Count}개 (전체 {LoadedEntries.Count}개 중 날짜 필터)"
                : $"총 {Entries.Count}개";
            SubTitle = $"{count} · 저장 날짜 {SortText}";
        }

        // 작업 스레드에서 실행
        private List<EntryModel> ReadEntries()
        {
            List<EntryModel> all = Host.Entries.GetAll();
            List<EntryModel> list = Request.Kind switch
            {
                PageKind.TopicEntries => all.Where(e => e.TopicId == Request.Topic!.Id).ToList(),
                PageKind.Search => Host.Entries.Search(Request.SearchText ?? string.Empty),
                _ => all,
            };

            // 번호: 항목(Topic)마다 저장한 순서대로 1, 2, 3 … (화면 정렬을 바꿔도 번호는 그대로)
            Dictionary<long, int> numbers = all
                .GroupBy(e => e.TopicId)
                .SelectMany(g => g.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).Select((e, i) => (e.Id, No: i + 1)))
                .ToDictionary(x => x.Id, x => x.No);
            foreach (EntryModel entry in list)
                entry.Number = numbers.GetValueOrDefault(entry.Id);

            return list;
        }

        [RelayCommand]
        private async Task NewEntry()
        {
            if (!await EnsureLoginAsync())
                return;

            Host.Navigator.Go(PageRequest.Register(Request.Topic));
        }

        [RelayCommand]
        private async Task EditEntry(EntryModel entry)
        {
            if (!await EnsureLoginAsync())
                return;

            Host.Navigator.Go(PageRequest.Edit(entry));
        }

        [RelayCommand]
        private async Task DeleteEntry(EntryModel entry)
        {
            if (!await EnsureLoginAsync())
                return;

            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "기록 삭제",
                Message = $"'{entry.Title}' 기록을 삭제할까요?\n이미지도 함께 지워집니다.",
                ConfirmText = "삭제",
                Icon = "DeleteOutline",
            });
            if (!confirmed)
                return;

            Host.Worker.Run(() =>
            {
                Host.Entries.Delete(entry.Id);
                Host.Images.Delete(entry.ImagePath);
            },
            () =>
            {
                LoadedEntries.Remove(entry);
                Entries.Remove(entry);
                UpdateSummary();
                SelectedEntry = Entries.FirstOrDefault();
                Host.Log.Write("Entry", $"기록 삭제: '{entry.Title}' ({entry.TopicFullName})");
                Host.Toast.Enqueue("삭제했습니다");
                Host.Events.RaiseTopicsChanged();
            });
        }

        // 다른 항목(카테고리)으로 옮기기
        [RelayCommand]
        private async Task MoveEntry(EntryModel entry)
        {
            if (!await EnsureLoginAsync())
                return;

            Host.Worker.Run(() => (Groups: Host.Groups.GetAll(), Topics: Host.Topics.GetAll()), async data =>
            {
                var dialog = new MoveEntryDialogModel(entry, data.Groups.Select(g => g.Name).ToList(), data.Topics);
                object? result = await MaterialDesignThemes.Wpf.DialogHost.Show(dialog, DialogService.HostId);
                if (result is not true || dialog.SelectedTopic == null || !dialog.CanMove)
                    return;

                TopicModel target = dialog.SelectedTopic;
                Host.Worker.Run(() => Host.Entries.Move(entry.Id, target.Id), () =>
                {
                    Host.Log.Write("Entry", $"기록 이동: '{entry.Title}' ({entry.TopicFullName} → {target.FullName})");
                    Host.Toast.Enqueue($"{target.FullName} 으로 옮겼습니다");
                    Host.Events.RaiseTopicsChanged();
                    Load();
                });
            });
        }

        // 읽기 화면에서 형광펜 · 글자색을 칠했을 때 (RichNoteBox → json)
        [RelayCommand]
        private async Task SaveMarks(string json)
        {
            EntryModel? entry = SelectedEntry;
            if (entry == null)
                return;

            if (!await EnsureLoginAsync())
            {
                // 로그인 안 함 → 칠한 것을 되돌린다 (선택을 잠깐 비웠다가 다시 → 본문을 저장된 값으로 다시 그림)
                SelectedEntry = null;
                SelectedEntry = entry;
                return;
            }

            entry.RichContent = json;
            Host.Worker.Run(() => Host.Entries.SaveMarks(entry.Id, json),
                () => Host.Log.Write("Entry", $"서식 저장: '{entry.Title}'"));
        }

        // 이 기록으로 AI 도우미 열기 (요약 · 재설명 · 복습 문제 …)
        [RelayCommand]
        private void OpenAi(EntryModel entry) => Host.Navigator.Go(PageRequest.StudyAi(entry));

        [RelayCommand]
        private void OpenImage(EntryModel entry)
        {
            Viewer.Open(entry);
        }

        [RelayCommand]
        private void PinToDashboard()
        {
            if (Request.Topic == null)
                return;

            long topicId = Request.Topic.Id;
            Host.Worker.Run(() => Host.Widgets.Add(topicId), added =>
                Host.Toast.Enqueue(added ? "대시보드에 추가했습니다" : "이미 대시보드에 있습니다"));
        }
    }
}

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

        // 한 항목의 목록일 때만 "대시보드에 추가" 가능
        public bool CanPin => Request.Topic != null;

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

            if (Request.Kind == PageKind.Search)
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

        // 날짜 필터에 맞는 기록만 화면 목록에 넣는다
        private void ApplyFilter()
        {
            Entries.Clear();
            foreach (EntryModel entry in LoadedEntries.Where(e => Filter.Matches(e.CreatedAt)))
                Entries.Add(entry);

            UpdateSummary();
            SelectedEntry = Entries.FirstOrDefault();
        }

        private void UpdateSummary()
        {
            IsEmpty = Entries.Count == 0;
            SubTitle = Filter.IsActive
                ? $"{Entries.Count}개 (전체 {LoadedEntries.Count}개 중 날짜 필터)"
                : $"총 {Entries.Count}개";
        }

        // 작업 스레드에서 실행
        private List<EntryModel> ReadEntries()
        {
            return Request.Kind switch
            {
                PageKind.TopicEntries => Host.Entries.GetByTopic(Request.Topic!.Id),
                PageKind.Search => Host.Entries.Search(Request.SearchText ?? string.Empty),
                _ => Host.Entries.GetAll(),
            };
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

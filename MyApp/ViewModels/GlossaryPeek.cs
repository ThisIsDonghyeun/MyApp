using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 상단 검색창 바로 찾기: 글자를 치는 동안 검색창 아래에 맞는 용어를 바로 보여준다 (초성 검색 가능).
    // Enter 를 누르면 기존처럼 검색 화면 (기록 + 용어).
    public partial class GlossaryPeek : ObservableObject
    {
        public const int MaxItems = 6;

        // 용어 전체 (용어가 바뀌면 다시 읽음)
        public List<TermModel> Cache { get; private set; } = new List<TermModel>();

        public ObservableCollection<TermModel> Matches { get; } = new ObservableCollection<TermModel>();

        public string Query { get; private set; } = string.Empty;

        [ObservableProperty]
        private bool _hasMatches;

        // 6개 넘게 맞으면 "외 N개"
        [ObservableProperty]
        private string _moreText = string.Empty;

        // 용어를 눌렀을 때 (MainWindowViewModel 이 검색창을 비움)
        public event Action? Opened;

        public GlossaryPeek()
        {
            AppHost.Instance.Events.GlossaryChanged += Reload;
            Reload();
        }

        public void Reload()
        {
            AppHost.Instance.Worker.Run(AppHost.Instance.Glossary.GetAll, list =>
            {
                Cache = list;
                Update(Query);
            });
        }

        public void Update(string query)
        {
            Query = query.Trim();
            Matches.Clear();

            List<TermModel> found = Query.Length == 0
                ? new List<TermModel>()
                : Cache.Where(t => t.Matches(Query)).OrderBy(t => t.Rank(Query)).ThenBy(t => t.Term).ToList();

            foreach (TermModel term in found.Take(MaxItems))
                Matches.Add(term);

            HasMatches = Matches.Count > 0;
            MoreText = found.Count > MaxItems ? $"외 {found.Count - MaxItems}개 · Enter 로 전체 검색" : "Enter 로 전체 검색 (기록 + 용어)";
        }

        public void Close() => Update(string.Empty);

        // 용어 하나 누름 → 용어 사전에서 그 용어 보기
        [RelayCommand]
        private void Open(TermModel term)
        {
            Close();
            Opened?.Invoke();
            AppHost.Instance.Navigator.Go(PageRequest.Glossary(term.Term));
        }
    }
}

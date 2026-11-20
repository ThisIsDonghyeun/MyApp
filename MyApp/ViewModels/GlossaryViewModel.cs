using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;
using System.Windows;

namespace MyApp.ViewModels
{
    // 용어 사전 화면. 공부 기록과 따로, 업무 용어를 "용어 = 설명" 으로 짧게 모아 둔다.
    // 왼쪽: 색인(ㄱ ~ ㅎ, A ~ Z) + 찾기 + 목록(줄에서 바로 수정), 오른쪽: 여러 개 한 번에 등록.
    public partial class GlossaryViewModel : PageViewModelBase
    {
        public const string AllIndex = "전체";

        public PageRequest Request { get; }

        // DB 에서 읽어 온 전체
        public List<TermModel> AllTerms { get; private set; } = new List<TermModel>();

        // 화면에 보이는 목록 (색인 / 찾기 적용 후)
        public ObservableCollection<TermRow> Terms { get; } = new ObservableCollection<TermRow>();

        // 색인 칩: 전체, 용어가 있는 자음 / 알파벳만
        public ObservableCollection<string> Indexes { get; } = new ObservableCollection<string>();

        // 카테고리 칩: 전체 + 카테고리들 (+ 미분류)
        public ObservableCollection<string> Categories { get; } = new ObservableCollection<string>();

        // 입력칸(등록 / 수정) 드롭다운에 보여줄 기존 카테고리 이름
        public ObservableCollection<string> CategoryNames { get; } = new ObservableCollection<string>();

        // 오른쪽 "여러 개 등록" 입력
        public BulkTermDraft Bulk { get; } = new BulkTermDraft();

        [ObservableProperty]
        private string _filterText = string.Empty;

        [ObservableProperty]
        private string? _selectedIndex = AllIndex;

        [ObservableProperty]
        private string? _selectedCategory = AllIndex;

        [ObservableProperty]
        private bool _isEmpty;

        [ObservableProperty]
        private string _subTitle = string.Empty;

        public GlossaryViewModel(PageRequest request)
        {
            Request = request;
            Title = "용어 사전";
            _filterText = request.SearchText ?? string.Empty;
        }

        public override void Load()
        {
            Host.Worker.Run(Host.Glossary.GetAll, list =>
            {
                AllTerms = list;
                Bulk.SetExisting(list);
                RebuildCategories();
                RebuildIndexes();
                ApplyFilter();
            });
        }

        partial void OnFilterTextChanged(string value) => ApplyFilter();

        partial void OnSelectedIndexChanged(string? value) => ApplyFilter();

        partial void OnSelectedCategoryChanged(string? value) => ApplyFilter();

        private void RebuildCategories()
        {
            string? selected = SelectedCategory;
            List<string> names = AllTerms.Where(t => t.HasCategory).Select(t => t.Category)
                                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();

            CategoryNames.Clear();
            foreach (string name in names)
                CategoryNames.Add(name);

            Categories.Clear();
            Categories.Add(AllIndex);
            foreach (string name in names)
                Categories.Add(name);
            if (AllTerms.Any(t => !t.HasCategory))
                Categories.Add(TermModel.NoCategory);

            SelectedCategory = selected != null && Categories.Contains(selected) ? selected : AllIndex;
        }

        private void RebuildIndexes()
        {
            const string order = "ㄱㄴㄷㄹㅁㅂㅅㅇㅈㅊㅋㅌㅍㅎABCDEFGHIJKLMNOPQRSTUVWXYZ#";
            string? selected = SelectedIndex;

            Indexes.Clear();
            Indexes.Add(AllIndex);
            foreach (string index in AllTerms.Select(t => t.Index).Distinct().OrderBy(i => order.IndexOf(i[0])))
                Indexes.Add(index);

            SelectedIndex = selected != null && Indexes.Contains(selected) ? selected : AllIndex;
        }

        private void ApplyFilter()
        {
            string query = FilterText.Trim();
            bool allIndex = SelectedIndex == null || SelectedIndex == AllIndex;
            bool allCategory = SelectedCategory == null || SelectedCategory == AllIndex;

            IEnumerable<TermModel> found = AllTerms.Where(t => (allIndex || t.Index == SelectedIndex)
                                                            && (allCategory || t.CategoryText.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase))
                                                            && t.Matches(query));
            if (query.Length > 0)
                found = found.OrderBy(t => t.Rank(query));

            Terms.Clear();
            foreach (TermModel term in found)
                Terms.Add(new TermRow(term) { IsFocused = query.Length > 0 && term.Term.Equals(query, StringComparison.OrdinalIgnoreCase) });

            IsEmpty = Terms.Count == 0;
            SubTitle = Terms.Count == AllTerms.Count
                ? $"총 {AllTerms.Count}개 · 공부 기록과 별도로 관리하는 업무 용어"
                : $"{Terms.Count}개 (전체 {AllTerms.Count}개 중)";
        }

        [RelayCommand]
        private void ClearFilter()
        {
            FilterText = string.Empty;
            SelectedIndex = AllIndex;
            SelectedCategory = AllIndex;
        }

        // 오른쪽 입력칸의 여러 줄을 한 번에 등록 (이미 있는 용어는 설명을 덮어씀)
        [RelayCommand]
        private async Task RegisterBulk()
        {
            List<(string Term, string Meaning)> items = Bulk.GetValid();
            if (items.Count == 0 || !await EnsureLoginAsync())
                return;

            string category = Bulk.Category.Trim();
            Host.Worker.Run(() => Host.Glossary.AddMany(items, category), result =>
            {
                Host.Log.Write("Glossary", $"용어 등록 [{(category.Length > 0 ? category : TermModel.NoCategory)}]: 새로 {result.Added}개, 변경 {result.Updated}개 ({string.Join(", ", items.Select(i => i.Term).Take(10))}{(items.Count > 10 ? " ..." : "")})");
                Host.Toast.Enqueue(result.Updated > 0
                    ? $"새 용어 {result.Added}개, 설명 변경 {result.Updated}개"
                    : $"용어 {result.Added}개를 등록했습니다");
                Bulk.Clear();
                AfterChange();
            });
        }

        [RelayCommand]
        private async Task BeginEdit(TermRow row)
        {
            if (!await EnsureLoginAsync())
                return;

            foreach (TermRow other in Terms.Where(r => r.IsEditing))
                other.Cancel();
            row.Begin();
        }

        [RelayCommand]
        private void CancelEdit(TermRow row) => row.Cancel();

        [RelayCommand]
        private async Task SaveEdit(TermRow row)
        {
            string term = row.EditTerm.Trim();
            string meaning = row.EditMeaning.Trim();
            string category = row.EditCategory.Trim();
            if (category == TermModel.NoCategory)
                category = string.Empty;
            if (term.Length == 0 || meaning.Length == 0)
            {
                Host.Toast.Enqueue("용어와 설명을 모두 입력하세요");
                return;
            }
            if (!await EnsureLoginAsync())
                return;

            TermModel model = row.Model;
            Host.Worker.Run(() => Host.Glossary.Update(model.Id, term, meaning, category), () =>
            {
                Host.Log.Write("Glossary", model.Term == term
                    ? $"용어 수정: {term}"
                    : $"용어 수정: {model.Term} → {term}");
                Host.Toast.Enqueue("수정했습니다");
                AfterChange();
            },
            ex => Host.Toast.Enqueue("같은 용어가 이미 있습니다"));
        }

        [RelayCommand]
        private async Task DeleteTerm(TermRow row)
        {
            if (!await EnsureLoginAsync())
                return;

            TermModel model = row.Model;
            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "용어 삭제",
                Message = $"'{model.Term}' 용어를 삭제할까요?",
                ConfirmText = "삭제",
                Icon = "DeleteOutline",
            });
            if (!confirmed)
                return;

            Host.Worker.Run(() => Host.Glossary.Delete(model.Id), () =>
            {
                Host.Log.Write("Glossary", $"용어 삭제: {model.Term}");
                Host.Toast.Enqueue("삭제했습니다");
                AfterChange();
            });
        }

        // "용어 : 설명" 을 클립보드로
        [RelayCommand]
        private void CopyTerm(TermRow row)
        {
            try
            {
                Clipboard.SetText(row.Model.CopyText);
                Host.Toast.Enqueue("복사했습니다");
            }
            catch (Exception ex)
            {
                Host.Log.Error("Glossary", "클립보드 복사 실패", ex);
            }
        }

        private void AfterChange()
        {
            Host.Events.RaiseGlossaryChanged();
            Load();
        }
    }

    // 목록의 한 줄 (보기 / 바로 수정)
    public partial class TermRow : ObservableObject
    {
        public TermModel Model { get; }

        [ObservableProperty]
        private bool _isEditing;

        // 찾는 용어와 정확히 같은 줄 (강조)
        [ObservableProperty]
        private bool _isFocused;

        [ObservableProperty]
        private string _editTerm = string.Empty;

        [ObservableProperty]
        private string _editMeaning = string.Empty;

        [ObservableProperty]
        private string _editCategory = string.Empty;

        public TermRow(TermModel model)
        {
            Model = model;
        }

        public void Begin()
        {
            EditTerm = Model.Term;
            EditMeaning = Model.Meaning;
            EditCategory = Model.Category;
            IsEditing = true;
        }

        public void Cancel() => IsEditing = false;
    }
}

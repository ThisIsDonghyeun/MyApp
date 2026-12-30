using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using MyApp.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace MyApp.ViewModels
{
    // ② 공부 관리형 AI — AI 공부 관리 화면 (역할 나눔: Core/AiManagePrompts.cs 맨 위)
    //
    // 파일(메모장 · Word · PowerPoint · Excel · 한글 hwpx · PDF …)을 끌어다 놓으면
    //   ① 글자 뽑기         FileTextReader (작업 스레드)
    //   ② 넣을 곳 추천       StudySearch.SuggestTopics (BM25, 모델 없이 바로)
    //   ③ AI 정리 + 위치 결정  AiManagePrompts.Import → 제목 · 기존 항목 번호 또는 새 항목 제안 · 정리 노트
    //   ④ 확인 → 저장        새 항목이면 TopicRepository.Add 로 만들고 EntryRepository.Save
    // 파일 여러 개는 차례대로(한 번에 하나) AI 가 정리한다. CPU 모델은 동시에 돌리면 더 느려지기만 한다
    public partial class StudyManageAiViewModel : PageViewModelBase
    {
        private List<EntryModel> _entries = new List<EntryModel>();
        private CancellationTokenSource? _cts;
        private bool _processing;

        public LocalLlmService Ai => Host.Ai;

        public ObservableCollection<AiImportItem> Items { get; } = new ObservableCollection<AiImportItem>();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelection))]
        private AiImportItem? _selectedItem;

        public bool HasSelection => SelectedItem != null;

        // 기록을 넣을 수 있는 항목 / 새 항목을 만들 그룹 (ComboBox)
        public ObservableCollection<TopicModel> Topics { get; } = new ObservableCollection<TopicModel>();
        public ObservableCollection<string> Groups { get; } = new ObservableCollection<string>();

        // 파일을 넣으면 바로 AI 정리 (끄면 추천 위치만 보고 직접 정리)
        [ObservableProperty]
        private bool _autoRun = true;

        // 엑셀에 탭(시트)이 여러 개면 탭마다 따로 정리 (끄면 파일 하나 = 기록 하나)
        [ObservableProperty]
        private bool _splitSheets = true;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StopCommand))]
        private bool _isRunning;

        [ObservableProperty]
        private string _statusLine = string.Empty;

        [ObservableProperty]
        private string _summaryText = "파일을 넣어 주세요";

        public StudyManageAiViewModel()
        {
            Title = "AI 공부 관리";
            Items.CollectionChanged += (_, _) => UpdateSummary();
        }

        public override void Load()
        {
            Ai.RefreshState();
            Host.Worker.Run(
                () => (Entries: Host.Entries.GetAll(), Topics: Host.Topics.GetAll(), Groups: Host.Groups.GetAll()),
                data =>
                {
                    _entries = data.Entries;

                    // UI Assets 탭과 3D 뷰어 항목은 공부 기록을 넣는 곳이 아니므로 뺀다
                    Topics.Clear();
                    foreach (TopicModel topic in data.Topics.Where(t => t.GroupName != MenuCatalog.UiAssetsGroupName && t.Name != MenuCatalog.Model3DTopicName))
                        Topics.Add(topic);

                    Groups.Clear();
                    foreach (StudyGroupModel group in data.Groups.Where(g => g.Name != MenuCatalog.UiAssetsGroupName))
                        Groups.Add(group.Name);
                });
        }

        // 다른 화면으로 가면 AI 정리를 멈춘다 (저장 안 한 목록은 사라짐 → 화면에 안내)
        public override void OnLeave() => _cts?.Cancel();

        // ── 파일 넣기 ──

        [RelayCommand]
        private void PickFiles()
        {
            var dialog = new OpenFileDialog
            {
                Title = "공부 자료 파일 선택 (여러 개 가능)",
                Filter = FileTextReader.DialogFilter,
                Multiselect = true,
            };
            if (dialog.ShowDialog() == true)
                AddFiles(dialog.FileNames);
        }

        // 끌어다 놓기(View 코드 비하인드)와 [파일 고르기]가 같이 쓴다. 폴더를 놓으면 그 안의 파일들
        public void AddFiles(IEnumerable<string> paths)
        {
            var files = paths.SelectMany(p => Directory.Exists(p) ? Directory.GetFiles(p) : new[] { p })
                             .Where(p => !Path.GetFileName(p).StartsWith("~$"))   // Office 임시 파일
                             .ToList();

            foreach (string path in files)
            {
                if (Items.Any(i => string.Equals(i.FilePath, path, StringComparison.OrdinalIgnoreCase) && !i.IsSaved))
                    continue;

                var item = new AiImportItem(path);
                Watch(item);
                Items.Add(item);
                SelectedItem ??= item;
                _ = ReadAsync(item);
            }
        }

        private void Watch(AiImportItem item)
        {
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AiImportItem.State))
                    UpdateSummary();
            };
        }

        private async Task ReadAsync(AiImportItem item)
        {
            try
            {
                FileText file = await Task.Run(() => FileTextReader.Read(item.FilePath));
                Host.Log.Write("AI", $"파일 읽음: {item.FileName} ({file.Kind} · {file.Detail})");

                bool useAi = AutoRun && (Ai.HasModelFile || Ai.IsReady);
                List<AiImportItem> ready = SplitSheets && file.Sections.Count > 1
                    ? SplitIntoSheets(item, file)
                    : new List<AiImportItem> { item };
                if (ready[0] == item)
                    item.File = file;

                foreach (AiImportItem it in ready)
                {
                    Suggest(it);
                    it.State = useAi ? ImportState.Waiting : ImportState.Review;
                    if (!useAi && !Ai.HasModelFile && !Ai.IsReady)
                        it.Message = "AI 모델이 없어서 넣을 곳만 추천했어요 (위에서 모델을 받으면 AI 정리)";
                }

                if (useAi)
                    await ProcessQueueAsync();
            }
            catch (NotSupportedException ex)
            {
                item.State = ImportState.Failed;
                item.Message = ex.Message;
            }
            catch (Exception ex)
            {
                Host.Log.Error("AI", $"파일 읽기 실패: {item.FileName}", ex);
                item.State = ImportState.Failed;
                item.Message = "읽기 실패: " + ex.Message;
            }
        }

        // 엑셀 탭(시트)이 여러 개면: 파일 한 줄을 지우고 그 자리에 탭마다 한 줄씩 → 탭마다 따로 분류 · 정리 · 저장
        // (한 파일에 "WPF 바인딩", "센서 통신", "SQL 기초" 탭이 섞여 있으면 각각 다른 항목으로 가야 하므로)
        private List<AiImportItem> SplitIntoSheets(AiImportItem item, FileText file)
        {
            int index = Items.IndexOf(item);
            bool wasSelected = SelectedItem == item;
            Items.Remove(item);

            var sheets = new List<AiImportItem>();
            foreach (FileSection section in file.Sections)
            {
                var sheet = new AiImportItem(item.FilePath, file.ForSection(section), section.Name);
                Watch(sheet);
                Items.Insert(Math.Max(0, index) + sheets.Count, sheet);
                sheets.Add(sheet);
            }

            if (wasSelected || SelectedItem == null)
                SelectedItem = sheets[0];
            Host.Log.Write("AI", $"탭별로 나눔: {item.FileName} → {string.Join(", ", file.Sections.Select(s => s.Name))}");
            return sheets;
        }

        // 넣을 곳 후보 (모델 없이 바로). 후보가 있으면 1등을 골라 두고, 없으면 새 항목으로
        private void Suggest(AiImportItem item)
        {
            item.Suggestions.Clear();
            foreach (TopicSuggestion s in StudySearch.SuggestTopics(_entries, Topics.ToList(), item.Title, item.Text, 5))
                item.Suggestions.Add(s);

            item.NewGroup ??= Groups.FirstOrDefault();
            if (item.Suggestions.Count > 0)
            {
                item.SelectedTopic = item.Suggestions[0].Topic;
                item.UseNewTopic = false;
            }
            else
            {
                item.UseNewTopic = true;
                item.NewTopicName = item.Title.Length > 20 ? item.Title.Substring(0, 20) : item.Title;
            }
        }

        // ── AI 정리 (차례대로 하나씩) ──

        private async Task ProcessQueueAsync()
        {
            if (_processing)
                return;   // 이미 도는 중인 반복이 대기 중인 파일도 처리한다

            _processing = true;
            try
            {
                AiImportItem? next;
                while ((next = Items.FirstOrDefault(i => i.State == ImportState.Waiting)) != null)
                {
                    if (!await RunAiAsync(next))
                        break;   // 모델 준비 실패 / 멈춤 → 나머지는 대기로 남긴다
                }
            }
            finally
            {
                _processing = false;
            }
        }

        // 하나 정리. 계속해도 되면 true
        private async Task<bool> RunAiAsync(AiImportItem item)
        {
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            IsRunning = true;
            item.State = ImportState.Running;
            item.Message = string.Empty;
            item.Note = string.Empty;
            var watch = Stopwatch.StartNew();
            int pieces = 0;

            try
            {
                StatusLine = "모델 준비 중…";
                if (!await Ai.EnsureLoadedAsync())
                {
                    item.State = ImportState.Review;
                    item.Message = "AI 모델을 쓸 수 없어요: " + Ai.StatusText;
                    StatusLine = Ai.StatusText;
                    return false;
                }

                // 후보 = BM25 추천 먼저 + 나머지 항목 (작은 모델이 고르기 쉽게 최대 12개, 번호로).
                // 그룹마다 있는 '기본' 항목은 비슷한 기록이 있어서 추천된 경우만 넣는다.
                // (후보에 있으면 모델이 주제가 달라도 '기본' 을 골라 버려서, 새 항목을 제안하지 않음 — 7B 로 시험해서 확인)
                List<TopicModel> candidates = item.Suggestions.Select(s => s.Topic)
                    .Concat(Topics.Where(t => t.Name != MenuCatalog.DefaultTopicName))
                    .Distinct()
                    .Take(12)
                    .ToList();

                AiSettings settings = Host.Settings.Current.Ai;
                string prompt = AiManagePrompts.Import(item.FileName, item.File!, item.Text, candidates, Groups.ToList(), settings.MaxImportChars);

                StatusLine = $"{item.FileName} 읽는 중…";
                var raw = new StringBuilder();
                // 답의 첫머리를 "제목:" 으로 미리 써 두면(prefill) 모델이 정해 둔 형식을 이어 쓴다
                string output = await Ai.GenerateAsync(AiManagePrompts.System, prompt, settings.MaxImportTokens, 0.2f, piece =>
                {
                    pieces++;
                    raw.Append(piece);
                    item.Note = raw.ToString();
                    StatusLine = $"{item.FileName} 정리 중 · {pieces} 토큰";
                }, token, AiManagePrompts.Prefill);

                Apply(item, AiManagePrompts.ParseImport(output), candidates, output);
                item.State = ImportState.Review;
                StatusLine = $"{item.FileName} 정리 완료 · {watch.Elapsed.TotalSeconds:0}초";
                Host.Log.Write("AI", $"파일 정리: {item.FileName} → {item.PlaceText} ({watch.Elapsed.TotalSeconds:0}초, {pieces} 토큰)");
                return true;
            }
            catch (OperationCanceledException)
            {
                item.State = ImportState.Review;
                item.Note = string.Empty;
                item.Message = "AI 정리를 멈췄어요. 추천 위치로 원문만 저장하거나 [AI 로 정리] 를 다시 누르세요";
                StatusLine = "멈춤";
                return false;
            }
            catch (Exception ex)
            {
                Host.Log.Error("AI", $"파일 정리 실패: {item.FileName}", ex);
                item.State = ImportState.Review;
                item.Message = "AI 정리 실패: " + ex.Message;
                StatusLine = "실패: " + ex.Message;
                return true;   // 이 파일만 실패. 다음 파일은 계속
            }
            finally
            {
                IsRunning = false;
                _cts = null;
            }
        }

        // 모델의 답을 화면 값으로. 번호가 엉뚱하거나 없는 그룹을 말하면 BM25 추천을 그대로 둔다
        private void Apply(AiImportItem item, ImportPlan plan, List<TopicModel> candidates, string raw)
        {
            if (plan.Title.Length > 0)
                item.Title = plan.Title.Length > 60 ? plan.Title.Substring(0, 60) : plan.Title;

            if (plan.CandidateNumber >= 1 && plan.CandidateNumber <= candidates.Count)
            {
                item.SelectedTopic = candidates[plan.CandidateNumber - 1];
                item.UseNewTopic = false;
            }
            else if (plan.NewTopic.Length > 0)
            {
                // 그룹 이름은 띄어쓰기 · 대소문자를 무시하고 맞춘다 ("HW (Peripherals)" = "HW(Peripherals)", "HW" ⊂ "HW(Peripherals)")
                string asked = Squash(plan.NewGroup);
                string group = Groups.FirstOrDefault(g => Squash(g) == asked)
                    ?? Groups.FirstOrDefault(g => asked.Length >= 2 && (Squash(g).Contains(asked) || asked.Contains(Squash(g))))
                    ?? item.SelectedTopic?.GroupName
                    ?? Groups.FirstOrDefault()
                    ?? string.Empty;

                // 이미 같은 이름의 항목이 있으면 새로 만들지 않고 그걸 고른다
                TopicModel? same = Topics.FirstOrDefault(t => t.GroupName == group && string.Equals(t.Name, plan.NewTopic, StringComparison.OrdinalIgnoreCase));
                if (same != null)
                {
                    item.SelectedTopic = same;
                    item.UseNewTopic = false;
                }
                else
                {
                    item.NewGroup = group;
                    item.NewTopicName = plan.NewTopic.Length > 30 ? plan.NewTopic.Substring(0, 30) : plan.NewTopic;
                    item.UseNewTopic = true;
                }
            }

            item.AiReason = plan.Reason;
            item.Keywords = plan.Keywords;
            // 형식을 안 지켰으면(본문 구분 없음) 답 전체를 노트로
            item.Note = plan.Body.Length > 0 ? plan.Body : raw.Trim();
        }

        private static string Squash(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToLowerInvariant();

        // 다시 정리 (위치 · 제목 · 노트를 AI 가 다시 정함)
        [RelayCommand]
        private async Task RunAi(AiImportItem item)
        {
            if (item.File == null || item.IsRunning || item.IsSaved)
                return;
            if (!Ai.HasModelFile && !Ai.IsReady)
            {
                Host.Toast.Enqueue("먼저 위에서 AI 모델을 받아 주세요");
                return;
            }
            item.State = ImportState.Waiting;
            await ProcessQueueAsync();
        }

        // 지금 정리 중인 것을 멈추고, 대기 중인 것도 AI 없이 확인 상태로
        private bool CanStop() => IsRunning;

        [RelayCommand(CanExecute = nameof(CanStop))]
        private void Stop()
        {
            foreach (AiImportItem item in Items.Where(i => i.State == ImportState.Waiting))
                item.State = ImportState.Review;
            _cts?.Cancel();
        }

        // 후보 칩을 누르면 그 항목으로
        [RelayCommand]
        private void PickSuggestion(TopicSuggestion suggestion)
        {
            if (SelectedItem == null || !SelectedItem.CanEdit)
                return;
            SelectedItem.SelectedTopic = Topics.FirstOrDefault(t => t.Id == suggestion.Topic.Id) ?? suggestion.Topic;
            SelectedItem.UseNewTopic = false;
        }

        [RelayCommand]
        private void Remove(AiImportItem item)
        {
            if (item.IsRunning)
                _cts?.Cancel();
            Items.Remove(item);
            if (SelectedItem == item || SelectedItem == null)
                SelectedItem = Items.FirstOrDefault();
        }

        // ── 저장 ──

        [RelayCommand]
        private async Task Save(AiImportItem item)
        {
            if (!item.CanSave || !await EnsureLoginAsync())
                return;
            SaveOne(item);
        }

        // 확인 상태이고 넣을 곳이 정해진 것 모두
        [RelayCommand]
        private async Task SaveAll()
        {
            List<AiImportItem> ready = Items.Where(i => i.CanSave).ToList();
            if (ready.Count == 0)
            {
                Host.Toast.Enqueue("저장할 수 있는 파일이 없어요 (AI 정리 중이거나 넣을 곳이 미정)");
                return;
            }
            if (!await EnsureLoginAsync())
                return;
            foreach (AiImportItem item in ready)
                SaveOne(item);
        }

        private void SaveOne(AiImportItem item)
        {
            // 작업 스레드로 넘기기 전에 화면 값을 꺼내 둔다
            bool useNew = item.UseNewTopic;
            string group = item.NewGroup ?? string.Empty;
            string newName = item.NewTopicName.Trim();
            TopicModel? existing = item.SelectedTopic;
            var entry = new EntryModel
            {
                Title = item.Title.Trim(),
                Content = item.BuildContent(),
                Description = item.BuildDescription(),
            };
            item.State = ImportState.Reading;   // 저장하는 동안 버튼 막기

            Host.Worker.Run(() =>
            {
                TopicModel topic = useNew ? Host.Topics.Add(group, newName) : existing!;
                entry.TopicId = topic.Id;
                entry.TopicName = topic.Name;
                entry.GroupName = topic.GroupName;
                Host.Entries.Save(entry);
                return topic;
            },
            topic =>
            {
                item.SavedEntry = entry;
                item.State = ImportState.Saved;
                item.Message = $"{topic.FullName} 에 저장했어요";
                _entries.Insert(0, entry);   // 다음 파일의 추천에 바로 반영

                if (Topics.All(t => t.Id != topic.Id))
                {
                    Topics.Add(topic);
                    Host.Log.Write("Topic", $"항목 생성 (AI 공부 관리): {topic.FullName}");
                }
                Host.Log.Write("AI", $"파일 → 기록 저장: {item.FileName} → {topic.FullName} › {entry.Title}");
                Host.Events.RaiseTopicsChanged();
                Host.Toast.Enqueue($"저장: {topic.FullName} › {entry.Title}");
            },
            ex =>
            {
                item.State = ImportState.Review;
                item.Message = "저장 실패: " + ex.Message;
            });
        }

        // 저장한 기록을 원래 기록 화면에서 보기
        [RelayCommand]
        private void OpenSaved(AiImportItem item)
        {
            if (item.SavedEntry is not EntryModel e)
                return;
            var topic = new TopicModel { Id = e.TopicId, GroupName = e.GroupName, Name = e.TopicName };
            Host.Navigator.Go(PageRequest.TopicEntries(topic, e));
        }

        private void UpdateSummary()
        {
            if (Items.Count == 0)
            {
                SummaryText = "파일을 넣어 주세요";
                return;
            }
            int waiting = Items.Count(i => i.State is ImportState.Reading or ImportState.Waiting or ImportState.Running);
            int review = Items.Count(i => i.IsReview);
            int saved = Items.Count(i => i.IsSaved);
            int failed = Items.Count(i => i.IsFailed);
            SummaryText = $"파일 {Items.Count}개 · 처리 중 {waiting} · 확인 {review} · 저장 {saved}" + (failed > 0 ? $" · 실패 {failed}" : string.Empty);
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using MyApp.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Windows;

namespace MyApp.ViewModels
{
    // AI 공부 도우미 화면
    //  왼쪽 : 자연어 질문 → 기록 찾기(BM25, 바로) → [AI 에게 묻기] 면 검색어 넓히기 + 찾은 기록으로 답하기
    //  오른쪽: 고른 기록 하나로 요약 · 다시 설명 · 복습 문제 · 관련 기록 · 심화 개념
    //
    // 흐름 = RAG (Retrieval-Augmented Generation): ① 찾고(StudySearch) ② 프롬프트에 붙여(AiPrompts) ③ 모델이 쓴다(LocalLlmService)
    public partial class StudyAiViewModel : PageViewModelBase
    {
        private readonly PageRequest _request;
        private List<EntryModel> _all = new List<EntryModel>();
        private CancellationTokenSource? _cts;

        public LocalLlmService Ai => Host.Ai;

        // ── 왼쪽: 찾기 ──
        [ObservableProperty]
        private string _question = string.Empty;

        // 찾은 기록 (질문 전에는 최근 기록)
        public ObservableCollection<AiHit> Results { get; } = new ObservableCollection<AiHit>();

        [ObservableProperty]
        private AiHit? _selectedResult;

        [ObservableProperty]
        private string _resultsTitle = "최근 기록";

        // AI 가 넓혀 준 검색어 (칩으로 표시)
        public ObservableCollection<string> Keywords { get; } = new ObservableCollection<string>();

        [ObservableProperty]
        private bool _hasKeywords;

        // ── 오른쪽: 고른 기록 ──
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasFocus))]
        [NotifyCanExecuteChangedFor(nameof(RunEntryTaskCommand), nameof(OpenEntryCommand))]
        private EntryModel? _focusEntry;

        public bool HasFocus => FocusEntry != null;

        // 고른 기록과 가까운 기록 (바로 계산, 칩으로 표시)
        public ObservableCollection<AiHit> RelatedHits { get; } = new ObservableCollection<AiHit>();

        [ObservableProperty]
        private bool _hasRelated;

        // ── 결과 ──
        [ObservableProperty]
        private string _output = string.Empty;

        [ObservableProperty]
        private string _outputTitle = string.Empty;

        [ObservableProperty]
        private string _statusLine = string.Empty;

        // 답의 근거로 쓴 기록 ([1], [2] …)
        public ObservableCollection<AiHit> UsedHits { get; } = new ObservableCollection<AiHit>();

        [ObservableProperty]
        private bool _hasUsedHits;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsWaitingFirstPiece))]
        [NotifyCanExecuteChangedFor(nameof(AskCommand), nameof(RunEntryTaskCommand), nameof(StopCommand))]
        private bool _isRunning;

        // 프롬프트를 읽는 동안(첫 글자가 나오기 전)은 아무것도 안 보이므로 따로 안내
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsWaitingFirstPiece))]
        private bool _hasFirstPiece;

        public bool IsWaitingFirstPiece => IsRunning && !HasFirstPiece;

        public bool HasOutput => Output.Length > 0;

        partial void OnOutputChanged(string value) => OnPropertyChanged(nameof(HasOutput));

        public StudyAiViewModel(PageRequest request)
        {
            _request = request;
            Title = "AI 공부 도우미";
        }

        public override void Load()
        {
            Ai.RefreshState();
            Host.Worker.Run(Host.Entries.GetAll, list =>
            {
                _all = list;
                ShowRecent();

                if (_request.Entry != null)
                    FocusEntry = _all.FirstOrDefault(e => e.Id == _request.Entry.Id) ?? _request.Entry;
            });
        }

        // 다른 화면으로 가면 만들던 답은 멈춘다 (CPU 를 계속 쓰지 않게). 모델 받기는 계속
        public override void OnLeave() => _cts?.Cancel();

        private void ShowRecent()
        {
            ResultsTitle = "최근 기록";
            Results.Clear();
            foreach (EntryModel entry in _all.Take(30))
                Results.Add(new AiHit { Entry = entry });
        }

        partial void OnSelectedResultChanged(AiHit? value)
        {
            if (value != null)
                FocusEntry = value.Entry;
        }

        partial void OnFocusEntryChanged(EntryModel? value)
        {
            // 관련 기록은 모델 없이 바로 (BM25)
            RelatedHits.Clear();
            if (value != null)
            {
                foreach (AiHit hit in StudySearch.Related(_all, value, 5))
                    RelatedHits.Add(hit);
            }
            HasRelated = RelatedHits.Count > 0;
        }

        // ── 찾기 (모델 없이 바로) ──
        [RelayCommand]
        private void Search()
        {
            string q = Question.Trim();
            Keywords.Clear();
            HasKeywords = false;
            if (q.Length == 0)
            {
                ShowRecent();
                return;
            }

            ShowHits(StudySearch.Search(_all, q, null, 12));
        }

        private void ShowHits(List<AiHit> hits)
        {
            Results.Clear();
            foreach (AiHit hit in hits)
                Results.Add(hit);
            ResultsTitle = hits.Count > 0 ? $"찾은 기록 {hits.Count}개" : "찾은 기록 없음";
        }

        // ── AI 에게 묻기: 검색어 넓히기 → 다시 찾기 → 찾은 기록으로 답 ──
        private bool CanRun() => !IsRunning;

        [RelayCommand(CanExecute = nameof(CanRun))]
        private async Task Ask()
        {
            string q = Question.Trim();
            if (q.Length == 0)
            {
                Host.Toast.Enqueue("질문을 먼저 적어 주세요");
                return;
            }

            AiSettings settings = Host.Settings.Current.Ai;
            await RunAsync($"질문: {q}", async token =>
            {
                // ① 검색어 넓히기 (짧은 답, 온도 0 = 가장 그럴듯한 단어만)
                StatusLine = "검색어 넓히는 중…";
                string keywordText = await Ai.GenerateAsync(AiPrompts.System, AiPrompts.Keywords(q), 48, 0f, _ => { }, token);
                List<string> words = AiPrompts.ParseKeywords(keywordText);
                Keywords.Clear();
                foreach (string w in words)
                    Keywords.Add(w);
                HasKeywords = Keywords.Count > 0;

                // ② 질문 + 넓힌 검색어로 다시 찾기
                List<AiHit> hits = StudySearch.Search(_all, q, words, 12);
                ShowHits(hits);

                // ③ 위쪽 4개를 근거로 답하기
                List<AiHit> used = hits.Take(4).ToList();
                SetUsed(used);
                StatusLine = $"기록 {used.Count}개를 읽고 답을 쓰는 중…";
                return AiPrompts.Answer(q, used, settings.MaxRecordChars);
            });
        }

        // ── 기록 하나로: 요약 / 다시 설명 / 복습 문제 / 관련 기록 / 심화 ──
        private bool CanRunEntryTask(AiTask task) => !IsRunning && FocusEntry != null;

        [RelayCommand(CanExecute = nameof(CanRunEntryTask))]
        private async Task RunEntryTask(AiTask task)
        {
            EntryModel entry = FocusEntry!;
            int maxChars = Host.Settings.Current.Ai.MaxRecordChars;
            string title = task switch
            {
                AiTask.Summary => "요약",
                AiTask.Explain => "개념 다시 설명",
                AiTask.Quiz => "복습 문제",
                AiTask.Related => "관련 기록 연결",
                AiTask.Deeper => "심화 개념",
                _ => task.ToString(),
            };

            await RunAsync($"{title} · {entry.Title}", token =>
            {
                // CPU 는 프롬프트(기록)를 먼저 다 읽어야 첫 글자를 쓴다 → 그동안 안내
                StatusLine = "기록을 읽는 중…";
                if (task == AiTask.Related)
                {
                    List<AiHit> related = RelatedHits.Take(4).ToList();
                    SetUsed(related);
                    return Task.FromResult(AiPrompts.Related(entry, related, maxChars));
                }

                SetUsed(new List<AiHit>());
                return Task.FromResult(AiPrompts.ForEntry(task, entry, maxChars));
            });
        }

        // 근거 기록에 [1], [2] … 번호 붙이기
        private void SetUsed(List<AiHit> hits)
        {
            UsedHits.Clear();
            for (int i = 0; i < hits.Count; i++)
            {
                hits[i].Ref = i + 1;
                UsedHits.Add(hits[i]);
            }
            HasUsedHits = UsedHits.Count > 0;
        }

        // 공통 실행 틀: 모델 준비 → 프롬프트 만들기 → 조각을 받아 Output 에 이어 붙이기 → 시간/속도 표시
        private async Task RunAsync(string title, Func<CancellationToken, Task<string>> buildPrompt)
        {
            if (Ai.IsMissing || Ai.IsDownloading)
            {
                Host.Toast.Enqueue("먼저 위에서 AI 모델을 받아 주세요");
                return;
            }

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            IsRunning = true;
            HasFirstPiece = false;
            OutputTitle = title;
            Output = string.Empty;
            var text = new StringBuilder();
            var watch = Stopwatch.StartNew();
            int pieces = 0;

            try
            {
                StatusLine = "모델 준비 중…";
                if (!await Ai.EnsureLoadedAsync())
                {
                    StatusLine = Ai.StatusText;
                    return;
                }

                string prompt = await buildPrompt(token);
                AiSettings settings = Host.Settings.Current.Ai;

                var firstAt = TimeSpan.Zero;
                await Ai.GenerateAsync(AiPrompts.System, prompt, settings.MaxAnswerTokens, 0.4f, piece =>
                {
                    if (pieces++ == 0)
                    {
                        firstAt = watch.Elapsed;
                        HasFirstPiece = true;
                    }
                    text.Append(piece);
                    Output = text.ToString();
                    double perSecond = pieces / Math.Max(0.1, (watch.Elapsed - firstAt).TotalSeconds);
                    StatusLine = $"쓰는 중 · {pieces} 토큰 · {perSecond:0.0} 토큰/초";
                }, token);

                StatusLine = $"완료 · {watch.Elapsed.TotalSeconds:0}초 (읽기 {firstAt.TotalSeconds:0}초 + 쓰기) · {pieces} 토큰";
                Host.Log.Write("AI", $"{title} ({watch.Elapsed.TotalSeconds:0}초, {pieces} 토큰)");
            }
            catch (OperationCanceledException)
            {
                StatusLine = $"멈춤 · {watch.Elapsed.TotalSeconds:0}초";
            }
            catch (Exception ex)
            {
                Host.Log.Error("AI", title + " 실패", ex);
                StatusLine = "실패: " + ex.Message;
            }
            finally
            {
                IsRunning = false;
                _cts = null;
            }
        }

        [RelayCommand(CanExecute = nameof(IsRunning))]
        private void Stop() => _cts?.Cancel();

        [RelayCommand]
        private void CopyOutput()
        {
            if (Output.Length == 0)
                return;
            Clipboard.SetText(Output);
            Host.Toast.Enqueue("복사했습니다");
        }

        // 칩(관련 기록 · 근거 기록)을 누르면 그 기록을 고른다
        [RelayCommand]
        private void Focus(AiHit hit) => FocusEntry = hit.Entry;

        // 고른 기록을 원래 기록 화면에서 보기
        private bool CanOpenEntry() => FocusEntry != null;

        [RelayCommand(CanExecute = nameof(CanOpenEntry))]
        private void OpenEntry()
        {
            EntryModel e = FocusEntry!;
            var topic = new TopicModel { Id = e.TopicId, GroupName = e.GroupName, Name = e.TopicName };
            Host.Navigator.Go(PageRequest.TopicEntries(topic, e));
        }

        // ── 모델 카드 ──
        [RelayCommand]
        private Task Download(AiModelPreset preset) => Ai.DownloadAsync(preset);

        [RelayCommand]
        private void CancelDownload() => Ai.CancelDownload();

        [RelayCommand]
        private void PickModel()
        {
            var dialog = new OpenFileDialog
            {
                Title = "GGUF 모델 파일 선택",
                Filter = "GGUF 모델|*.gguf",
                InitialDirectory = Ai.ModelFolder,
            };
            if (dialog.ShowDialog() == true)
            {
                Ai.UseModelFile(dialog.FileName);
                Host.Log.Write("AI", $"모델 바꿈: {dialog.FileName}");
            }
        }

        [RelayCommand]
        private void OpenModelFolder()
        {
            System.IO.Directory.CreateDirectory(Ai.ModelFolder);
            Process.Start(new ProcessStartInfo(Ai.ModelFolder) { UseShellExecute = true });
        }
    }
}

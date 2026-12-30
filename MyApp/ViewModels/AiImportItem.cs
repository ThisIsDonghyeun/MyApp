using CommunityToolkit.Mvvm.ComponentModel;
using MaterialDesignThemes.Wpf;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;
using System.IO;

namespace MyApp.ViewModels
{
    // 가져오는 파일 한 개의 진행 상태 (AI 공부 관리 화면 왼쪽 목록 한 줄 + 오른쪽 상세)
    //  읽는 중 → AI 대기 → AI 정리 중 → 확인 (위치 · 제목 · 노트 고치기) → 저장됨
    //                                    ↘ 읽기 실패
    public enum ImportState
    {
        Reading,
        Waiting,
        Running,
        Review,
        Saved,
        Failed,
    }

    public partial class AiImportItem : ObservableObject
    {
        public AiImportItem(string path)
        {
            FilePath = path;
            FileName = Path.GetFileName(path);
            Title = Path.GetFileNameWithoutExtension(path);
            Icon = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".docx" or ".doc" or ".hwpx" or ".hwp" => PackIconKind.FileWordOutline,
                ".pptx" or ".ppt" => PackIconKind.FilePowerpointOutline,
                ".xlsx" or ".xls" or ".csv" or ".tsv" => PackIconKind.FileExcelOutline,
                ".pdf" => PackIconKind.FilePdfBox,
                ".txt" or ".md" or ".log" => PackIconKind.FileDocumentOutline,
                _ => PackIconKind.FileCodeOutline,
            };
        }

        // 엑셀 탭(시트) 하나를 따로 정리할 때: 이미 읽은 시트 글자를 받고, 이름은 "파일.xlsx › 시트"
        public AiImportItem(string path, FileText sheet, string sheetName) : this(path)
        {
            SheetName = sheetName;
            FileName = $"{Path.GetFileName(path)} › {sheetName}";
            Title = sheetName;
            File = sheet;
        }

        public string FilePath { get; }

        // 화면 · 프롬프트 · 로그에 쓰는 이름 (탭이면 "파일.xlsx › 시트")
        public string FileName { get; }

        // 엑셀 탭에서 나온 항목이면 시트 이름 (아니면 null)
        public string? SheetName { get; }
        public PackIconKind Icon { get; }

        // 파일에서 뽑은 글자 (읽기 전에는 null)
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(KindText), nameof(Text))]
        private FileText? _file;

        public string Text => File?.Text ?? string.Empty;
        public string KindText => File == null ? string.Empty : $"{File.Kind} · {File.Detail}";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StateText), nameof(IsRunning), nameof(IsReview), nameof(IsSaved), nameof(IsFailed), nameof(CanEdit), nameof(CanSave))]
        private ImportState _state = ImportState.Reading;

        public bool IsRunning => State == ImportState.Running;
        public bool IsReview => State == ImportState.Review;
        public bool IsSaved => State == ImportState.Saved;
        public bool IsFailed => State == ImportState.Failed;

        // 저장 전 (확인 / AI 대기 상태) 에는 고칠 수 있다
        public bool CanEdit => State is ImportState.Review or ImportState.Waiting;

        public string StateText => State switch
        {
            ImportState.Reading => "읽는 중…",
            ImportState.Waiting => "AI 정리 대기",
            ImportState.Running => "AI 정리 중…",
            ImportState.Review => HasNote ? "확인 후 저장" : "위치만 추천됨 · 확인 후 저장",
            ImportState.Saved => "저장됨",
            ImportState.Failed => "읽기 실패",
            _ => string.Empty,
        };

        // 못 읽은 이유 / AI 실패 안내
        [ObservableProperty]
        private string _message = string.Empty;

        // ── 넣을 곳: 기존 항목 또는 새 항목 ──

        // BM25 로 바로 계산한 항목 후보 (칩)
        public ObservableCollection<TopicSuggestion> Suggestions { get; } = new ObservableCollection<TopicSuggestion>();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(UseExisting), nameof(PlaceText), nameof(CanSave))]
        private bool _useNewTopic;

        // 라디오 버튼 두 개가 한 값을 나눠 쓰도록
        public bool UseExisting
        {
            get => !UseNewTopic;
            set => UseNewTopic = !value;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PlaceText), nameof(CanSave))]
        private TopicModel? _selectedTopic;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PlaceText), nameof(CanSave))]
        private string? _newGroup;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PlaceText), nameof(CanSave))]
        private string _newTopicName = string.Empty;

        public string PlaceText => UseNewTopic
            ? (NewTopicName.Trim().Length > 0 ? $"새 항목 제안: {NewGroup} › {NewTopicName.Trim()}" : "새 항목 (이름 필요)")
            : SelectedTopic?.FullName ?? "넣을 곳 미정";

        // AI 가 그 위치를 고른 이유
        [ObservableProperty]
        private string _aiReason = string.Empty;

        [ObservableProperty]
        private string _keywords = string.Empty;

        // ── 기록 내용 ──

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        private string _title = string.Empty;

        // AI 정리 노트 (Markdown). AI 가 쓰는 동안 조각이 여기에 이어 붙는다
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNote), nameof(StateText))]
        private string _note = string.Empty;

        public bool HasNote => Note.Trim().Length > 0;

        // 정리 노트 아래에 원문도 같이 저장할지
        [ObservableProperty]
        private bool _includeOriginal = true;

        public bool CanSave => State == ImportState.Review && Title.Trim().Length > 0 &&
                               (UseNewTopic ? !string.IsNullOrEmpty(NewGroup) && NewTopicName.Trim().Length > 0 : SelectedTopic != null);

        // 저장한 기록 ([기록 보기])
        public EntryModel? SavedEntry { get; set; }

        // 저장할 내용: 정리 노트 (+ 원문). 노트가 없으면 원문만
        public string BuildContent()
        {
            if (!HasNote)
                return Text;
            if (!IncludeOriginal)
                return Note.Trim();
            return $"{Note.Trim()}\r\n\r\n── 원문: {FileName} ──\r\n{Text}";
        }

        public string BuildDescription()
        {
            string text = $"가져온 파일: {FileName} ({KindText}, {DateTime.Now:yyyy-MM-dd})";
            if (Keywords.Length > 0)
                text += $"\r\n키워드: {Keywords}";
            return text;
        }
    }
}

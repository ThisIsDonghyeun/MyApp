using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 등록 화면에서 입력 중인 내용 묶음
    public partial class EntryDraft : ObservableObject
    {
        // 0 이면 새 기록, 아니면 수정 중인 기록의 Id
        public long Id { get; private set; }

        [ObservableProperty]
        private string _title = string.Empty;

        [ObservableProperty]
        private string _content = string.Empty;

        [ObservableProperty]
        private string _description = string.Empty;

        // 본문 서식 (형광펜 · 글자색). Content 와 함께 RichNoteBox 가 채운다
        [ObservableProperty]
        private string _richContent = string.Empty;

        // 화면에 보여줄 이미지 (새로 고른 파일 or 이미 저장된 파일)
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasImage))]
        private string? _previewImagePath;

        public bool HasImage => PreviewImagePath != null;

        // 이번에 새로 고른 파일 (저장할 때 앱 폴더로 복사됨)
        public string? PickedImageFile { get; private set; }

        // 수정 시작할 때 이미 저장되어 있던 이미지
        public string? OriginalImagePath { get; private set; }

        public void LoadFrom(EntryModel entry)
        {
            Id = entry.Id;
            Title = entry.Title;
            Content = entry.Content;
            RichContent = entry.RichContent;
            Description = entry.Description;
            OriginalImagePath = entry.ImagePath;
            PreviewImagePath = entry.ImagePath;
        }

        public void SetImage(string file)
        {
            PickedImageFile = file;
            PreviewImagePath = file;
        }

        public void ClearImage()
        {
            PickedImageFile = null;
            PreviewImagePath = null;
        }

        // 기존 이미지를 바꾸거나 지웠으면 true → 저장 후 예전 파일 삭제
        public bool IsOriginalImageReplaced => OriginalImagePath != null && PreviewImagePath != OriginalImagePath;

        // 문제가 있으면 안내 문구, 없으면 null
        public string? Validate(TopicModel? topic)
        {
            if (topic == null)
                return "항목을 선택하세요.";
            if (string.IsNullOrWhiteSpace(Title))
                return "제목을 입력하세요.";
            if (string.IsNullOrWhiteSpace(Content) && !HasImage)
                return "내용을 입력하거나 이미지를 올려 주세요.";
            return null;
        }

        // DB 에 저장할 모델로 변환 (이미지 경로는 복사 후 채운다)
        public EntryModel ToEntry(long topicId)
        {
            return new EntryModel
            {
                Id = Id,
                TopicId = topicId,
                Title = Title.Trim(),
                Content = Content,
                RichContent = RichContent,
                Description = Description,
                ImagePath = PickedImageFile == null ? PreviewImagePath : null,
            };
        }
    }
}

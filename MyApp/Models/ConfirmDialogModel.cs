namespace MyApp.Models
{
    // 확인/취소 팝업 내용. Themes/Dialogs.xaml 에서 모양을 정한다.
    public class ConfirmDialogModel
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string ConfirmText { get; set; } = "확인";
        public string CancelText { get; set; } = "취소";

        // MaterialDesign PackIcon 이름 (예: "Power", "DeleteOutline")
        public string Icon { get; set; } = "HelpCircleOutline";
    }
}
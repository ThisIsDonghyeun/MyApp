using MyApp.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace MyApp.Views
{
    // AI 공부 관리 화면. 파일 끌어다 놓기만 여기서 받고(화면 이벤트), 나머지 동작은 StudyManageAiViewModel
    public partial class StudyManageAiView : UserControl
    {
        public StudyManageAiView()
        {
            InitializeComponent();
        }

        // 끌고 들어오는 동안: 파일이면 "복사" 커서, 아니면 금지 커서
        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        // 놓으면: 탐색기가 넘겨준 파일 경로 배열 → ViewModel
        private void OnDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && DataContext is StudyManageAiViewModel vm)
                vm.AddFiles(paths);
        }
    }
}

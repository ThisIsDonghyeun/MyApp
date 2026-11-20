using MyApp.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace MyApp.Views
{
    public partial class EntryEditorView : UserControl
    {
        public EntryEditorView()
        {
            InitializeComponent();
        }

        // 이미지 파일을 끌어다 놓기
        private void DropArea_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void DropArea_Drop(object sender, DragEventArgs e)
        {
            if (DataContext is EntryEditorViewModel vm && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                vm.DropImage(files[0]);
        }
    }
}
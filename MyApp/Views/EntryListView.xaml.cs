using MyApp.ViewModels;
using System.Windows.Controls;
using System.Windows.Input;

namespace MyApp.Views
{
    public partial class EntryListView : UserControl
    {
        public EntryListView()
        {
            InitializeComponent();
        }

        // 이미지 뷰어에서 마우스 휠 = 확대/축소 (스크롤 대신)
        private void Viewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is not EntryListViewModel vm)
                return;

            if (e.Delta > 0)
                vm.Viewer.ZoomIn();
            else
                vm.Viewer.ZoomOut();

            e.Handled = true;
        }
    }
}
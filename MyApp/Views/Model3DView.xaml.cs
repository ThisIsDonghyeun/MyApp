using MyApp.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace MyApp.Views
{
    // 3D 뷰어 화면.
    // 3D 안쪽 객체(ModelVisual3D, GridLinesVisual3D)는 FrameworkElement 가 아니라서 DataContext 를 물려받지 못한다.
    // 그래서 ViewModel 의 값이 바뀌면 여기서 직접 넣어 준다. (카메라 맞춤도 View 의 일이라 여기서)
    public partial class Model3DView : UserControl
    {
        private Model3DViewModel? _vm;

        public Model3DView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_vm != null)
            {
                _vm.PropertyChanged -= OnViewModelChanged;
                _vm.ZoomRequested -= ZoomToModel;
            }

            _vm = DataContext as Model3DViewModel;
            if (_vm == null)
                return;

            _vm.PropertyChanged += OnViewModelChanged;
            _vm.ZoomRequested += ZoomToModel;
            ModelHost.Content = _vm.CurrentModel;
            FloorGrid.Visible = _vm.ShowGrid;
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_vm == null)
                return;

            if (e.PropertyName == nameof(Model3DViewModel.CurrentModel))
                ModelHost.Content = _vm.CurrentModel;
            else if (e.PropertyName == nameof(Model3DViewModel.ShowGrid))
                FloorGrid.Visible = _vm.ShowGrid;
        }

        // 모델 전체가 보이게 카메라 이동 (0.4초 애니메이션)
        private void ZoomToModel()
        {
            if (ModelHost.Content != null)
                Viewport.ZoomExtents(ModelHost.Content.Bounds, 400);
        }

        // STL 파일 끌어다 놓기 → 업로드
        private void Viewer_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Viewer_Drop(object sender, DragEventArgs e)
        {
            if (_vm != null && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                _vm.ImportFiles(files);
        }
    }
}

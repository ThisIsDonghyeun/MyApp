using ICSharpCode.AvalonEdit.Highlighting;
using MyApp.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MyApp.Views
{
    // 공부 노트 화면.
    //  - MdXaml 의 링크 클릭 콜백(OnHyperLinkClicked)은 DependencyProperty 가 아니라 바인딩할 수 없음 → 여기서 ViewModel 에 연결
    //  - AvalonEdit 의 Text 도 바인딩이 안 되는 일반 속성 → ViewModel 이 CodeRequested 를 알리면 여기서 넣고 줄 이동
    // (같은 이유로 3D 뷰어도 code-behind 를 쓴다: 공부 노트 19)
    public partial class StudyView : UserControl
    {
        private StudyViewModel? _vm;

        public StudyView()
        {
            InitializeComponent();
            Viewer.OnHyperLinkClicked = url => _vm?.OpenLink(url);
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_vm != null)
                _vm.CodeRequested -= ShowCode;
            _vm = DataContext as StudyViewModel;
            if (_vm != null)
                _vm.CodeRequested += ShowCode;
        }

        private void ShowCode()
        {
            if (_vm == null)
                return;

            // 확장자로 색칠 규칙 고르기 (.xaml 은 XML 규칙)
            string ext = Path.GetExtension(_vm.CodeFilePath).ToLowerInvariant();
            CodeEditor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinitionByExtension(ext == ".xaml" ? ".xml" : ext);
            CodeEditor.Text = _vm.CodeText;

            // 레이아웃이 끝난 뒤에 줄로 이동해야 정확히 가운데로 온다
            Dispatcher.BeginInvoke(() =>
            {
                int line = Math.Clamp(_vm.CodeLine, 1, CodeEditor.Document.LineCount);
                var documentLine = CodeEditor.Document.GetLineByNumber(line);
                CodeEditor.ScrollTo(line, 0);
                CodeEditor.Select(documentLine.Offset, documentLine.Length);
                CodeEditor.TextArea.Caret.Line = line;
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}

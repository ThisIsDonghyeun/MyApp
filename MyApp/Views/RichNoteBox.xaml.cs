using MyApp.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace MyApp.Views
{
    // 형광펜 · 글자색 본문 상자.
    //
    // RichTextBox 의 Document(FlowDocument) 는 의존성 속성이 아니라서 바인딩할 수 없다 (노트 33).
    // → 이 상자가 바인딩 가능한 속성 두 개를 대신 내놓고, 안에서 FlowDocument 와 서로 바꿔 준다.
    //   DocumentJson : 서식 포함 저장값 (RichNoteFormat 의 JSON, 서식이 없으면 "")
    //   PlainText    : 본문 글자만 (검색 · AI · 목록 미리보기가 쓰는 원래 Content)
    //
    // 편집 모드      : 글자를 고칠 때마다 두 속성을 갱신 (TwoWay 바인딩으로 Draft 에 들어감)
    // 읽기 모드(IsReadOnly): 글자는 못 고치고 칠하기만 → 칠할 때마다 MarksChangedCommand(json) 실행 (화면이 DB 에 저장)
    public partial class RichNoteBox : UserControl
    {
        // 내가 속성을 바꾸는 중(true)이면 "속성이 바뀜 → 문서 다시 만들기" 를 건너뛴다 (무한 반복 방지)
        private bool _pushing;

        // 문서를 새로 넣는 중(true)이면 TextChanged 를 무시
        private bool _loading;

        public RichNoteBox()
        {
            InitializeComponent();
            Editor.TextChanged += Editor_TextChanged;

            // 웹/워드에서 붙여 넣을 때 딸려 오는 글꼴 · 색은 버리고 글자만
            DataObject.AddPastingHandler(Editor, OnPasting);
            Rebuild();
        }

        // ── 바인딩할 수 있는 속성들 ──

        public static readonly DependencyProperty DocumentJsonProperty = DependencyProperty.Register(
            nameof(DocumentJson), typeof(string), typeof(RichNoteBox),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSourceChanged));

        public string DocumentJson
        {
            get => (string)GetValue(DocumentJsonProperty);
            set => SetValue(DocumentJsonProperty, value);
        }

        public static readonly DependencyProperty PlainTextProperty = DependencyProperty.Register(
            nameof(PlainText), typeof(string), typeof(RichNoteBox),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSourceChanged));

        public string PlainText
        {
            get => (string)GetValue(PlainTextProperty);
            set => SetValue(PlainTextProperty, value);
        }

        public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
            nameof(IsReadOnly), typeof(bool), typeof(RichNoteBox), new PropertyMetadata(false, OnIsReadOnlyChanged));

        public bool IsReadOnly
        {
            get => (bool)GetValue(IsReadOnlyProperty);
            set => SetValue(IsReadOnlyProperty, value);
        }

        // 읽기 모드에서 칠했을 때 실행 (매개변수 = 새 DocumentJson)
        public static readonly DependencyProperty MarksChangedCommandProperty = DependencyProperty.Register(
            nameof(MarksChangedCommand), typeof(ICommand), typeof(RichNoteBox));

        public ICommand? MarksChangedCommand
        {
            get => (ICommand?)GetValue(MarksChangedCommandProperty);
            set => SetValue(MarksChangedCommandProperty, value);
        }

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (RichNoteBox)d;
            if (!box._pushing)
                box.Rebuild();
        }

        private static void OnIsReadOnlyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (RichNoteBox)d;
            box.Editor.IsReadOnly = (bool)e.NewValue;
            box.ToolbarLabel.Text = (bool)e.NewValue ? "선택해서 칠하기" : "서식";
        }

        // 저장값 → 화면 문서
        private void Rebuild()
        {
            _loading = true;
            Editor.Document = RichNoteFormat.ToDocument(DocumentJson, PlainText);
            _loading = false;
        }

        // 화면 문서 → 저장값 (편집 모드에서 글자/서식이 바뀔 때마다)
        private void Editor_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || IsReadOnly)
                return;

            (string json, string plain) = RichNoteFormat.FromDocument(Editor.Document);
            _pushing = true;
            // SetCurrentValue: 값만 바꾸고 바인딩은 그대로 둔다 (SetValue 를 쓰면 바인딩이 끊길 수 있음)
            SetCurrentValue(DocumentJsonProperty, json);
            SetCurrentValue(PlainTextProperty, plain);
            _pushing = false;
        }

        // ── 툴바 ──

        private void Highlight_Click(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is string key && RichNoteFormat.FindHighlight(key) is RichNoteColor color)
                Apply(TextElement.BackgroundProperty, color.Brush);
        }

        private void TextColor_Click(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is string key && RichNoteFormat.FindTextColor(key) is RichNoteColor color)
                Apply(TextElement.ForegroundProperty, color.Brush);
        }

        private void Bold_Click(object sender, RoutedEventArgs e)
        {
            // 선택한 곳이 이미 굵으면 보통으로, 아니면 굵게
            object current = Editor.Selection.GetPropertyValue(TextElement.FontWeightProperty);
            bool isBold = current is FontWeight weight && weight >= FontWeights.SemiBold;
            Apply(TextElement.FontWeightProperty, isBold ? FontWeights.Normal : FontWeights.Bold);
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            if (Editor.Selection.IsEmpty)
            {
                AppHost.Instance.Toast.Enqueue("서식을 지울 글자를 먼저 선택하세요");
                return;
            }

            // 선택한 곳에 직접 칠한 값(색 · 굵기)을 모두 지운다 → 테마 기본 모양으로
            Editor.Selection.ClearAllProperties();
            AfterMark();
        }

        // TextSelection.ApplyPropertyValue: 선택 범위만 Run 을 쪼개서 그 부분에 값을 칠한다
        private void Apply(DependencyProperty property, object value)
        {
            if (Editor.Selection.IsEmpty)
            {
                AppHost.Instance.Toast.Enqueue("칠할 글자를 먼저 마우스로 선택하세요");
                return;
            }

            Editor.Selection.ApplyPropertyValue(property, value);
            AfterMark();
        }

        private void AfterMark()
        {
            // 편집 모드는 TextChanged 에서 이미 저장값이 갱신됨. 읽기 모드만 따로 알린다
            if (!IsReadOnly)
                return;

            (string json, _) = RichNoteFormat.FromDocument(Editor.Document);
            if (MarksChangedCommand?.CanExecute(json) == true)
                MarksChangedCommand.Execute(json);
        }

        private void OnPasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is string text)
            {
                var plain = new DataObject();
                plain.SetData(DataFormats.UnicodeText, text);
                e.DataObject = plain;
            }
            else
            {
                e.CancelCommand();
            }
        }
    }
}

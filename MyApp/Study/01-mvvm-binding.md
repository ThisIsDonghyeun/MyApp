# MVVM 과 바인딩 — 화면과 로직 나누기

> 처음 나온 버전 **v0.0.1** · 다음 노트 [02 커스텀 타이틀 바](note:02-window-chrome)

## 한 줄 요약

**화면(View, XAML)** 은 "어떻게 보일지"만, **ViewModel(C#)** 은 "무슨 값과 동작이 있는지"만 맡고, 둘은 **바인딩**으로 자동 연결됩니다.

## 왜 필요했나

WPF 를 처음 하면 버튼 `Click` 이벤트에 코드를 쓰고, `textBox1.Text = ...` 처럼 화면 컨트롤을 직접 만지게 됩니다. 그러면

- 화면을 바꾸면 C# 코드도 같이 고쳐야 하고 (이름이 바뀌면 깨짐)
- 같은 값을 여러 곳에 보여 주려면 일일이 넣어 줘야 하고
- 로직만 따로 시험할 수 없습니다.

MyApp 은 처음부터 **"화면은 값에 바인딩만 하고, 값은 ViewModel 이 가진다"** 로 시작했습니다.

## 핵심 개념

| 이름 | 역할 | MyApp 예 |
|---|---|---|
| **View** | XAML. 모양만 | `MainWindow.xaml` |
| **ViewModel** | 화면이 보여 줄 값 + 할 일(Command) | `MainWindowViewModel` |
| **Model** | 데이터 한 덩어리 | `EntryModel`, `TermModel` |
| **DataContext** | "이 화면이 바인딩할 ViewModel" | `MainWindow` 의 DataContext |
| **Binding** | `{Binding 속성}` → 값이 바뀌면 화면이 따라 바뀜 | `{Binding SearchText}` |
| **Command** | 버튼 → ViewModel 메서드 | `{Binding SearchCommand}` |

값이 바뀐 걸 화면이 알려면 ViewModel 이 **INotifyPropertyChanged** 로 "바뀌었어요"를 알려야 합니다. 이걸 손으로 쓰면 길어서, MyApp 은 **CommunityToolkit.Mvvm** 의 **소스 생성기**를 씁니다.

```csharp
public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _searchText = string.Empty;   // → SearchText 속성 + 알림 코드가 자동으로 생김

    [RelayCommand]
    private void Search() { ... }                 // → SearchCommand 가 자동으로 생김
}
```

- `partial` 이 꼭 필요합니다. 컴파일할 때 생성기가 **같은 클래스의 나머지 절반**을 만들어 붙이기 때문입니다.
- 필드 `_searchText` → 속성 `SearchText`, 메서드 `Search` → `SearchCommand` 로 이름이 정해집니다.
- `partial void OnSearchTextChanged(string value)` 를 쓰면 "값이 바뀐 직후" 에 끼어들 수 있습니다.

## 이 앱에서 따라가기

1. **화면에 ViewModel 연결** — [MainWindow.xaml.cs · DataContext](src:MainWindow.xaml.cs#this.DataContext+=+new+MainWindowViewModel) : 창이 만들어질 때 DataContext 에 ViewModel 을 넣습니다. 이제 창 안의 모든 `{Binding ...}` 은 이 객체에서 값을 찾습니다.
2. **값 하나** — [SearchText 필드](src:ViewModels/MainWindowViewModel.cs#private+string+_searchText) 위의 `[ObservableProperty]`.
3. **화면이 그 값에 연결** — [검색창 TextBox](src:MainWindow.xaml#Binding+SearchText) : `UpdateSourceTrigger=PropertyChanged` 라서 글자를 칠 때마다 ViewModel 로 값이 갑니다.
4. **값이 바뀔 때 할 일** — [OnSearchTextChanged](src:ViewModels/MainWindowViewModel.cs#partial+void+OnSearchTextChanged) : 칠 때마다 용어 바로 찾기 팝업을 갱신.
5. **Enter 키 → 명령** — [KeyBinding](src:MainWindow.xaml#KeyBinding+Key) 이 `SearchCommand` 를 부르고 → [Search 메서드](src:ViewModels/MainWindowViewModel.cs#private+void+Search%28%29)
6. **모든 화면의 공통 부모** — [PageViewModelBase](src:ViewModels/PageViewModelBase.cs#abstract+partial+class+PageViewModelBase) 도 `ObservableObject` 를 상속해서 `Title` 같은 값을 알림과 함께 가집니다.

또 하나의 예: 용어 사전의 찾기 칸 [_filterText](src:ViewModels/GlossaryViewModel.cs#private+string+_filterText) → [OnFilterTextChanged](src:ViewModels/GlossaryViewModel.cs#partial+void+OnFilterTextChanged) 에서 목록을 다시 거릅니다.

## 흔한 실수

- **`partial` 을 빼먹음** → `[ObservableProperty]` 가 "partial 이 아니다" 오류.
- **필드 이름을 바로 바꾸기** → `_searchText = "x"` 처럼 필드에 직접 넣으면 **알림이 안 가서 화면이 안 바뀝니다.** 항상 속성 `SearchText = "x"` 로.
- **바인딩 이름 오타** → 오류 없이 그냥 아무것도 안 나옵니다. Visual Studio 의 "출력" 창에 `BindingExpression path error` 가 찍히니 그걸 보세요.
- **ObservableCollection 대신 List** → 항목을 추가해도 목록 화면이 안 바뀝니다. 화면에 보이는 목록은 `ObservableCollection<T>`.

## 직접 해 보기

1. `MainWindowViewModel` 에 `[ObservableProperty] private int _searchCount;` 를 만들고, `Search()` 가 불릴 때마다 1씩 올린 뒤 상단 바에 `{Binding SearchCount}` 로 보여 주세요.
2. 1번에서 `SearchCount++` 대신 `_searchCount++` 로 바꿔 보세요. 화면이 바뀌나요? 왜 그럴까요?

## 자가 점검

1. DataContext 를 설정하지 않으면 `{Binding SearchText}` 는 어떻게 되나요?
2. `[RelayCommand] private void Search()` 로 만들어진 명령의 이름은?
3. 값이 바뀐 걸 화면이 아는 원리는?

### 정답 (먼저 생각해 보고 읽기)

1. 값을 찾을 곳이 없어서 아무것도 안 보입니다 (오류 대신 출력 창에 경고).
2. `SearchCommand`.
3. ViewModel 이 `PropertyChanged` 이벤트를 발생시키고, 바인딩이 그 이벤트를 듣고 있다가 화면을 다시 그립니다. `[ObservableProperty]` 가 그 코드를 대신 만들어 줍니다.

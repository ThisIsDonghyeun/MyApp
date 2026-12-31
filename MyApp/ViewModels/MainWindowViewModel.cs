using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;
using System.Windows;

namespace MyApp.ViewModels
{
    public partial class MainWindowViewModel : ObservableObject
    {
        // 최초 실행 시 선택된 탭이 없도록 설정
        [ObservableProperty]
        private int _selectedTabIndex = -1;

        // 가운데에 보여줄 페이지 (Dashboard, 기록 목록, 등록, 설정, 버전 이력)
        [ObservableProperty]
        private PageViewModelBase? _currentPage;

        [ObservableProperty]
        private string _searchText = string.Empty;

        // 오른쪽 탭 메뉴
        public ObservableCollection<MenuGroupModel> MenuGroups { get; } = new ObservableCollection<MenuGroupModel>();

        public WorkState Work => AppHost.Instance.Worker.State;
        public SnackbarMessageQueue Toast => AppHost.Instance.Toast;

        // 로그인 상태 (상단 바 자물쇠 버튼)
        public AuthService Auth => AppHost.Instance.Auth;

        // 검색창 아래 용어 바로 찾기
        public GlossaryPeek Peek { get; } = new GlossaryPeek();

        // 상단 바 형상 관리(Git) 모듈: 칩 + 빠른 동작 창
        public GitQuickPanel GitPanel { get; } = new GitQuickPanel();

        // 타이틀 바에 표시하는 현재 버전 (Assets/revisions.json 의 최신 항목)
        public string VersionText => AppHost.Instance.Revisions.Current.VersionText;

        // Lite Mode: 작은 창에 전용 화면(Upload Assistant / Answering Assistant). 창 크기 바꾸기는 MainWindow.xaml.cs 가 이 값을 보고 한다
        [ObservableProperty]
        private bool _isCompact;

        // Lite Mode 전용 화면 (Views/LiteShellView)
        public LiteShellViewModel LiteShell { get; } = new LiteShellViewModel();

        // 창 투명도 (1 = 불투명). 실제 적용은 MainWindow.xaml.cs (Core/WindowOpacity)
        [ObservableProperty]
        private double _windowOpacity;

        // 화면에는 "투명도" 로 보여 준다: 0% = 불투명, 클수록 비침 (최대 70% = 불투명도 0.3)
        public double MaxTransparency => 1 - Core.WindowOpacity.Min;

        public double Transparency
        {
            get => Math.Round(1 - WindowOpacity, 2);
            set => WindowOpacity = Core.WindowOpacity.Clamp(1 - value);
        }

        // 타이틀 바 투명도 슬라이더 창
        [ObservableProperty]
        private bool _isOpacityPanelOpen;

        [RelayCommand]
        private void ToggleOpacityPanel() => IsOpacityPanelOpen = !IsOpacityPanelOpen;

        public string TransparencyText => $"{Math.Round(Transparency * 100)}%";

        public MainWindowViewModel()
        {
            AppHost.Instance.Navigator.Navigated += OnNavigated;
            AppHost.Instance.Events.TopicsChanged += LoadMenus;
            Peek.Opened += () => SearchText = string.Empty;

            WindowSettings window = AppHost.Instance.Settings.Current.Window;
            _windowOpacity = Core.WindowOpacity.Clamp(window.Opacity);
            _isCompact = window.CompactMode;

            LoadMenus();
            if (IsCompact)
                LiteShell.Open();
            else
                AppHost.Instance.Navigator.Go(PageRequest.Dashboard());
        }

        // 화면 이동: 보통 모드는 가운데 페이지, Lite Mode 는 전용 화면 위에 밀려 들어오는 "자세히" 화면으로
        // (예: Answering Assistant 의 [기록 보기] → 그 기록 목록)
        private void OnNavigated(PageViewModelBase page)
        {
            if (IsCompact)
                LiteShell.ShowDetail(page);
            else
                CurrentPage = page;
        }

        // 슬라이더를 움직이는 동안 바로 적용하고, 값은 settings.json 에 저장
        partial void OnWindowOpacityChanged(double value)
        {
            OnPropertyChanged(nameof(Transparency));
            OnPropertyChanged(nameof(TransparencyText));
            AppHost.Instance.Settings.Current.Window.Opacity = value;
            AppHost.Instance.Settings.Save();
        }

        [RelayCommand]
        private void SetTransparency(string percent) => Transparency = double.Parse(percent) / 100;

        // 타이틀 바 [Lite Mode] 버튼
        [RelayCommand]
        private void ToggleCompact()
        {
            IsCompact = !IsCompact;
            SelectedTabIndex = -1;
            IsOpacityPanelOpen = false;
            Peek.Close();
            AppHost.Instance.Settings.Current.Window.CompactMode = IsCompact;
            AppHost.Instance.Settings.Save();
            AppHost.Instance.Log.Write("App", IsCompact ? "Lite Mode 켬" : "Lite Mode 끔");

            // Lite Mode 는 전용 화면을 새로 열고, 돌아오면 Dashboard
            if (IsCompact)
            {
                LiteShell.Open();
            }
            else
            {
                LiteShell.Close();
                AppHost.Instance.Navigator.Go(PageRequest.Dashboard());
            }
        }

        private void LoadMenus()
        {
            AppHost.Instance.Worker.Run(
                () => (Groups: AppHost.Instance.Groups.GetAll(), Topics: AppHost.Instance.Topics.GetAll()),
                data =>
                {
                    MenuGroups.Clear();
                    foreach (MenuGroupModel group in MenuCatalog.Build(data.Groups, data.Topics))
                        MenuGroups.Add(group);
                    SelectedTabIndex = -1;
                });
        }

        // 프로그램 실행 시 선택 상태 초기화
        [RelayCommand]
        private void Initialize()
        {
            SelectedTabIndex = -1;
        }

        // 마우스가 탭과 콘텐츠 영역을 벗어나면 콘텐츠 닫기
        [RelayCommand]
        private void MouseLeave()
        {
            SelectedTabIndex = -1;
        }

        // 서브 메뉴 클릭 → 해당 화면으로 이동 후 메뉴 닫기
        [RelayCommand]
        private void ItemClick(MenuItemModel item)
        {
            SelectedTabIndex = -1;
            RunAction(item.Action, item);
        }

        private void RunAction(MenuAction action, MenuItemModel? item)
        {
            Navigator navigator = AppHost.Instance.Navigator;

            switch (action)
            {
                case MenuAction.OpenTopic:
                    navigator.Go(PageRequest.TopicEntries(item!.Topic!));
                    break;
                case MenuAction.Register:
                    GoRegisterAfterLogin(item?.GroupName);
                    break;
                case MenuAction.Dashboard:
                    navigator.Go(PageRequest.Dashboard());
                    break;
                case MenuAction.AllEntries:
                    navigator.Go(PageRequest.AllEntries());
                    break;
                case MenuAction.ByDate:
                    navigator.Go(PageRequest.ByDate(DateTime.Today));
                    break;
                case MenuAction.Settings:
                    navigator.Go(PageRequest.Settings());
                    break;
                case MenuAction.MenuManage:
                    navigator.Go(PageRequest.MenuManage());
                    break;
                case MenuAction.RevisionHistory:
                    navigator.Go(PageRequest.RevisionHistory());
                    break;
                case MenuAction.Model3D:
                    navigator.Go(PageRequest.Model3D(item?.Topic));
                    break;
                case MenuAction.UiAssets:
                    navigator.Go(PageRequest.UiAssets(item!.Section));
                    break;
                case MenuAction.Git:
                    navigator.Go(PageRequest.Git());
                    break;
                case MenuAction.Study:
                    navigator.Go(PageRequest.Study());
                    break;
                case MenuAction.StudyPlan:
                    navigator.Go(PageRequest.Study("00-study-plan"));
                    break;
                case MenuAction.StudyAi:
                    navigator.Go(PageRequest.StudyAi());
                    break;
                case MenuAction.StudyManageAi:
                    navigator.Go(PageRequest.StudyManageAi());
                    break;
                case MenuAction.Quit:
                    ConfirmQuit();
                    break;
            }
        }

        // 메뉴 맨 아래 Quit 버튼 → 확인 팝업 후 종료
        [RelayCommand]
        private void Quit() => ConfirmQuit();

        private async void ConfirmQuit()
        {
            bool quit = await AppHost.Instance.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "프로그램 종료",
                Message = "프로그램을 종료할까요?",
                ConfirmText = "종료",
                Icon = "Power",
            });

            AppHost.Instance.Log.Write("App", quit ? "종료 확인 → 종료" : "종료 취소");
            if (quit)
                Application.Current.Shutdown();
        }

        [RelayCommand]
        private void GoHome() => AppHost.Instance.Navigator.Go(PageRequest.Dashboard());

        [RelayCommand]
        private void GoRegister() => GoRegisterAfterLogin(null);

        // 기록 등록은 로그인해야 가능
        private async void GoRegisterAfterLogin(string? groupName)
        {
            if (await AppHost.Instance.Auth.EnsureLoggedInAsync())
                AppHost.Instance.Navigator.Go(PageRequest.Register(groupName: groupName));
        }

        // 상단 바 자물쇠: 로그아웃 상태면 로그인 팝업, 로그인 상태면 로그아웃
        [RelayCommand]
        private async Task ToggleLogin()
        {
            if (!AppHost.Instance.Auth.IsLoggedIn)
            {
                await AppHost.Instance.Auth.EnsureLoggedInAsync();
                return;
            }

            bool logout = await AppHost.Instance.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "로그아웃",
                Message = "로그아웃하면 기록 입력 / 수정 / 삭제가 잠깁니다.",
                ConfirmText = "로그아웃",
                Icon = "LockOutline",
            });
            if (logout)
            {
                AppHost.Instance.Auth.Logout();
                AppHost.Instance.Toast.Enqueue("로그아웃했습니다");
            }
        }

        [RelayCommand]
        private void GoSettings() => AppHost.Instance.Navigator.Go(PageRequest.Settings());

        [RelayCommand]
        private void GoRevisionHistory() => AppHost.Instance.Navigator.Go(PageRequest.RevisionHistory());

        // 글자를 칠 때마다 용어 바로 찾기
        // (Lite Mode는 기록만 찾으니 용어 바로 찾기를 띄우지 않는다)
        partial void OnSearchTextChanged(string value)
        {
            if (!IsCompact)
                Peek.Update(value);
        }

        // Enter: 검색 화면 (기록 + 용어)
        [RelayCommand]
        private void Search()
        {
            string text = SearchText.Trim();
            Peek.Close();
            if (text.Length > 0)
                AppHost.Instance.Navigator.Go(PageRequest.Search(text));
        }

        // Esc: 바로 찾기 닫기
        [RelayCommand]
        private void ClosePeek() => Peek.Close();

        [RelayCommand]
        private void GoGlossary() => AppHost.Instance.Navigator.Go(PageRequest.Glossary());
    }
}
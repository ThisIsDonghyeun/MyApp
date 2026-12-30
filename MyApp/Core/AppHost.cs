using MaterialDesignThemes.Wpf;
using MyApp.Data;
using MyApp.Services;
using System.Windows;

namespace MyApp.Core
{
    // 앱 전체에서 하나만 존재하는 객체 (싱글톤).
    // DB, 작업 스레드, 설정, 화면 공장 등을 여기서 한 번만 만들고 꺼내 쓴다.
    //   예) AppHost.Instance.Entries.GetAll()
    public sealed class AppHost
    {
        private static readonly Lazy<AppHost> _instance = new Lazy<AppHost>(() => new AppHost());

        public static AppHost Instance => _instance.Value;

        public AppPaths Paths { get; }

        // 동작 기록 (Trace 로그)
        public TraceLog Log { get; }
        public WorkThread Worker { get; }

        public AppDatabase Database { get; }
        public GroupRepository Groups { get; }
        public TopicRepository Topics { get; }
        public EntryRepository Entries { get; }
        public WidgetRepository Widgets { get; }
        public ImageStore Images { get; }

        // 3D 뷰어 STL 파일 (앱 폴더 Models3D)
        public ModelStore Models3D { get; }

        // 용어 사전 (공부 기록과 별개)
        public GlossaryRepository Glossary { get; }

        public RevisionStore Revisions { get; }

        // 공부 노트 (MyApp/Study/*.md, 버전별 개념 설명)
        public StudyLibrary Study { get; }

        public SettingsStore Settings { get; }
        public ThemeService Theme { get; }

        // 날씨: API 호출(Service) + 주기적으로 받아오는 백그라운드 스레드(Updater)
        public WeatherService WeatherApi { get; }
        public WeatherUpdater Weather { get; }

        // 미국 주식: API 호출(Service) + 주기적으로 받아오는 백그라운드 스레드(Updater)
        public StockService StockApi { get; }
        public StockUpdater Stocks { get; }

        // 형상 관리: git 명령(Service) + 상태를 주기적으로 읽는 백그라운드 스레드(Updater). 상단 바 Git 칩
        public GitService GitApi { get; }
        public GitUpdater Git { get; }

        // AI 공부 도우미: PC 안에서 돌리는 언어 모델 (LLamaSharp). 모델 파일 받기 / 메모리에 올리기 / 글 만들기
        public LocalLlmService Ai { get; }

        public PageFactory Pages { get; }
        public Navigator Navigator { get; }
        public AppEvents Events { get; }

        public DialogService Dialogs { get; }

        // 로그인 (입력/수정/삭제 권한)
        public AuthService Auth { get; }

        // 화면 아래쪽에 잠깐 뜨는 안내 메시지
        public SnackbarMessageQueue Toast { get; }

        private AppHost()
        {
            Paths = new AppPaths();
            Log = new TraceLog(Paths.LogFolder);
            Worker = new WorkThread(Application.Current.Dispatcher);

            Database = new AppDatabase(Paths.DatabaseFile);
            Groups = new GroupRepository(Database);
            Topics = new TopicRepository(Database);
            Entries = new EntryRepository(Database);
            Widgets = new WidgetRepository(Database);
            Images = new ImageStore(Paths.ImageFolder);
            Models3D = new ModelStore(Paths.ModelFolder);
            Glossary = new GlossaryRepository(Database);
            Revisions = new RevisionStore();
            Study = new StudyLibrary(Revisions);

            Settings = new SettingsStore(Paths.SettingsFile);
            Theme = new ThemeService();

            WeatherApi = new WeatherService();
            Weather = new WeatherUpdater(WeatherApi, Settings, Application.Current.Dispatcher);

            StockApi = new StockService();
            Stocks = new StockUpdater(StockApi, Settings, Application.Current.Dispatcher);

            GitApi = new GitService();
            Git = new GitUpdater(GitApi, Settings, Application.Current.Dispatcher);

            Ai = new LocalLlmService(Settings, Paths.AiModelFolder, Application.Current.Dispatcher);

            Pages = new PageFactory();
            Navigator = new Navigator();
            Events = new AppEvents();
            Dialogs = new DialogService();
            Auth = new AuthService(Settings);

            Toast = new SnackbarMessageQueue(TimeSpan.FromSeconds(2));
        }

        // App.OnStartup 에서 한 번 호출
        public void Start()
        {
            Settings.Load();
            Theme.Apply(Settings.Current.Theme);

            Worker.Start();
            // 첫 작업으로 DB 준비. 작업 스레드는 순서대로 처리하므로 이후 작업은 항상 DB 준비 뒤에 실행된다.
            Worker.Run(Database.Initialize, () => Log.Write("DB", $"DB 준비 완료 ({Paths.DatabaseFile})"));

            // 날씨 스레드 시작 (백그라운드, 시작하자마자 한 번 받아옴)
            Weather.Start();
            Log.Write("Thread", "작업 스레드 / 날씨 스레드 시작");

            // 주식 시세 스레드 시작
            Stocks.Start();
            Log.Write("Thread", "주식 스레드 시작");

            // 형상 관리 상태 스레드 (설정을 읽은 뒤 저장소 폴더 적용)
            Git.ApplyRepoPath();
            Git.Start();
            Log.Write("Thread", $"Git 스레드 시작 ({GitApi.RepoPath})");

            // AI 모델: 파일이 있는지만 본다 (수 GB 라 메모리에는 처음 쓸 때 올림)
            Ai.RefreshState();
        }

        // App.OnExit 에서 호출
        public void Stop()
        {
            Git.Stop();
            Stocks.Stop();
            Weather.Stop();
            Worker.Stop();
            Log.Write("Thread", "모든 스레드 정지");
        }
    }
}

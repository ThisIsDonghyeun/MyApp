using System.Windows.Threading;

namespace MyApp.Core
{
    // 일정 간격마다 무언가를 받아오는 백그라운드 스레드의 공통 부분.
    // (날씨: WeatherUpdater, 주식: StockUpdater 가 이걸 상속)
    //   - Start() 하면 바로 한 번 Update() 하고, IntervalMinutes 마다 반복
    //   - Update() 가 실패(false)하면 RetryMinutes 뒤에 다시 시도
    //   - RefreshNow() 하면 기다리지 않고 바로 다시 Update()
    public abstract class PeriodicUpdater
    {
        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private volatile bool _running;

        // 결과를 화면에 넣을 때 쓰는 UI 스레드
        protected Dispatcher Ui { get; }

        // 몇 분마다 Update() 할지 (설정값을 그때그때 읽음)
        protected abstract int IntervalMinutes { get; }

        // 실패했을 때 다시 시도할 간격
        protected virtual int RetryMinutes => 1;

        protected PeriodicUpdater(string threadName, Dispatcher uiDispatcher)
        {
            Ui = uiDispatcher;
            _thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = threadName,
            };
        }

        public void Start()
        {
            _running = true;
            _thread.Start();
        }

        public void Stop()
        {
            _running = false;
            _wake.Set();
            _thread.Join(2000);
        }

        public void RefreshNow() => _wake.Set();

        // 백그라운드 스레드에서 실행. 결과는 Ui.BeginInvoke 로 화면 상태에 넣는다.
        // 성공하면 true, 실패하면 false (→ 짧은 간격으로 재시도)
        protected abstract bool Update();

        private void Loop()
        {
            while (_running)
            {
                bool ok = Update();
                int minutes = ok ? IntervalMinutes : RetryMinutes;
                _wake.WaitOne(TimeSpan.FromMinutes(Math.Max(1, minutes)));
            }
        }
    }
}
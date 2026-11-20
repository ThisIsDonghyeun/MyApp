using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Threading;

namespace MyApp.Core
{
    // 앱 전체에서 쓰는 작업 스레드 (딱 1개).
    // DB 읽기/쓰기, 이미지 복사처럼 시간이 걸릴 수 있는 일을 순서대로 처리한다.
    //
    // 사용법:
    //   AppHost.Instance.Worker.Run(
    //       () => 작업 스레드에서 할 일 (결과 반환),
    //       결과 => UI 스레드에서 결과로 할 일);
    public class WorkThread
    {
        private readonly BlockingCollection<Action> _jobs = new BlockingCollection<Action>();
        private readonly Thread _thread;
        private readonly Dispatcher _ui;

        // 화면에 "작업 중" 표시를 하기 위한 상태
        public WorkState State { get; } = new WorkState();

        public WorkThread(Dispatcher uiDispatcher)
        {
            _ui = uiDispatcher;
            _thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = "MyApp.WorkThread",
            };
        }

        public void Start() => _thread.Start();

        public void Stop()
        {
            _jobs.CompleteAdding();
            _thread.Join(2000);
        }

        public void Run<T>(Func<T> work, Action<T>? onDone = null, Action<Exception>? onError = null)
        {
            State.JobStarted();

            _jobs.Add(() =>
            {
                try
                {
                    T result = work();
                    _ui.BeginInvoke(() =>
                    {
                        State.JobFinished();
                        onDone?.Invoke(result);
                    });
                }
                catch (Exception ex)
                {
                    _ui.BeginInvoke(() =>
                    {
                        State.JobFinished();
                        AppHost.Instance.Log.Error("Worker", "작업 실패", ex);
                        if (onError != null)
                            onError(ex);
                        else
                            MessageBox.Show(ex.Message, "작업 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                    });
                }
            });
        }

        // 결과값이 필요 없는 작업용
        public void Run(Action work, Action? onDone = null, Action<Exception>? onError = null)
        {
            Run(() => { work(); return true; }, _ => onDone?.Invoke(), onError);
        }

        private void Loop()
        {
            foreach (Action job in _jobs.GetConsumingEnumerable())
                job();
        }
    }

    // 대기/진행 중인 작업 수. UI 스레드에서만 바뀐다.
    public partial class WorkState : ObservableObject
    {
        [ObservableProperty]
        private int _pendingCount;

        public bool IsBusy => PendingCount > 0;

        public void JobStarted()
        {
            if (Application.Current.Dispatcher.CheckAccess())
                PendingCount++;
            else
                Application.Current.Dispatcher.BeginInvoke(() => PendingCount++);
        }

        public void JobFinished() => PendingCount = Math.Max(0, PendingCount - 1);

        partial void OnPendingCountChanged(int value) => OnPropertyChanged(nameof(IsBusy));
    }
}

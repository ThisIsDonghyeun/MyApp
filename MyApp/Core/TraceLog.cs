using System.Diagnostics;
using System.IO;

namespace MyApp.Core
{
    // 프로그램 동작 기록 (Trace 로그).
    //   파일: %LocalAppData%\MyApp\Logs\trace_yyyyMMdd.log  (+ Visual Studio 출력 창에도 표시)
    //   예) 2026-11-11 10:30:12.345 [Entry] 기록 생성: 'MVVM 정리' (WPF › MVVM)
    // System.Diagnostics.Trace 를 쓰므로 어느 스레드에서 불러도 된다.
    public class TraceLog
    {
        public string Folder { get; }
        public string FilePath { get; }

        public TraceLog(string folder)
        {
            Folder = folder;
            Directory.CreateDirectory(folder);
            FilePath = Path.Combine(folder, $"trace_{DateTime.Now:yyyyMMdd}.log");

            Trace.Listeners.Add(new TextWriterTraceListener(FilePath, "MyAppFile"));
            Trace.AutoFlush = true;
        }

        // category: App, Page, Entry, Topic, Widget, Settings, Weather, Stock, DB ...
        public void Write(string category, string message)
        {
            Trace.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{category}] {message}");
        }

        // 예외는 안쪽 예외(실제 원인)까지 이어서 기록
        public void Error(string category, string message, Exception? ex = null)
        {
            if (ex == null)
            {
                Write(category, $"오류: {message}");
                return;
            }

            var chain = new List<string>();
            for (Exception? e = ex; e != null; e = e.InnerException)
                chain.Add($"{e.GetType().Name}: {e.Message}");
            Write(category, $"오류: {message} - {string.Join(" ← ", chain)}");
        }
    }
}
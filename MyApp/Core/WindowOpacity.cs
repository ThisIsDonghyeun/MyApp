using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MyApp.Core
{
    // 창 전체 투명도 (Win32 layered window)
    //
    // WPF 의 Window.Opacity 는 AllowsTransparency="True" 일 때만 먹는데,
    // 그러면 WPF 가 창을 소프트웨어로 그려서 느려지고 최대화 / 3D 뷰어에도 문제가 생긴다.
    // 대신 창 핸들(HWND)에 WS_EX_LAYERED 를 켜고 SetLayeredWindowAttributes 로
    // "창 전체를 이 알파로 섞어서 보여줘" 라고 Windows(DWM)에게 맡긴다. WPF 그리기는 그대로.
    public static class WindowOpacity
    {
        public const double Min = 0.3;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const uint LWA_ALPHA = 0x2;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        private const int WM_STYLECHANGING = 0x007C;

        [StructLayout(LayoutKind.Sequential)]
        private struct STYLESTRUCT
        {
            public int styleOld;
            public int styleNew;
        }

        // 지금 layered 를 켜 두고 싶은지 (WM_STYLECHANGING 훅이 본다)
        private static bool _wantLayered;
        private static bool _hooked;

        public static double Clamp(double opacity) => Math.Clamp(opacity, Min, 1.0);

        private const int WS_EX_TRANSPARENT = 0x00000020;   // 마우스가 창을 통과
        private const int WS_EX_NOACTIVATE = 0x08000000;    // 눌러도 / 떠도 활성 창이 안 됨 (키보드 포커스 안 가져감)

        // 자동 시험용: 환경 변수 MYAPP_HIDDEN_TEST=1 이면 창을 처음부터 완전히 안 보이게(알파 0) + 클릭 통과 + 포커스 안 가져감.
        // 시험하는 동안 사용자 화면을 방해하지 않기 위해. 설정(settings.json)의 투명도는 건드리지 않는다
        public static bool IsHiddenTest { get; } = Environment.GetEnvironmentVariable("MYAPP_HIDDEN_TEST") == "1";

        public static void ApplyHiddenTest(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            _wantLayered = true;
            if (!_hooked)
            {
                HwndSource.FromHwnd(hwnd)?.AddHook(KeepLayered);
                _hooked = true;
            }
            long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
            SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);
        }

        // 창 핸들이 생긴 뒤(SourceInitialized 이후)에 불러야 한다
        public static void Apply(Window window, double opacity)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            opacity = Clamp(opacity);
            _wantLayered = opacity < 0.999;

            // WPF 는 창 스타일이 바뀌려 할 때(WM_STYLECHANGING) WS_EX_LAYERED 를 빼 버린다
            // (AllowsTransparency 가 아닌 창은 layered 가 아니어야 한다고 보기 때문).
            // 그래서 WPF 보다 먼저 메시지를 받는 훅을 걸어 우리가 원할 때는 그 비트를 살려 둔다.
            if (!_hooked)
            {
                HwndSource.FromHwnd(hwnd)?.AddHook(KeepLayered);
                _hooked = true;
            }

            long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();

            if (!_wantLayered)
            {
                // 불투명이면 layered 를 끈다 (섞는 비용도 없앰)
                if ((style & WS_EX_LAYERED) != 0)
                    SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style & ~WS_EX_LAYERED));
                return;
            }

            if ((style & WS_EX_LAYERED) == 0)
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style | WS_EX_LAYERED));
            SetLayeredWindowAttributes(hwnd, 0, (byte)Math.Round(opacity * 255), LWA_ALPHA);
        }

        // 나중에 건 훅이 먼저 불린다 → WPF 의 처리보다 앞에서 확장 스타일 변경을 그대로 통과시킨다
        private static IntPtr KeepLayered(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_STYLECHANGING && wParam.ToInt32() == GWL_EXSTYLE)
            {
                STYLESTRUCT s = Marshal.PtrToStructure<STYLESTRUCT>(lParam);
                bool layered = (s.styleNew & WS_EX_LAYERED) != 0;
                if (layered != _wantLayered)
                {
                    s.styleNew = _wantLayered ? s.styleNew | WS_EX_LAYERED : s.styleNew & ~WS_EX_LAYERED;
                    Marshal.StructureToPtr(s, lParam, false);
                }
                handled = true;
            }
            return IntPtr.Zero;
        }
    }
}

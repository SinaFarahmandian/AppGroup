using System;
using System.Runtime.InteropServices;

namespace AppGroup {
    internal static class WindowFrameHelper {
        internal readonly struct FrameState {
            public FrameState(long style, long exStyle) {
                Style = style;
                ExStyle = exStyle;
            }

            public long Style { get; }
            public long ExStyle { get; }
        }

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;

        private const long WS_BORDER = 0x00800000L;
        private const long WS_DLGFRAME = 0x00400000L;
        private const long WS_CAPTION = WS_BORDER | WS_DLGFRAME;
        private const long WS_THICKFRAME = 0x00040000L;
        private const long WS_SYSMENU = 0x00080000L;
        private const long WS_MINIMIZEBOX = 0x00020000L;
        private const long WS_MAXIMIZEBOX = 0x00010000L;

        private const long WS_EX_DLGMODALFRAME = 0x00000001L;
        private const long WS_EX_WINDOWEDGE = 0x00000100L;
        private const long WS_EX_CLIENTEDGE = 0x00000200L;
        private const long WS_EX_STATICEDGE = 0x00020000L;

        private const int DWMWA_NCRENDERING_POLICY = 2;
        private const int DWMNCRP_USEWINDOWSTYLE = 0;
        private const int DWMNCRP_DISABLED = 1;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private static long GetStyle(IntPtr hwnd, int index) {
            return IntPtr.Size == 8
                ? GetWindowLongPtr64(hwnd, index).ToInt64()
                : GetWindowLong32(hwnd, index);
        }

        private static void SetStyle(IntPtr hwnd, int index, long value) {
            if (IntPtr.Size == 8)
                SetWindowLongPtr64(hwnd, index, new IntPtr(value));
            else
                SetWindowLong32(hwnd, index, unchecked((int)value));
        }

        private static void RefreshFrame(IntPtr hwnd) {
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        internal static void RemoveFrame(IntPtr hwnd, ref FrameState? saved) {
            try {
                long style = GetStyle(hwnd, GWL_STYLE);
                long exStyle = GetStyle(hwnd, GWL_EXSTYLE);

                if (saved == null)
                    saved = new FrameState(style, exStyle);

                SetStyle(hwnd, GWL_STYLE,
                    style & ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX));
                SetStyle(hwnd, GWL_EXSTYLE,
                    exStyle & ~(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_STATICEDGE));

                int policy = DWMNCRP_DISABLED;
                DwmSetWindowAttribute(hwnd, DWMWA_NCRENDERING_POLICY, ref policy, sizeof(int));

                RefreshFrame(hwnd);
            }
            catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine($"RemoveFrame error: {ex.Message}");
            }
        }

        internal static void RestoreFrame(IntPtr hwnd, ref FrameState? saved) {
            if (saved == null) return;
            try {
                SetStyle(hwnd, GWL_STYLE, saved.Value.Style);
                SetStyle(hwnd, GWL_EXSTYLE, saved.Value.ExStyle);

                int policy = DWMNCRP_USEWINDOWSTYLE;
                DwmSetWindowAttribute(hwnd, DWMWA_NCRENDERING_POLICY, ref policy, sizeof(int));

                RefreshFrame(hwnd);
            }
            catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine($"RestoreFrame error: {ex.Message}");
            }
            saved = null;
        }
    }
}

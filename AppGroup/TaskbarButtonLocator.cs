#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace AppGroup;

internal static class TaskbarButtonLocator {
    private const int UIA_BoundingRectanglePropertyId = 30001, UIA_NamePropertyId = 30005;
    private const int TreeScope_Descendants = 4;
    private const int UIA_ControlTypePropertyId = 30003, UIA_ClassNamePropertyId = 30012;
    private const int UIA_ButtonControlTypeId = 50000, UIA_ListItemControlTypeId = 50007;

    public static async Task<NativeMethods.POINT> ResolveAsync(string groupName, NativeMethods.POINT click) {
        var monitor = NativeMethods.MonitorFromPoint(click, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return click;

        foreach (var hwnd in TaskbarWindows()) {
            if (!GetWindowRect(hwnd, out var bar) || !OverBar(click, bar, info.rcMonitor)) continue;
            if (GetTrayRect(hwnd, out var tray) && InStrip(click, tray, bar)) return click;
            try {
                return await Task.Run(() => FindButton(hwnd, groupName, click, bar)).WaitAsync(TimeSpan.FromMilliseconds(250));
            }
            catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine($"Taskbar button lookup: {ex.Message}");
                return click;
            }
        }
        return click;
    }

    private static bool Horizontal(RC bar) => bar.Right - bar.Left >= bar.Bottom - bar.Top;

    private static bool InStrip(NativeMethods.POINT click, RC bounds, RC bar) => Horizontal(bar)
        ? click.X >= bounds.Left && click.X < bounds.Right
        : click.Y >= bounds.Top && click.Y < bounds.Bottom;

    private static bool OverBar(NativeMethods.POINT click, RC bar, NativeMethods.RECT screen) {
        int width = bar.Right - bar.Left, height = bar.Bottom - bar.Top;
        if (width <= 0 || height <= 0 || !InStrip(click, bar, bar)) return false;
        if (Horizontal(bar)) {
            if (bar.Top >= screen.bottom || bar.Bottom <= screen.top) return false;
            int top = Math.Clamp(bar.Top, screen.top, Math.Max(screen.top, screen.bottom - height));
            return click.Y >= top && click.Y < top + height;
        }
        if (bar.Left >= screen.right || bar.Right <= screen.left) return false;
        int left = Math.Clamp(bar.Left, screen.left, Math.Max(screen.left, screen.right - width));
        return click.X >= left && click.X < left + width;
    }

    private static NativeMethods.POINT FindButton(IntPtr hwnd, string groupName, NativeMethods.POINT click, RC bar) {
        var uia = (IUIAutomation)new CUIAutomation();
        try {
            var hit = uia.ElementFromPoint(new PT { X = click.X, Y = click.Y });
            if (TryCenter(hit, groupName, click, bar, out var center)) return center;
        }
        catch (COMException) { }

        var elements = uia.ElementFromHandle(hwnd).FindAll(TreeScope_Descendants, uia.CreateTrueCondition());
        int count = elements.Length;
        for (int i = 0; i < count; i++) {
            try {
                if (TryCenter(elements.GetElement(i), groupName, click, bar, out var center)) return center;
            }
            catch (COMException) { }
        }
        return click;
    }

    private static bool TryCenter(IUIAutomationElement? element, string groupName, NativeMethods.POINT click,
        RC bar, out NativeMethods.POINT center) {
        center = click;
        if (element?.GetCurrentPropertyValue(UIA_BoundingRectanglePropertyId) is not double[] r ||
            !IsCandidate(click, bar, r)) return false;

        string cls = element.GetCurrentPropertyValue(UIA_ClassNamePropertyId) as string ?? "";
        if (!cls.Contains("TaskListButton", StringComparison.OrdinalIgnoreCase) &&
            element.GetCurrentPropertyValue(UIA_ControlTypePropertyId) is not (UIA_ButtonControlTypeId or UIA_ListItemControlTypeId) &&
            (element.GetCurrentPropertyValue(UIA_NamePropertyId) is not string name || !MatchesGroup(name, groupName)))
            return false;

        if (Horizontal(bar)) center.X = (int)Math.Round(r[0] + r[2] / 2);
        else center.Y = (int)Math.Round(r[1] + r[3] / 2);
        return true;
    }

    private static bool IsCandidate(NativeMethods.POINT click, RC bar, double[] r) {
        if (r.Length != 4 || !(r[2] > 0 && r[3] > 0)) return false;
        double cx = r[0] + r[2] / 2, cy = r[1] + r[3] / 2;
        if (!(cx >= bar.Left && cx < bar.Right && cy >= bar.Top && cy < bar.Bottom)) return false;
        return Horizontal(bar)
            ? click.X >= r[0] && click.X < r[0] + r[2] && r[2] < bar.Right - bar.Left
            : click.Y >= r[1] && click.Y < r[1] + r[3] && r[3] < bar.Bottom - bar.Top;
    }

    private static bool MatchesGroup(string name, string group) {
        name = name.Trim('\u00A0', ' ');
        return name.StartsWith(group, StringComparison.OrdinalIgnoreCase) &&
            (name.Length == group.Length || !char.IsLetterOrDigit(name[group.Length]));
    }

    private static bool GetTrayRect(IntPtr taskbar, out RC rect) {
        rect = default;
        IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        return tray != IntPtr.Zero && GetWindowRect(tray, out rect);
    }

    private static IEnumerable<IntPtr> TaskbarWindows() {
        IntPtr main = FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero) yield return main;
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return h;
    }

    [StructLayout(LayoutKind.Sequential)] private struct RC { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct PT { public int X, Y; }

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] private class CUIAutomation { }

    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationCondition { }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation {
        void CompareElements(); void CompareRuntimeIds(); void GetRootElement();
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);
        IUIAutomationElement ElementFromPoint(PT point); void GetFocusedElement(); void GetRootElementBuildCache();
        void ElementFromHandleBuildCache(); void ElementFromPointBuildCache(); void GetFocusedElementBuildCache();
        void CreateTreeWalker(); void ControlViewWalker(); void ContentViewWalker(); void RawViewWalker();
        void RawViewCondition(); void ControlViewCondition(); void ContentViewCondition(); void CreateCacheRequest();
        IUIAutomationCondition CreateTrueCondition();
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement {
        void SetFocus(); void GetRuntimeId(); void FindFirst();
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition condition);
        void FindFirstBuildCache(); void FindAllBuildCache(); void BuildUpdatedCache();
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElementArray {
        int Length { get; }
        IUIAutomationElement GetElement(int index);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RC rect);
}

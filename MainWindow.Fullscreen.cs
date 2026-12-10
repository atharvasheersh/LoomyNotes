using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProductivitySidebar;

public partial class MainWindow
{
    private const int WindowStyleIndex = -16;
    private const int WindowCaptionOrResizeFrame = 0x00C40000; // WS_CAPTION | WS_THICKFRAME

    private void UpdateFullscreenVisibility(bool activate = false)
    {
        if (IsChromeFullscreenOnDockMonitor())
        {
            if (IsVisible)
                Hide(); // Keep the open panel and draft intact during fullscreen.
            return;
        }

        if (!IsVisible)
        {
            ShowActivated = activate;
            try { Show(); }
            finally { ShowActivated = true; }
        }

        if (activate)
            Activate();
    }

    private bool IsChromeFullscreenOnDockMonitor()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            return false;

        // Chromium removes the caption and resize frame in both browser and video fullscreen.
        // Checking the style also rules out maximized Chrome with an auto-hidden taskbar.
        int style = GetWindowLong(window, WindowStyleIndex);
        if (style == 0 || (style & WindowCaptionOrResizeFrame) != 0 ||
            !GetWindowRect(window, out var rect) ||
            rect.Left != _monitorBounds.Left || rect.Top != _monitorBounds.Top ||
            rect.Right != _monitorBounds.Right || rect.Bottom != _monitorBounds.Bottom ||
            GetWindowThreadProcessId(window, out int processId) == 0)
            return false;

        try
        {
            using var process = Process.GetProcessById(processId);
            return process.ProcessName.Equals("chrome", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false; // The foreground process may have exited while we checked it.
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
}

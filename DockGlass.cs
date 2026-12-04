using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace ProductivitySidebar;

internal sealed class DockGlass : IDisposable
{
    private const uint Popup = 0x80000000;
    private const uint GlassWindowStyles = 0x082000A8; // No activate, no redirection bitmap, tool window, transparent, topmost
    private const uint NoActivate = 0x0010;
    private const int UseHostBackdrop = 17;

    [ThreadStatic]
    private static DispatcherQueueController? _queueController;

    private IntPtr _window;
    private Compositor? _compositor;
    private DesktopWindowTarget? _target;
    private SpriteVisual? _visual;
    private CompositionBackdropBrush? _brush;
    private CompositionRoundedRectangleGeometry? _shape;
    private CompositionGeometricClip? _clip;
    private (int Width, int Height, int Diameter) _size;

    public static DockGlass? TryCreate()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || SystemParameters.HighContrast)
            return null;

        var glass = new DockGlass();
        try
        {
            if (glass.Initialize())
                return glass;
        }
        catch (Exception error) when (error is COMException or EntryPointNotFoundException)
        {
            // The WPF shell remains translucent when the compositor cannot supply backdrop blur.
        }

        glass.Dispose();
        return null;
    }

    private bool Initialize()
    {
        if (DispatcherQueue.GetForCurrentThread() is null)
        {
            var options = new QueueOptions(Marshal.SizeOf<QueueOptions>(), 2, 2); // Current thread, STA
            if (CreateDispatcherQueueController(options, out var queue) < 0 || queue == IntPtr.Zero)
                return false;

            try { _queueController = MarshalInterface<DispatcherQueueController>.FromAbi(queue); }
            finally { Marshal.Release(queue); }
        }

        _window = CreateWindowEx(GlassWindowStyles, "Static", null, Popup,
            0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (_window == IntPtr.Zero || DwmSetWindowAttribute(_window, UseHostBackdrop, 1, sizeof(int)) < 0)
            return false;

        _compositor = new Compositor();
        _compositor.As<DesktopInterop>().CreateDesktopWindowTarget(_window, true, out var target);
        try { _target = MarshalInterface<DesktopWindowTarget>.FromAbi(target); }
        finally { Marshal.Release(target); }

        _shape = _compositor.CreateRoundedRectangleGeometry();
        _clip = _compositor.CreateGeometricClip(_shape);
        _brush = _compositor.CreateHostBackdropBrush();
        _visual = _compositor.CreateSpriteVisual();
        _visual.Brush = _brush;
        _visual.Clip = _clip;
        _target.Root = _visual;
        return true;
    }

    public void PlaceBehind(IntPtr dock, int x, int y, int width, int height, int diameter)
    {
        if (_window == IntPtr.Zero || _shape is null || _visual is null)
            return;

        diameter = Math.Min(diameter, Math.Min(width, height));
        var size = (width, height, diameter);
        if (size != _size)
        {
            _shape.Size = _visual.Size = new Vector2(width, height);
            _shape.CornerRadius = new Vector2(diameter / 2f);
            var hitRegion = CreateRoundRectRgn(0, 0, width, height, diameter, diameter);
            if (hitRegion != IntPtr.Zero && SetWindowRgn(_window, hitRegion, true) == 0)
                DeleteObject(hitRegion);
            _size = size;
        }

        // Show and position together, with the visual below the interactive WPF shell.
        SetWindowPos(_window, dock, x, y, width, height, NoActivate | 0x0040);
    }

    public void Hide()
    {
        if (_window != IntPtr.Zero)
            ShowWindow(_window, 0);
    }

    public void Dispose()
    {
        if (_target is not null)
            _target.Root = null;
        _visual?.Dispose();
        _clip?.Dispose();
        _shape?.Dispose();
        _brush?.Dispose();
        _target?.Dispose();
        _compositor?.Dispose();
        if (_window != IntPtr.Zero)
        {
            DestroyWindow(_window);
            _window = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct QueueOptions(int Size, int Thread, int Apartment);

    [ComImport]
    [Guid("29E691FA-4567-4DCA-B319-D0F207EB6807")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface DesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool topmost, out IntPtr target);
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, in int value, int size);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint extendedStyle, string className, string? title, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr region);
}

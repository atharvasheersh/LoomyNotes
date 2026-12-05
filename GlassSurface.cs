using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace ProductivitySidebar;

public sealed class GlassSurface : Border
{
    public static readonly DependencyProperty EnableBackdropProperty = DependencyProperty.Register(
        nameof(EnableBackdrop), typeof(bool), typeof(GlassSurface),
        new PropertyMetadata(true, (surface, _) => ((GlassSurface)surface).SyncGlass()));

    private DockGlass? _glass;
    private Window? _owner;
    private bool _attempted;
    private (IntPtr Window, int X, int Y, int Width, int Height, int Diameter)? _placement;

    public GlassSurface()
    {
        Loaded += (_, _) =>
        {
            _owner = Window.GetWindow(this);
            if (_owner is not null)
                _owner.LocationChanged += OnLayoutUpdated;
            LayoutUpdated += OnLayoutUpdated;
            SyncGlass();
        };
        Unloaded += (_, _) =>
        {
            LayoutUpdated -= OnLayoutUpdated;
            if (_owner is not null)
                _owner.LocationChanged -= OnLayoutUpdated;
            _owner = null;
            _glass?.Dispose();
            _glass = null;
            _attempted = false;
            _placement = null;
        };
        IsVisibleChanged += (_, _) => SyncGlass();
    }

    public bool EnableBackdrop
    {
        get => (bool)GetValue(EnableBackdropProperty);
        set => SetValue(EnableBackdropProperty, value);
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => SyncGlass();

    private void SyncGlass()
    {
        if (!EnableBackdrop || !IsLoaded || !IsVisible || ActualWidth <= 0 || ActualHeight <= 0 ||
            PresentationSource.FromVisual(this) is not HwndSource { IsDisposed: false } source)
        {
            HideGlass();
            return;
        }

        Rect area = ScreenBounds(this);
        for (var parent = VisualTreeHelper.GetParent(this) as FrameworkElement;
             parent is not null && !area.IsEmpty;
             parent = VisualTreeHelper.GetParent(parent) as FrameworkElement)
        {
            if (parent is ScrollContentPresenter || parent.ClipToBounds)
                area.Intersect(ScreenBounds(parent));
        }

        if (area.IsEmpty || area.Width < 1 || area.Height < 1)
        {
            HideGlass();
            return;
        }

        if (!_attempted)
        {
            _attempted = true;
            _glass = DockGlass.TryCreate();
        }

        int x = (int)Math.Round(area.Left);
        int y = (int)Math.Round(area.Top);
        var placement = (Window: source.Handle, X: x, Y: y, Width: (int)Math.Round(area.Right) - x,
            Height: (int)Math.Round(area.Bottom) - y,
            Diameter: (int)Math.Round(CornerRadius.TopLeft * 2 * VisualTreeHelper.GetDpi(this).DpiScaleX));
        if (_placement == placement)
            return;

        _placement = placement;
        _glass?.PlaceBehind(placement.Window, placement.X, placement.Y, placement.Width, placement.Height, placement.Diameter);
    }

    private void HideGlass()
    {
        if (_placement is null)
            return;

        _glass?.Hide();
        _placement = null;
    }

    private static Rect ScreenBounds(FrameworkElement element) =>
        new(element.PointToScreen(new Point(0, 0)), element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));
}

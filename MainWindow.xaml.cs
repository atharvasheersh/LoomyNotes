using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ProductivitySidebar;

public partial class MainWindow : Window
{
    private const int HotKeyId = 1;
    private const int HotKeyMessage = 0x0312;
    private const int PowerBroadcastMessage = 0x0218;
    private const int ResumeAutomatic = 0x0012;
    private const int TimeChangedMessage = 0x001E;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VirtualKeySpace = 0x20;
    private const uint VirtualKeyL = 0x4C;
    private const uint MoveFlags = 0x0014; // SWP_NOACTIVATE | SWP_NOZORDER
    private const uint MoveOnlyFlags = MoveFlags | 0x0001; // SWP_NOSIZE
    private const int RailWidth = 68;
    private const int HoverWidth = 277;
    private const int ExpandedWidth = 411;

    private static readonly DependencyProperty DockWidthProperty = DependencyProperty.Register(
        "DockWidth", typeof(double), typeof(MainWindow), new PropertyMetadata((double)RailWidth,
            (window, change) => ((MainWindow)window).ApplyDockWidth((double)change.NewValue)));

    private readonly NoteStore _store;
    private readonly Func<DateOnly> _today;
    private readonly DispatcherTimer _dateTimer;
    private readonly SlotView[] _slots;
    private NoteDay? _day;
    private int? _editingSlot;
    private Button? _editorOpener;
    private HwndSource? _source;
    private bool _hotKeyRegistered;
    private System.Drawing.Rectangle _dockBounds;
    private double _dockScale;
    private bool _pointerInside;
    private bool _keyboardReveal;
    private bool _renameMenuOpen;
    private FrameworkElement? _magnifiedTile;
    private bool IsHighlightEditor => _editingSlot is int slot && slot < NoteDay.HighlightCount;

    internal MainWindow(NoteStore store, Func<DateOnly>? today = null)
    {
        InitializeComponent();
        _store = store;
        _today = today ?? (() => DateOnly.FromDateTime(DateTime.Now));
        _slots = Enumerable.Range(0, NoteDay.SlotCount).Select(index => new SlotView(index)).ToArray();
        Highlights.ItemsSource = _slots.Take(NoteDay.HighlightCount);
        Notes.ItemsSource = _slots.Skip(NoteDay.HighlightCount);
        RailPriorities.ItemsSource = Highlights.ItemsSource;
        RailNotes.ItemsSource = Notes.ItemsSource;
        TitleField.MaxLength = NoteDay.MaxTitleLength;
        DetailsField.MaxLength = NoteDay.MaxDetailsLength;

        _dateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _dateTimer.Tick += (_, _) => RefreshDate();
        _dateTimer.Start();
    }

    public void ShowSidebar()
    {
        RefreshDate();
        if (!IsVisible)
        {
            _pointerInside = false;
            _keyboardReveal = false;
            PositionSidebar();
            Show();
        }
        Activate();
    }

    public void ToggleSidebar()
    {
        if (IsVisible)
            HideSidebar();
        else
            ShowSidebar();
    }

    public void OpenHistory()
    {
        try
        {
            Directory.CreateDirectory(_store.HistoryDirectory);
            Process.Start(new ProcessStartInfo(_store.HistoryDirectory) { UseShellExecute = true });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            ShowSidebar();
            SetStatus("The history folder could not be opened.");
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _source.AddHook(HandleWindowMessage);
        _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModAlt | ModNoRepeat, VirtualKeySpace);
        if (!_hotKeyRegistered)
        {
            _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModControl | ModAlt | ModNoRepeat, VirtualKeyL);
            ShortcutText.Text = _hotKeyRegistered ? "Ctrl + Alt + L" : "Open from tray";
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _dateTimer.Stop();
        if (_hotKeyRegistered && _source is not null && !_source.IsDisposed)
            UnregisterHotKey(_source.Handle, HotKeyId);
        base.OnClosed(e);
    }

    private IntPtr HandleWindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == HotKeyMessage && wParam == HotKeyId)
        {
            handled = true;
            Dispatcher.InvokeAsync(ToggleSidebar);
        }
        else if (message == TimeChangedMessage || (message == PowerBroadcastMessage && wParam == ResumeAutomatic))
        {
            Dispatcher.InvokeAsync(() => RefreshDate());
        }
        return IntPtr.Zero;
    }

    private void PositionSidebar()
    {
        _dockBounds = Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;
        IntPtr window = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(window, IntPtr.Zero, _dockBounds.Left, _dockBounds.Top, 0, 0, MoveOnlyFlags);
        _dockScale = Math.Max(96u, GetDpiForWindow(window)) / 96.0;
        Height = _dockBounds.Height / _dockScale;
        Resources["SlotRowHeight"] = Math.Clamp((Height - 240) / NoteDay.SlotCount, 41, 54);
        UpdateDockWidth(animate: false);
    }

    private void UpdateDockWidth(bool animate = true)
    {
        bool reveal = _pointerInside || _keyboardReveal || _renameMenuOpen || _editingSlot.HasValue;
        double target = IsHighlightEditor ? ExpandedWidth : reveal ? HoverWidth : RailWidth;
        double current = (double)GetValue(DockWidthProperty);
        bool changed = !Equals(GetAnimationBaseValue(DockWidthProperty), target);
        if (animate && changed && IsVisible && SystemParameters.ClientAreaAnimation && Math.Abs(current - target) > 1)
        {
            BeginAnimation(DockWidthProperty, new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(175))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
            SetValue(DockWidthProperty, target);
        }
        else if (!animate || changed)
        {
            BeginAnimation(DockWidthProperty, null);
            SetValue(DockWidthProperty, target);
            ApplyDockWidth(target);
        }
    }

    private void ApplyDockWidth(double logicalWidth)
    {
        if (!IsInitialized || _source is null || _dockScale == 0)
            return;

        bool showBoard = logicalWidth >= HoverWidth - 24;
        DockContent.Visibility = showBoard ? Visibility.Visible : Visibility.Collapsed;
        int width = Math.Min((int)Math.Round(logicalWidth * _dockScale), _dockBounds.Width);
        Width = width / _dockScale;
        SetWindowPos(_source.Handle, IntPtr.Zero, _dockBounds.Right - width, _dockBounds.Top,
            width, _dockBounds.Height, MoveFlags);
    }

    private void PointerEntered(object sender, MouseEventArgs e)
    {
        _pointerInside = true;
        UpdateDockWidth();
    }

    private void PointerLeft(object sender, MouseEventArgs e)
    {
        _pointerInside = false;
        if (_magnifiedTile is { } tile)
            SetTileScale(tile, 1);
        UpdateDockWidth();
    }

    private void TileEntered(object sender, MouseEventArgs e) => MagnifyTile((FrameworkElement)sender);

    private void TileLeft(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(sender, _magnifiedTile))
            SetTileScale(_magnifiedTile, 1);
    }

    private void MagnifyTile(FrameworkElement tile)
    {
        if (_magnifiedTile is { } previous && !ReferenceEquals(tile, previous))
            SetTileScale(previous, 1, animate: false);

        _magnifiedTile = tile;
        SetTileScale(tile, tile is Button ? 1.22 : 1.04);
    }

    private static void SetTileScale(FrameworkElement tile, double scale, bool animate = true)
    {
        if (tile.RenderTransform is not ScaleTransform transform)
        {
            transform = new ScaleTransform();
            tile.RenderTransform = transform;
        }

        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            transform.ScaleX = transform.ScaleY = scale;
            return;
        }

        var transition = new DoubleAnimation(scale, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, transition);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, transition);
    }

    private void ScrollRail(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0)
            return;

        int index = (_magnifiedTile?.DataContext as SlotView)?.Index ?? (e.Delta < 0 ? -1 : _slots.Length);
        index = Math.Clamp(index + (e.Delta < 0 ? 1 : -1), 0, _slots.Length - 1);
        var host = index < NoteDay.HighlightCount ? RailPriorities : RailNotes;
        int hostIndex = index < NoteDay.HighlightCount ? index : index - NoteDay.HighlightCount;
        if (host.ItemContainerGenerator.ContainerFromIndex(hostIndex) is ContentPresenter presenter &&
            host.ItemTemplate.FindName("RailTile", presenter) is Button tile)
        {
            MagnifyTile(tile);
            if (IsActive)
                tile.Focus();
            e.Handled = true;
        }
    }

    private void RevealFromRail(object sender, RoutedEventArgs e)
    {
        _keyboardReveal = true;
        UpdateDockWidth(animate: false);
        DockContent.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void ReleaseKeyboardReveal(object sender, EventArgs e)
    {
        _keyboardReveal = false;
        UpdateDockWidth();
    }

    private bool RefreshDate()
    {
        var today = _today();
        if (_day?.Date == today)
            return true;

        DateText.Text = today.ToString("ddd, MMM d", CultureInfo.CurrentCulture);
        bool editorWasOpen = _editingSlot.HasValue;
        CloseEditor();
        try
        {
            RenderDay(_store.Load(today));
            Board.IsEnabled = true;
            SetStatus(editorWasOpen ? "A new day started. The previous draft was closed." : null);
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            // Keep the file intact. An empty display cannot be edited until loading succeeds.
            RenderSlots(NoteDay.Empty(today));
            _day = null;
            Board.IsEnabled = false;
            SetStatus("Today's notes could not be read. Check the history folder.");
            return false;
        }
    }

    private void RenderDay(NoteDay day)
    {
        _day = day;
        RenderSlots(day);
    }

    private void RenderSlots(NoteDay day)
    {
        for (int slot = 0; slot < _slots.Length; slot++)
            _slots[slot].Update(day.Slots[slot]);

        int complete = day.Slots.Count(note => note?.CompletedAt is not null);
        int filled = day.Slots.Count(note => note is not null);
        Progress.Maximum = filled == 0 ? NoteDay.SlotCount : filled;
        Progress.Value = complete;
        ProgressText.Text = filled == 0 ? "7 slots open" : $"{complete} of {filled} done";
    }

    private bool PutNote(int slot, StickyNote? note, DateOnly expectedDate)
    {
        if (!RefreshDate() || _day is not { } day || day.Date != expectedDate)
            return false;

        var updated = (StickyNote?[])day.Slots.Clone();
        updated[slot] = note;
        var next = day with { Slots = updated };
        try
        {
            _store.Save(next);
            RenderDay(next);
            SetStatus(null);
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetStatus("The change could not be saved. Try again after checking the history folder.");
            return false;
        }
    }

    private void ClickSlot(object sender, RoutedEventArgs e)
    {
        DateOnly? displayedDate = _day?.Date;
        if (!RefreshDate() || _day is not { } day || displayedDate != day.Date)
            return;

        var button = (Button)sender;
        var slot = (SlotView)button.DataContext;
        if (!slot.IsHighlight && day.Slots[slot.Index] is { } note)
            ToggleNote(day, slot.Index, note);
        else
            OpenEditor(button, slot.Index, day.Slots[slot.Index]);
    }

    private void ClickSlotAction(object sender, RoutedEventArgs e)
    {
        DateOnly? displayedDate = _day?.Date;
        if (!RefreshDate() || _day is not { } day || displayedDate != day.Date)
            return;

        var button = (Button)sender;
        var slot = (SlotView)button.DataContext;
        if (day.Slots[slot.Index] is not { } note)
            return;

        if (slot.IsHighlight)
            ToggleNote(day, slot.Index, note);
        else
            OpenEditor(button, slot.Index, note);
    }

    private void ToggleNote(NoteDay day, int index, StickyNote note) =>
        PutNote(index, note with { CompletedAt = note.CompletedAt is null ? DateTimeOffset.Now : null }, day.Date);

    private void RenameFromMenu(object sender, RoutedEventArgs e)
    {
        if (ItemsControl.ItemsControlFromItemContainer((MenuItem)sender) is ContextMenu { PlacementTarget: Button button })
            RenameNote(button);
    }

    private void RenameMenuOpened(object sender, RoutedEventArgs e)
    {
        _renameMenuOpen = true;
        UpdateDockWidth();
    }

    private void RenameMenuClosed(object sender, RoutedEventArgs e)
    {
        _renameMenuOpen = false;
        UpdateDockWidth();
    }

    private void RenameNote(Button button)
    {
        if (button.DataContext is not SlotView slot || _editingSlot.HasValue)
            return;

        var displayedDate = _day?.Date;
        if (!RefreshDate() || _day is not { } day || day.Date != displayedDate)
            return;

        OpenEditor(button, slot.Index, day.Slots[slot.Index]);
        if (day.Slots[slot.Index] is not null)
            EditorHeading.Text = "Rename Note";
    }

    private void OpenEditor(Button opener, int index, StickyNote? note)
    {
        _editingSlot = index;
        _editorOpener = opener;
        EditorHeading.Text = note is null ? "Add Note" : "Edit Note";
        EditorPriority.Visibility = IsHighlightEditor ? Visibility.Visible : Visibility.Collapsed;
        TitleField.Text = note?.Title ?? "";
        DetailsField.Text = note?.Details ?? "";
        DeleteButton.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        Board.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        UpdateDockWidth();
        Editor.ScrollToTop();
        TitleField.Focus();
        TitleField.SelectAll();
        SetStatus(null);
    }

    private void CloseEditor()
    {
        if (_editingSlot is null)
            return;

        _editingSlot = null;
        Editor.Visibility = Visibility.Collapsed;
        Board.Visibility = Visibility.Visible;
        TitleField.Clear();
        DetailsField.Clear();
        UpdateDockWidth();
        if (IsActive)
            _editorOpener?.Focus();
        _editorOpener = null;
    }

    private void SaveEditor()
    {
        if (_editingSlot is not int slot || _day is not { } day || !RefreshDate() || _editingSlot is null)
            return;

        string title = string.Join(' ', TitleField.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (title.Length == 0)
        {
            SetStatus("Enter a title to save this note.");
            TitleField.Focus();
            return;
        }

        var note = new StickyNote(title, DetailsField.Text.Trim(), day.Slots[slot]?.CompletedAt);
        if (PutNote(slot, note, day.Date))
            CloseEditor();
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (_editingSlot is int slot && _day is { } day && PutNote(slot, null, day.Date))
        {
            _editorOpener = null;
            CloseEditor();
        }
    }

    private void SaveClick(object sender, RoutedEventArgs e) => SaveEditor();
    private void OpenHistoryClick(object sender, RoutedEventArgs e) => OpenHistory();
    private void HideClick(object sender, RoutedEventArgs e) => HideSidebar();

    private void HideSidebar()
    {
        Hide();
        _pointerInside = false;
        _keyboardReveal = false;
        UpdateDockWidth(animate: false);
    }

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        CloseEditor();
        SetStatus(null);
    }

    private void HandleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2 && Keyboard.FocusedElement is Button { DataContext: SlotView } button)
        {
            RenameNote(button);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_editingSlot.HasValue)
                CancelClick(sender, e);
            else
                HideSidebar();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && _editingSlot.HasValue)
        {
            SaveEditor();
            e.Handled = true;
        }
    }

    private void SetStatus(string? text)
    {
        StatusText.Text = text ?? "";
        StatusText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}

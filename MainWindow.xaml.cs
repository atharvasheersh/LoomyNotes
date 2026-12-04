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
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;
    private const uint VirtualKeyL = 0x4C;
    private const uint MoveFlags = 0x0014; // SWP_NOACTIVATE | SWP_NOZORDER
    private const uint MoveOnlyFlags = MoveFlags | 0x0001; // SWP_NOSIZE

    private readonly NoteStore _store;
    private readonly Func<DateOnly> _today;
    private readonly DispatcherTimer _dateTimer;
    private readonly SlotView[] _slots;
    private NoteDay? _day;
    private int? _editingSlot;
    private Button? _editorOpener;
    private HwndSource? _source;
    private bool _hotKeyRegistered;

    internal MainWindow(NoteStore store, Func<DateOnly>? today = null)
    {
        InitializeComponent();
        _store = store;
        _today = today ?? (() => DateOnly.FromDateTime(DateTime.Now));
        _slots = Enumerable.Range(0, NoteDay.SlotCount).Select(index => new SlotView(index)).ToArray();
        Highlights.ItemsSource = _slots.Take(NoteDay.HighlightCount);
        Notes.ItemsSource = _slots.Skip(NoteDay.HighlightCount);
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
            PositionSidebar();
            Show();
        }
        Activate();
    }

    public void ToggleSidebar()
    {
        if (IsVisible)
            Hide();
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
        _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModAlt | ModShift | ModNoRepeat, VirtualKeyL);
        if (!_hotKeyRegistered)
        {
            _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModControl | ModAlt | ModNoRepeat, VirtualKeyL);
            ShortcutText.Text = _hotKeyRegistered ? "Ctrl + Alt + L" : "Open from the tray";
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
        return IntPtr.Zero;
    }

    private void PositionSidebar()
    {
        var work = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        IntPtr window = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(window, IntPtr.Zero, work.Left, work.Top, 0, 0, MoveOnlyFlags);
        double scale = Math.Max(96u, GetDpiForWindow(window)) / 96.0;
        int margin = (int)Math.Round(16 * scale);
        int width = Math.Min((int)Math.Round(346 * scale), Math.Max(1, work.Width - margin * 2));
        int height = Math.Min((int)Math.Round(610 * scale), Math.Max(1, work.Height - margin * 2));
        Width = width / scale;
        Height = height / scale;
        SetWindowPos(window, IntPtr.Zero, work.Right - width - margin,
            work.Top + (work.Height - height) / 2, width, height, MoveFlags);
    }

    private bool RefreshDate()
    {
        var today = _today();
        if (_day?.Date == today)
            return true;

        DateText.Text = today.ToString("dddd, MMMM d", CultureInfo.CurrentCulture);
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
        if (day.Slots[slot.Index] is { } note)
            PutNote(slot.Index, note with { CompletedAt = note.CompletedAt is null ? DateTimeOffset.Now : null }, day.Date);
        else
            OpenEditor(button, slot.Index, null);
    }

    private void EditSlot(object sender, RoutedEventArgs e)
    {
        DateOnly? displayedDate = _day?.Date;
        if (!RefreshDate() || _day is not { } day || displayedDate != day.Date)
            return;

        var button = (Button)sender;
        var slot = (SlotView)button.DataContext;
        OpenEditor(button, slot.Index, day.Slots[slot.Index]);
    }

    private void OpenEditor(Button opener, int index, StickyNote? note)
    {
        _editingSlot = index;
        _editorOpener = opener;
        string kind = index < NoteDay.HighlightCount ? "highlight" : "note";
        EditorHeading.Text = note is null ? $"Add {kind}" : $"Edit {kind}";
        TitleField.Text = note?.Title ?? "";
        DetailsField.Text = note?.Details ?? "";
        DeleteButton.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        Board.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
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
    private void HideClick(object sender, RoutedEventArgs e) => Hide();

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        CloseEditor();
        SetStatus(null);
    }

    private void HandleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_editingSlot.HasValue)
                CancelClick(sender, e);
            else
                Hide();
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

    private void GrowSlot(object sender, MouseEventArgs e) => AnimateSlot((Grid)sender, 1.028);
    private void ShrinkSlot(object sender, MouseEventArgs e) => AnimateSlot((Grid)sender, 1);

    private static void AnimateSlot(Grid card, double scale)
    {
        if (!SystemParameters.ClientAreaAnimation && scale > 1)
            return;

        var transform = (ScaleTransform)card.RenderTransform;
        if (transform.IsFrozen)
        {
            transform = transform.Clone();
            card.RenderTransform = transform;
        }
        var animation = new DoubleAnimation(scale, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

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

using System;
using System.Collections.Generic;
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
    private const int RailWidth = 86;
    private const int ScreenInset = 7;
    private const int HoverWidth = 295;
    private const int ExpandedWidth = 429;
    private const int WheelDeltaPerNote = 120;
    private const double WheelDamping = 23;

    private static readonly DependencyProperty DockWidthProperty = DependencyProperty.Register(
        "DockWidth", typeof(double), typeof(MainWindow), new PropertyMetadata((double)RailWidth,
            (window, change) => ((MainWindow)window).ApplyDockWidth((double)change.NewValue)));

    private readonly NoteStore _store;
    private readonly Func<DateOnly> _today;
    private readonly DispatcherTimer _dateTimer;
    private readonly DispatcherTimer _fullscreenTimer;
    private readonly SlotView[] _slots;
    private NoteDay? _day;
    private int? _editingSlot;
    private Guid _editorNoteId;
    private Button? _editorOpener;
    private HwndSource? _source;
    private DockGlass? _glass;
    private bool _hotKeyRegistered;
    private System.Drawing.Rectangle _monitorBounds;
    private System.Drawing.Rectangle _dockBounds;
    private double _dockScale;
    private bool _overviewOpen;
    private bool _helpOpen;
    private bool _pointerInside;
    private FrameworkElement? _magnifiedTile;
    private readonly List<FrameworkElement> _bouncingTiles = [];
    private readonly List<(int Index, ScaleTransform Scale, TranslateTransform Offset)> _wheelTiles = [];
    private long _wheelFrameTimestamp;
    private int _wheelRemainder;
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
        ProfileNameField.MaxLength = SidebarPreferences.MaxProfileNameLength;
        _settingsStore = new PreferencesStore(_store.DataDirectory);
        InitializePreferences();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
                ApplyDockWidth((double)GetValue(DockWidthProperty));
            else
            {
                ResetBounce();
                _glass?.Hide();
            }
        };

        _dateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _dateTimer.Tick += (_, _) => RefreshDate();
        _dateTimer.Start();
        _fullscreenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _fullscreenTimer.Tick += (_, _) => UpdateFullscreenVisibility();
    }

    public void ShowSidebar()
    {
        RefreshDate();
        if (!IsVisible && !_fullscreenTimer.IsEnabled)
        {
            _overviewOpen = false;
            _helpOpen = false;
            _settingsOpen = false;
            _profileOpen = false;
            _pointerInside = false;
            UpdatePanelVisibility();
            PositionSidebar();
        }
        _fullscreenTimer.Start();
        UpdateFullscreenVisibility(activate: true);
    }

    public void ToggleSidebar()
    {
        if (_fullscreenTimer.IsEnabled)
            HideSidebar();
        else
            ShowSidebar();
    }

    public void OpenHistory()
    {
        try
        {
            Directory.CreateDirectory(_store.HistoryDirectory);
            try { _store.RebuildStatusFolders(); }
            catch (Exception error) when (IsStorageError(error))
            {
                if (_settingsOpen)
                    SetSettingsStatus("Some Done and Pending folders could not be refreshed.");
                else
                    SetStatus("Some Done and Pending folders could not be refreshed.");
            }
            Process.Start(new ProcessStartInfo(_store.HistoryDirectory) { UseShellExecute = true });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            ShowSidebar();
            if (_settingsOpen)
                SetSettingsStatus("The history folder could not be opened.");
            else
                SetStatus("The history folder could not be opened.");
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _source.AddHook(HandleWindowMessage);
        _glass = DockGlass.TryCreate();
        _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModAlt | ModNoRepeat, VirtualKeySpace);
        if (!_hotKeyRegistered)
        {
            _hotKeyRegistered = RegisterHotKey(_source.Handle, HotKeyId, ModControl | ModAlt | ModNoRepeat, VirtualKeyL);
            HelpShortcut.Text = _hotKeyRegistered
                ? "Press Ctrl + Alt + L to show or hide the sidebar."
                : "Open the sidebar from the Windows system tray. Press Esc to hide it.";
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _dateTimer.Stop();
        _fullscreenTimer.Stop();
        StopWheelGlide();
        _glass?.Dispose();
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
        _monitorBounds = Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;
        IntPtr window = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(window, IntPtr.Zero, _monitorBounds.Left, _monitorBounds.Top, 0, 0, MoveOnlyFlags);
        _dockScale = Math.Max(96u, GetDpiForWindow(window)) / 96.0;
        UpdateDockBounds();
        UpdateDockWidth(animate: false);
    }

    private void UpdateDockBounds()
    {
        if (_dockScale == 0)
            return;

        int inset = IsClassic ? 0 : (int)Math.Round(ScreenInset * _dockScale);
        _dockBounds = System.Drawing.Rectangle.Inflate(_monitorBounds, -inset, -inset);
        Height = _dockBounds.Height / _dockScale;
        Resources["SlotRowHeight"] = Math.Clamp((Height - 240) / NoteDay.SlotCount, 41, 54);
    }

    private void UpdateDockWidth(bool animate = true)
    {
        bool editing = _editingSlot.HasValue;
        bool reveal = _overviewOpen || _helpOpen || _profileOpen || editing || (IsClassic && _pointerInside);
        bool wide = _settingsOpen || (!_helpOpen && !_profileOpen && editing && (!IsClassic || IsHighlightEditor));
        double target = wide ? ExpandedWidth : reveal ? HoverWidth : RailWidth;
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

        bool showPanel = logicalWidth >= HoverWidth - 24;
        bool becomingVisible = showPanel && DockContent.Visibility != Visibility.Visible;
        DockContent.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;
        if (becomingVisible)
        {
            if (_settingsOpen)
                Dispatcher.InvokeAsync(FocusSettings, DispatcherPriority.Input);
            else if (_profileOpen)
                Dispatcher.InvokeAsync(FocusProfile, DispatcherPriority.Input);
            else if (_helpOpen)
                Dispatcher.InvokeAsync(FocusHelp, DispatcherPriority.Input);
            else if (_editingSlot.HasValue)
                Dispatcher.InvokeAsync(FocusEditor, DispatcherPriority.Input);
        }
        int width = Math.Min((int)Math.Round(logicalWidth * _dockScale), _dockBounds.Width);
        Width = width / _dockScale;
        int left = _dockBounds.Right - width;
        SetWindowPos(_source.Handle, IntPtr.Zero, left, _dockBounds.Top, width, _dockBounds.Height, MoveFlags);
        if (IsClassic)
        {
            _glass?.Hide();
        }
        else if (IsVisible)
        {
            int rail = Math.Min(width, (int)Math.Round(RailWidth * _dockScale));
            _glass?.PlaceBehind(_source.Handle, _dockBounds.Right - rail, _dockBounds.Top, rail, _dockBounds.Height,
                (int)Math.Round(DockSurface.CornerRadius.TopLeft * 2 * _dockScale));
        }
    }

    private void PointerEntered(object sender, MouseEventArgs e)
    {
        _pointerInside = true;
        if (IsClassic)
            UpdateDockWidth();
    }

    private void PointerLeft(object sender, MouseEventArgs e)
    {
        _pointerInside = false;
        ResetBounce();
        if (IsClassic)
            UpdateDockWidth();
    }

    private void RailTileEntered(object sender, MouseEventArgs e) =>
        MagnifyTile((Button)((Grid)sender).Children[0]);

    private void RailTileLeft(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(((Grid)sender).Children[0], _magnifiedTile))
            ResetBounce();
    }

    private void TileEntered(object sender, MouseEventArgs e) => MagnifyTile((FrameworkElement)sender);

    private void TileLeft(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(sender, _magnifiedTile))
            ResetBounce();
    }

    private void MagnifyTile(FrameworkElement tile)
    {
        if (ReferenceEquals(tile, _magnifiedTile))
            return;

        ResetBounce();
        _magnifiedTile = tile;
        if (tile is Button && tile.DataContext is SlotView slot)
        {
            foreach (int distance in new[] { -1, 1 })
            {
                if (GetRailTile(slot.Index + distance) is { } neighbor)
                    Bounce(neighbor, RailPose(distance));
            }

            Bounce(tile, RailPose(0));
        }
        else
        {
            Bounce(tile, (1.035, 0, 0));
        }
    }

    private static (double Scale, double X, double Y) RailPose(int distance) => distance switch
    {
        0 => (1.22, -5, -3),
        -1 or 1 => (1.08, -2, distance * 2),
        _ => (1, 0, 0)
    };

    private void Bounce(FrameworkElement tile, (double Scale, double X, double Y) pose)
    {
        _bouncingTiles.Add(tile);
        SetTileMotion(tile, pose.Scale, pose.X, pose.Y, bounce: true);
    }

    private void ResetBounce()
    {
        StopWheelGlide();
        _wheelRemainder = 0;
        foreach (var tile in _bouncingTiles)
            SetTileMotion(tile, 1, 0, 0, bounce: false);

        _bouncingTiles.Clear();
        _magnifiedTile = null;
    }

    private static void SetTileMotion(FrameworkElement tile, double size, double x, double y, bool bounce)
    {
        var (scale, offset) = GetTileTransforms(tile);
        AnimateComponent(scale, ScaleTransform.ScaleXProperty, size, 1, bounce);
        AnimateComponent(scale, ScaleTransform.ScaleYProperty, size, 1, bounce);
        AnimateComponent(offset, TranslateTransform.XProperty, x, 0, bounce);
        AnimateComponent(offset, TranslateTransform.YProperty, y, 0, bounce);
    }

    private static (ScaleTransform Scale, TranslateTransform Offset) GetTileTransforms(FrameworkElement tile)
    {
        if (tile.RenderTransform is not TransformGroup motion)
        {
            motion = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } };
            tile.RenderTransform = motion;
        }

        return ((ScaleTransform)motion.Children[0], (TranslateTransform)motion.Children[1]);
    }

    private static void AnimateComponent(Animatable element, DependencyProperty property, double target, double neutral, bool bounce)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            element.SetValue(property, target);
            return;
        }

        double from = (double)element.GetValue(property);
        var transition = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        transition.KeyFrames.Add(new LinearDoubleKeyFrame(from, TimeSpan.Zero));
        if (bounce && target != neutral)
        {
            double distance = target - neutral;
            transition.KeyFrames.Add(new EasingDoubleKeyFrame(target + distance * 0.46, TimeSpan.FromMilliseconds(110),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            transition.KeyFrames.Add(new EasingDoubleKeyFrame(target - distance * 0.14, TimeSpan.FromMilliseconds(225),
                new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        }
        transition.KeyFrames.Add(new EasingDoubleKeyFrame(target, TimeSpan.FromMilliseconds(bounce ? 320 : 160),
            new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        element.BeginAnimation(property, transition);
        element.SetValue(property, target);
    }

    private void ScrollRail(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0)
            return;

        e.Handled = true;
        _wheelRemainder -= e.Delta;
        int steps = _wheelRemainder / WheelDeltaPerNote;
        _wheelRemainder %= WheelDeltaPerNote;
        if (steps == 0)
            return;

        int current = (_magnifiedTile?.DataContext as SlotView)?.Index ?? (steps > 0 ? -1 : _slots.Length);
        int index = Math.Clamp(current + steps, 0, _slots.Length - 1);
        if (index == current || GetRailTile(index) is not { } tile)
            return;

        _magnifiedTile = tile;
        StartWheelGlide();
        tile.BringIntoView();
        if (IsActive)
            tile.Focus();
    }

    private void StartWheelGlide()
    {
        if (_wheelFrameTimestamp != 0)
            return;

        for (int index = 0; index < _slots.Length; index++)
        {
            if (GetRailTile(index) is not { } tile)
                continue;

            var (scale, offset) = GetTileTransforms(tile);
            HoldAnimatedValue(scale, ScaleTransform.ScaleXProperty);
            HoldAnimatedValue(scale, ScaleTransform.ScaleYProperty);
            HoldAnimatedValue(offset, TranslateTransform.XProperty);
            HoldAnimatedValue(offset, TranslateTransform.YProperty);
            _wheelTiles.Add((index, scale, offset));
            if (!_bouncingTiles.Contains(tile))
                _bouncingTiles.Add(tile);
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            AdvanceWheelGlide(1);
            StopWheelGlide();
            return;
        }

        _wheelFrameTimestamp = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += RenderWheelGlide;
    }

    private static void HoldAnimatedValue(Animatable element, DependencyProperty property)
    {
        object current = element.GetValue(property);
        element.BeginAnimation(property, null);
        element.SetValue(property, current);
    }

    private void RenderWheelGlide(object? sender, EventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(_wheelFrameTimestamp, now).TotalSeconds;
        _wheelFrameTimestamp = now;
        if (AdvanceWheelGlide(1 - Math.Exp(-WheelDamping * elapsed)))
            StopWheelGlide();
    }

    private bool AdvanceWheelGlide(double amount)
    {
        int selected = ((SlotView)_magnifiedTile!.DataContext).Index;
        bool settled = true;
        foreach (var (index, scale, offset) in _wheelTiles)
        {
            var target = RailPose(index - selected);
            scale.ScaleX = Approach(scale.ScaleX, target.Scale, amount, 0.001);
            scale.ScaleY = Approach(scale.ScaleY, target.Scale, amount, 0.001);
            offset.X = Approach(offset.X, target.X, amount, 0.025);
            offset.Y = Approach(offset.Y, target.Y, amount, 0.025);
            settled &= scale.ScaleX == target.Scale && scale.ScaleY == target.Scale &&
                       offset.X == target.X && offset.Y == target.Y;
        }

        return settled;
    }

    private static double Approach(double current, double target, double amount, double tolerance)
    {
        double next = current + (target - current) * amount;
        return Math.Abs(target - next) <= tolerance ? target : next;
    }

    private void StopWheelGlide()
    {
        if (_wheelFrameTimestamp != 0)
            CompositionTarget.Rendering -= RenderWheelGlide;

        _wheelFrameTimestamp = 0;
        _wheelTiles.Clear();
    }

    private Button? GetRailTile(int index)
    {
        if (index < 0 || index >= _slots.Length)
            return null;

        var host = index < NoteDay.HighlightCount ? RailPriorities : RailNotes;
        int hostIndex = index < NoteDay.HighlightCount ? index : index - NoteDay.HighlightCount;
        return host.ItemContainerGenerator.ContainerFromIndex(hostIndex) is ContentPresenter presenter
            ? host.ItemTemplate.FindName("RailTile", presenter) as Button
            : null;
    }

    private void RevealFromRail(object sender, RoutedEventArgs e)
    {
        _helpOpen = false;
        _settingsOpen = false;
        _profileOpen = false;
        _overviewOpen = !_overviewOpen;
        UpdatePanelVisibility();
        UpdateDockWidth(animate: false);
        if (_overviewOpen)
            DockContent.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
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
        ProgressText.Text = $"{complete} of {filled} done";
        CompletionSummary.Visibility = filled == 0 ? Visibility.Collapsed : Visibility.Visible;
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
        if (!ReferenceEquals(button, GetRailTile(slot.Index)) && !slot.IsHighlight && day.Slots[slot.Index] is { } note)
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
        _helpOpen = false;
        _settingsOpen = false;
        _profileOpen = false;
        if (_editingSlot.HasValue)
        {
            UpdatePanelVisibility();
            SetStatus("Save or cancel the open note first.");
            return;
        }

        _editingSlot = index;
        _editorNoteId = note?.Id ?? Guid.NewGuid();
        _editorOpener = opener;
        EditorHeading.Text = note is null ? "Add Note" : "Edit Note";
        EditorPriority.Visibility = IsHighlightEditor ? Visibility.Visible : Visibility.Collapsed;
        TitleField.Text = note?.Title ?? "";
        DetailsField.Text = note?.Details ?? "";
        ShowNoteImage(note?.ImagePng);
        DeleteButton.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        CompleteButton.Visibility = DeleteButton.Visibility;
        CompleteButton.Content = note?.CompletedAt is null ? "Mark done" : "Reopen";
        TomorrowOptions.Visibility = Visibility.Collapsed;
        UpdatePanelVisibility();
        UpdateDockWidth();
        Editor.ScrollToTop();
        if (DockContent.IsVisible)
            FocusEditor();
        SetStatus(null);
    }

    private void FocusEditor()
    {
        if (_editingSlot.HasValue && !_helpOpen && !_settingsOpen && !_profileOpen)
        {
            TitleField.Focus();
            TitleField.SelectAll();
        }
    }

    private void CloseEditor()
    {
        if (_editingSlot is null)
            return;

        _editingSlot = null;
        UpdatePanelVisibility();
        TitleField.Clear();
        DetailsField.Clear();
        CloseDrawing(focus: false);
        ShowNoteImage(null);
        UpdateDockWidth();
        if (IsActive)
            _editorOpener?.Focus();
        _editorOpener = null;
    }

    private (NoteDay Day, int Slot, StickyNote Note)? ReadEditor()
    {
        if (_editingSlot is not int slot || _day is not { } day || !RefreshDate() || _editingSlot is null)
            return null;

        if (DrawingOpen)
        {
            SetAttachmentStatus("Use or cancel the drawing before saving the note.");
            return null;
        }

        string title = string.Join(' ', TitleField.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        string details = DetailsField.Text.Trim();
        if (title.Length == 0 && details.Length == 0 && _editorImage is null)
        {
            SetStatus("Add text or an image to save this note.");
            TitleField.Focus();
            return null;
        }

        var existing = day.Slots[slot];
        var note = new StickyNote(title, details, existing?.CompletedAt, _editorNoteId, existing?.RepeatedFrom, _editorImage);
        return (day, slot, note);
    }

    private void SaveEditor(bool toggleCompletion = false)
    {
        if (ReadEditor() is not { } draft)
            return;

        var (day, slot, note) = draft;
        if (toggleCompletion)
            note = note with { CompletedAt = note.CompletedAt is null ? DateTimeOffset.Now : null };

        if (PutNote(slot, note, day.Date))
            CloseEditor();
    }

    private void RepeatTomorrowClick(object sender, RoutedEventArgs e)
    {
        if (TomorrowOptions.IsVisible)
        {
            TomorrowOptions.Visibility = Visibility.Collapsed;
            return;
        }

        TomorrowOptions.Visibility = Visibility.Visible;
        TomorrowPriorityButton.BringIntoView();
        TomorrowPriorityButton.Focus();
    }

    private void RepeatAsPriorityClick(object sender, RoutedEventArgs e) => SaveRepeat(highPriority: true);
    private void RepeatAsNormalClick(object sender, RoutedEventArgs e) => SaveRepeat(highPriority: false);

    private void SaveRepeat(bool highPriority)
    {
        if (ReadEditor() is not { } draft)
            return;

        var (day, slot, note) = draft;
        string group = highPriority ? "High Priority" : "Normal";
        NoteDay? tomorrow;
        try
        {
            tomorrow = _store.Load(day.Date.AddDays(1)).WithRepeat(note, highPriority);
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetStatus("Tomorrow's notes could not be read. Check the save folder and try again.");
            return;
        }

        if (tomorrow is null)
        {
            SetStatus($"Tomorrow's {group} slots are full. Choose the other group or edit the note later.");
            return;
        }

        if (!PutNote(slot, note, day.Date))
            return;

        DeleteButton.Visibility = CompleteButton.Visibility = Visibility.Visible;
        try
        {
            _store.Save(tomorrow);
            TomorrowOptions.Visibility = Visibility.Collapsed;
            SetStatus($"Saved for today and repeated tomorrow as {group}.");
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetStatus("Saved for today. The repeat could not be saved. Check the save folder and try again.");
        }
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
    private void CompleteClick(object sender, RoutedEventArgs e) => SaveEditor(toggleCompletion: true);
    private void OpenHistoryClick(object sender, RoutedEventArgs e) => OpenHistory();
    private void HideClick(object sender, RoutedEventArgs e) => HideSidebar();

    internal void HideSidebar()
    {
        _fullscreenTimer.Stop();
        Hide();
        _overviewOpen = false;
        _helpOpen = false;
        _settingsOpen = false;
        _profileOpen = false;
        _pointerInside = false;
        UpdatePanelVisibility();
        ResetBounce();
        UpdateDockWidth(animate: false);
    }

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        CloseEditor();
        SetStatus(null);
    }

    private void HelpClick(object sender, RoutedEventArgs e)
    {
        if (_helpOpen)
        {
            CloseHelp();
            return;
        }

        _helpOpen = true;
        _settingsOpen = false;
        _profileOpen = false;
        UpdatePanelVisibility();
        UpdateDockWidth();
        HelpPanel.ScrollToTop();
        if (DockContent.IsVisible)
            FocusHelp();
    }

    private void FocusHelp()
    {
        if (_helpOpen)
            HelpDoneButton.Focus();
    }

    private void CloseHelp()
    {
        _helpOpen = false;
        UpdatePanelVisibility();
        bool returnToPanel = _editingSlot.HasValue || _overviewOpen;
        UpdateDockWidth(animate: returnToPanel);
        if (_editingSlot.HasValue)
            TitleField.Focus();
        else
            RailHelpButton.Focus();
    }

    private void UpdatePanelVisibility()
    {
        bool editing = _editingSlot.HasValue;
        bool showNotes = !_helpOpen && !_settingsOpen && !_profileOpen;
        Board.Visibility = showNotes && !editing ? Visibility.Visible : Visibility.Collapsed;
        Editor.Visibility = showNotes && editing ? Visibility.Visible : Visibility.Collapsed;
        HelpPanel.Visibility = _helpOpen ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = _settingsOpen ? Visibility.Visible : Visibility.Collapsed;
        ProfilePanel.Visibility = _profileOpen ? Visibility.Visible : Visibility.Collapsed;
        var showHeader = showNotes && (!editing || IsClassic) ? Visibility.Visible : Visibility.Collapsed;
        OverviewHeader.Visibility = OverviewHeaderBackground.Visibility = showHeader;
        UpdateStatusVisibility();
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
            if (_settingsOpen)
                CloseSettings();
            else if (_profileOpen)
                CloseProfile();
            else if (_helpOpen)
                CloseHelp();
            else if (_editingSlot.HasValue && DrawingOpen)
                CloseDrawing();
            else if (_editingSlot.HasValue)
                CancelClick(sender, e);
            else if (_overviewOpen)
            {
                _overviewOpen = false;
                UpdateDockWidth();
            }
            else
                HideSidebar();
            e.Handled = true;
        }
        else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && Editor.IsVisible)
        {
            e.Handled = TryPasteNoteImage();
        }
        else if (e.Key == Key.Enter && _profileOpen && ProfileNameField.IsFocused && Keyboard.Modifiers == ModifierKeys.None)
        {
            SaveProfile();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _editingSlot.HasValue && !_helpOpen && !_settingsOpen && !_profileOpen &&
                 (Keyboard.Modifiers == ModifierKeys.Control ||
                  Keyboard.Modifiers == ModifierKeys.None && _preferences.EnterSaves && (TitleField.IsFocused || DetailsField.IsFocused)))
        {
            SaveEditor();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Shift && DetailsField.IsFocused)
        {
            int start = DetailsField.SelectionStart;
            string lineBreak = Environment.NewLine;
            if (DetailsField.Text.Length - DetailsField.SelectionLength <= DetailsField.MaxLength - lineBreak.Length)
            {
                DetailsField.SelectedText = lineBreak;
                DetailsField.Select(start + lineBreak.Length, 0);
            }
            e.Handled = true;
        }
    }

    private void SetStatus(string? text)
    {
        StatusText.Text = text ?? "";
        UpdateStatusVisibility();
    }

    private void UpdateStatusVisibility() =>
        StatusBanner.Visibility = !_helpOpen && !_settingsOpen && !_profileOpen && StatusText.Text.Length > 0
            ? Visibility.Visible : Visibility.Collapsed;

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

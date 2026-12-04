using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace ProductivitySidebar;

internal sealed class SlotView(int index) : INotifyPropertyChanged
{
    private static readonly Brush RedFill = ColorBrush(229, 70, 39, 49);
    private static readonly Brush RedOutline = ColorBrush(255, 144, 73, 88);
    private static readonly Brush RedAccent = ColorBrush(255, 255, 143, 159);
    private static readonly Brush NeutralFill = ColorBrush(225, 43, 45, 63);
    private static readonly Brush NeutralOutline = ColorBrush(255, 73, 76, 101);
    private static readonly Brush NeutralAccent = ColorBrush(255, 173, 166, 232);
    private static readonly Brush NoteText = ColorBrush(255, 247, 246, 255);
    private static readonly Brush MutedText = ColorBrush(255, 193, 192, 215);
    private static readonly Geometry Plus = MarkerPath("M 1,5 L 9,5 M 5,1 L 5,9");
    private static readonly Geometry Check = MarkerPath("M 1,5 L 4,8 L 10,1");

    private StickyNote? _note;
    private bool IsHighlight => Index < NoteDay.HighlightCount;
    private bool IsDone => _note?.CompletedAt is not null;
    private string Name => IsHighlight ? "highlight" : "note";
    private int SlotNumber => IsHighlight ? Index + 1 : Index - NoteDay.HighlightCount + 1;

    public int Index { get; } = index;
    public string Label => _note?.Title ?? $"Add {Name}";
    public string ActionLabel => _note is null ? $"Add {Name} {SlotNumber}"
        : $"{(IsDone ? "Mark open" : "Complete")}: {_note.Title}";
    public string EditLabel => $"Edit: {_note?.Title}";
    public Visibility EditVisibility => _note is null ? Visibility.Collapsed : Visibility.Visible;
    public Brush Fill => IsHighlight ? RedFill : NeutralFill;
    public Brush Outline => IsHighlight ? RedOutline : NeutralOutline;
    public Brush Accent => IsHighlight ? RedAccent : NeutralAccent;
    public Brush Ink => _note is null || IsDone ? MutedText : NoteText;
    public Geometry? Marker => _note is null ? Plus : IsDone ? Check : null;
    public TextDecorationCollection? Decoration => IsDone ? TextDecorations.Strikethrough : null;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(StickyNote? note)
    {
        if (_note == note)
            return;

        _note = note;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private static Brush ColorBrush(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static Geometry MarkerPath(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}

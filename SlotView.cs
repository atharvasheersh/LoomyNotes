using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace ProductivitySidebar;

internal sealed class SlotView(int index) : INotifyPropertyChanged
{
    private static readonly Brush RedFill = ColorBrush(191, 87, 44, 53);
    private static readonly Brush RedOutline = ColorBrush(132, 211, 110, 127);
    private static readonly Brush RedAccent = ColorBrush(255, 255, 163, 171);
    private static readonly Brush NeutralFill = ColorBrush(125, 27, 62, 73);
    private static readonly Brush NeutralOutline = ColorBrush(91, 117, 166, 175);
    private static readonly Brush NeutralAccent = ColorBrush(255, 158, 219, 224);
    private static readonly Brush CompletedFill = ColorBrush(125, 17, 35, 43);
    private static readonly Brush NoteText = ColorBrush(255, 241, 251, 251);
    private static readonly Brush MutedText = ColorBrush(255, 195, 223, 225);
    private static readonly Geometry Plus = MarkerPath("M 1,5 L 9,5 M 5,1 L 5,9");
    private static readonly Geometry NoteLines = MarkerPath("M 1,2 L 11,2 M 1,6 L 11,6 M 1,10 L 7,10");
    private static readonly Geometry Check = MarkerPath("M 1,5 L 4,8 L 10,1");
    private static readonly Geometry Reopen = MarkerPath("M 4,1 L 1,4 L 4,7 M 1,4 L 7,4 C 11,4 11,10 7,10 L 5,10");
    private static readonly Geometry Pencil = MarkerPath("M 1,9 L 1,12 L 4,12 L 11.5,4.5 L 8.5,1.5 Z M 7,3 L 10,6");

    private StickyNote? _note;
    public bool IsHighlight => Index < NoteDay.HighlightCount;
    private bool IsDone => _note?.CompletedAt is not null;
    private string Name => IsHighlight ? "high-priority note" : "note";
    private int SlotNumber => IsHighlight ? Index + 1 : Index - NoteDay.HighlightCount + 1;

    public int Index { get; } = index;
    public string Label => _note?.Title ?? "Add Note";
    private string CompletionLabel => IsDone ? "Mark open" : "Complete";
    public string ActionLabel => _note is null ? $"Add {Name} {SlotNumber}"
        : $"{(IsHighlight ? "Open high-priority note" : CompletionLabel)}: {_note.Title}";
    public string RailActionLabel => $"Dock: {ActionLabel}";
    public string SecondaryAction => IsHighlight ? CompletionLabel : "Edit";
    public string SecondaryLabel => $"{SecondaryAction}: {_note?.Title}";
    public Geometry SecondaryIcon => IsHighlight ? (IsDone ? Reopen : Check) : Pencil;
    public Visibility SecondaryVisibility => _note is null ? Visibility.Collapsed : Visibility.Visible;
    public Brush Fill => IsDone ? CompletedFill : IsHighlight ? RedFill : NeutralFill;
    public Brush Outline => IsHighlight ? RedOutline : NeutralOutline;
    public Brush Accent => IsHighlight ? RedAccent : NeutralAccent;
    public Brush Ink => _note is null || IsDone ? MutedText : NoteText;
    public Geometry? Marker => _note is null ? Plus : IsDone ? Check : null;
    public Geometry RailMarker => _note is null ? Plus : IsDone ? Check : NoteLines;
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

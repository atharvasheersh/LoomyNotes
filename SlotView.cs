using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ProductivitySidebar;

internal sealed class SlotView(int index) : INotifyPropertyChanged
{
    private static readonly Brush PriorityFill = GrayBrush(238, 202);
    private static readonly Brush PriorityDoneFill = GrayBrush(232, 181);
    private static readonly Brush PriorityOutline = GrayBrush(189, 140);
    private static readonly Brush PriorityAccent = GrayBrush(255, 50);
    private static readonly Brush PriorityDoneInk = GrayBrush(255, 62);
    private static readonly Brush NeutralFill = GrayBrush(212, 26);
    private static readonly Brush NeutralOutline = GrayBrush(96, 181);
    private static readonly Brush NeutralAccent = GrayBrush(255, 211);
    private static readonly Brush CompletedFill = GrayBrush(138, 31);
    private static readonly Brush NoteText = GrayBrush(255, 247);
    private static readonly Brush MutedText = GrayBrush(255, 196);
    private static readonly Brush ClassicPriorityFill = new SolidColorBrush(Color.FromArgb(191, 87, 44, 53));
    private static readonly Brush ClassicPriorityOutline = new SolidColorBrush(Color.FromArgb(132, 211, 110, 127));
    private static readonly Brush ClassicPriorityAccent = new SolidColorBrush(Color.FromRgb(255, 163, 171));
    private static readonly Geometry Plus = MarkerPath("M 1,5 L 9,5 M 5,1 L 5,9");
    private static readonly Geometry NoteLines = MarkerPath("M 1,2 L 11,2 M 1,6 L 11,6 M 1,10 L 7,10");
    private static readonly Geometry Check = MarkerPath("M 1,5 L 4,8 L 10,1");
    private static readonly Geometry Reopen = MarkerPath("M 4,1 L 1,4 L 4,7 M 1,4 L 7,4 C 11,4 11,10 7,10 L 5,10");
    private static readonly Geometry Pencil = MarkerPath("M 1,9 L 1,12 L 4,12 L 11.5,4.5 L 8.5,1.5 Z M 7,3 L 10,6");

    private StickyNote? _note;
    private bool _classic;
    public bool IsHighlight => Index < NoteDay.HighlightCount;
    private bool IsDone => _note?.CompletedAt is not null;
    private string Name => IsHighlight ? "high-priority note" : "note";
    private int SlotNumber => IsHighlight ? Index + 1 : Index - NoteDay.HighlightCount + 1;

    public int Index { get; } = index;
    public string Label => TitlePreview ?? "Add Note";
    public string? TitlePreview => _note is null ? null : !string.IsNullOrWhiteSpace(_note.Title) ? _note.Title
        : !string.IsNullOrWhiteSpace(_note.Details) ? DetailsPreview : "Image note";
    public bool HasNote => _note is not null;
    public string DetailsPreview => MakeDetailsPreview(_note?.Details);
    public string PreviewBody => _note is null ? "" : !string.IsNullOrWhiteSpace(_note.Title) && DetailsPreview.Length > 0
        ? DetailsPreview : _note.ImagePng is not null ? "1 image" : "";
    private string CompletionLabel => IsDone ? "Mark open" : "Complete";
    public string ActionLabel => _note is null ? $"Add {Name} {SlotNumber}"
        : $"{(IsHighlight ? "Open high-priority note" : CompletionLabel)}: {Label}";
    public string RailActionLabel => _note is null ? $"Dock: {ActionLabel}" : $"Dock: Open {Name}: {Label}";
    public string SecondaryAction => IsHighlight ? CompletionLabel : "Edit";
    public string SecondaryLabel => $"{SecondaryAction}: {TitlePreview}";
    public Geometry SecondaryIcon => IsHighlight ? (IsDone ? Reopen : Check) : Pencil;
    public Visibility SecondaryVisibility => _note is null ? Visibility.Collapsed : Visibility.Visible;
    public Brush Fill => _classic && IsHighlight ? ClassicPriorityFill
        : IsHighlight ? (IsDone ? PriorityDoneFill : PriorityFill) : IsDone ? CompletedFill : NeutralFill;
    public Brush Outline => IsHighlight ? (_classic ? ClassicPriorityOutline : PriorityOutline) : NeutralOutline;
    public Brush Accent => IsHighlight ? (_classic ? ClassicPriorityAccent : PriorityAccent) : NeutralAccent;
    public Brush Ink => IsHighlight && !_classic ? (IsDone ? PriorityDoneInk : PriorityAccent)
        : _note is null || IsDone ? MutedText : NoteText;
    public Geometry? Marker => _note is null ? Plus : IsDone ? Check : null;
    public Geometry RailMarker => _note is null ? Plus : IsDone ? Check : NoteLines;
    public Visibility StatusDotVisibility => _note is null ? Visibility.Collapsed : Visibility.Visible;
    public double StatusDotOpacity => IsDone ? 0.45 : 1;
    public TextDecorationCollection? Decoration => IsDone ? TextDecorations.Strikethrough : null;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void UseClassicAppearance(bool classic)
    {
        if (_classic == classic)
            return;

        _classic = classic;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public void Update(StickyNote? note)
    {
        if (_note == note)
            return;

        _note = note;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private static string MakeDetailsPreview(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
            return "";

        const int limit = 96;
        string text = string.Join(' ', details.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var characters = StringInfo.ParseCombiningCharacters(text);
        if (characters.Length <= limit)
            return text;

        int boundary = characters[limit];
        int lastSpace = text.LastIndexOf(' ', boundary - 1);
        return text[..(lastSpace >= characters[limit - 20] ? lastSpace : boundary)].TrimEnd() + "…";
    }

    private static Brush GrayBrush(byte alpha, byte tone)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, tone, tone, tone));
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

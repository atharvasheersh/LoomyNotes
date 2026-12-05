using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProductivitySidebar;

internal sealed record StickyNote(string Title, string Details, DateTimeOffset? CompletedAt,
    Guid? Id = null, Guid? RepeatedFrom = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] byte[]? ImagePng = null);

internal sealed class HistoryConflictException(string message) : IOException(message);

internal sealed record NoteDay(DateOnly Date, StickyNote?[] Slots)
{
    public const int HighlightCount = 3;
    public const int SlotCount = 7;
    public const int MaxTitleLength = 100;
    public const int MaxDetailsLength = 2000;

    public static NoteDay Empty(DateOnly date) => new(date, new StickyNote?[SlotCount]);

    public NoteDay? WithRepeat(StickyNote source, bool highPriority)
    {
        Guid sourceId = source.Id ?? throw new ArgumentException("A repeated note must have an ID.", nameof(source));
        int first = highPriority ? 0 : HighlightCount;
        int end = highPriority ? HighlightCount : SlotCount;
        int previous = Array.FindIndex(Slots, note => note?.RepeatedFrom == sourceId);
        int target = previous >= first && previous < end
            ? previous
            : Enumerable.Range(first, end - first).FirstOrDefault(index => Slots[index] is null, -1);
        if (target < 0)
            return null;

        var updated = (StickyNote?[])Slots.Clone();
        Guid copyId = previous >= 0 ? Slots[previous]?.Id ?? Guid.NewGuid() : Guid.NewGuid();
        if (previous >= 0)
            updated[previous] = null;
        updated[target] = source with { Id = copyId, RepeatedFrom = sourceId, CompletedAt = null };
        return this with { Slots = updated };
    }
}

internal sealed class NoteStore(string dataDirectory, string defaultHistoryDirectory)
{
    private sealed record ArchivedNote(int Slot, string Title, string Details, DateTimeOffset? CompletedAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] byte[]? ImagePng);
    private sealed record StatusArchive(DateOnly Date, ArchivedNote[] Notes);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public NoteStore(string dataDirectory) : this(dataDirectory, Path.Combine(dataDirectory, "history")) { }

    public string DataDirectory { get; } = Path.GetFullPath(dataDirectory);
    public string HistoryDirectory { get; private set; } = NormalizeFolder(defaultHistoryDirectory);
    private string DefaultHistoryDirectory { get; } = NormalizeFolder(defaultHistoryDirectory);
    private string LegacyHistoryDirectory => Path.Combine(DataDirectory, "history");
    private string MigrationMarker => Path.Combine(DataDirectory, "documents-history-migrated");

    public string ResolveHistoryDirectory(string? folder) =>
        folder is null ? DefaultHistoryDirectory : NormalizeFolder(folder);

    public void UseHistoryDirectory(string? folder) => HistoryDirectory = ResolveHistoryDirectory(folder);

    public void OpenHistoryDirectory(string? folder)
    {
        if (folder is null && UsesNewDefault && Directory.Exists(LegacyHistoryDirectory) && !File.Exists(MigrationMarker))
        {
            HistoryDirectory = LegacyHistoryDirectory;
            CopyHistoryTo(DefaultHistoryDirectory);
        }

        UseHistoryDirectory(folder);
    }

    private bool UsesNewDefault => !SamePath(DefaultHistoryDirectory, LegacyHistoryDirectory);

    private static string NormalizeFolder(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static bool SamePath(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    public NoteDay Load(DateOnly date)
    {
        try
        {
            using var input = File.OpenRead(GetDayFile(date));
            var day = JsonSerializer.Deserialize<NoteDay>(input, JsonOptions);
            if (day is null || day.Date != date || day.Slots?.Length != NoteDay.SlotCount ||
                day.Slots.Any(note => note is not null &&
                    (note.Title is null || note.Title.Length > NoteDay.MaxTitleLength ||
                     note.Details is null || note.Details.Length > NoteDay.MaxDetailsLength ||
                     (note.ImagePng is null ? string.IsNullOrWhiteSpace(note.Title) && string.IsNullOrWhiteSpace(note.Details)
                         : !NoteImage.IsPng(note.ImagePng)))))
            {
                throw new InvalidDataException("The daily notes file has an invalid format.");
            }

            return day;
        }
        catch (FileNotFoundException)
        {
            return NoteDay.Empty(date);
        }
        catch (DirectoryNotFoundException)
        {
            return NoteDay.Empty(date);
        }
    }

    public void Save(NoteDay day)
    {
        string file = GetDayFile(day.Date);
        string directory = Path.GetDirectoryName(file)!;
        var previous = Load(day.Date);
        try
        {
            SyncStatusFolders(day);
            if (HasNotes(day))
                LocalFiles.WriteAtomic(file, output => JsonSerializer.Serialize(output, day, JsonOptions));
            else if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The dated snapshot commits last. Regenerate the status views from it when a write fails.
            try { SyncStatusFolders(previous); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (!HasNotes(previous))
                RemoveEmptyFolders(new DirectoryInfo(directory));
            throw;
        }

        if (!HasNotes(day))
            RemoveEmptyFolders(new DirectoryInfo(directory));
    }

    public void RebuildStatusFolders()
    {
        foreach (var (date, _) in EnumerateDays())
        {
            try { SyncStatusFolders(Load(date)); }
            catch (InvalidDataException) { }
            catch (JsonException) { }
        }
    }

    private void SyncStatusFolders(NoteDay day)
    {
        string directory = Path.GetDirectoryName(GetDayFile(day.Date))!;
        bool hasNotes = HasNotes(day);
        WriteBucket("Done", completed: true);
        WriteBucket("Pending", completed: false);
        return;

        void WriteBucket(string name, bool completed)
        {
            string folder = Path.Combine(directory, name);
            var notes = day.Slots.Select((note, index) => (Note: note, Slot: index + 1))
                .Where(entry => entry.Note is not null && (entry.Note.CompletedAt is not null) == completed)
                .Select(entry => new ArchivedNote(entry.Slot, entry.Note!.Title, entry.Note.Details, entry.Note.CompletedAt, entry.Note.ImagePng))
                .ToArray();
            if (hasNotes)
                Directory.CreateDirectory(folder);

            WriteArchive(Path.Combine(folder, "High Priority"), notes.Where(note => note.Slot <= NoteDay.HighlightCount).ToArray());
            WriteArchive(Path.Combine(folder, "Normal"), notes.Where(note => note.Slot > NoteDay.HighlightCount).ToArray());
            WriteArchive(folder, notes, keepFolder: hasNotes);
        }

        void WriteArchive(string folder, ArchivedNote[] notes, bool keepFolder = false)
        {
            string file = Path.Combine(folder, "notes.json");
            if (notes.Length == 0)
            {
                if (File.Exists(file))
                    File.Delete(file);
                if (!keepFolder && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
                return;
            }

            var data = JsonSerializer.SerializeToUtf8Bytes(new StatusArchive(day.Date, notes), JsonOptions);
            if (!File.Exists(file) || !File.ReadAllBytes(file).AsSpan().SequenceEqual(data))
                LocalFiles.WriteAtomic(file, output => output.Write(data));
        }
    }

    private static bool HasNotes(NoteDay day) => day.Slots.Any(note => note is not null);

    public void CopyHistoryTo(string destination)
    {
        if (SamePath(HistoryDirectory, destination))
            return;

        Directory.CreateDirectory(destination);
        var copies = new List<(string Source, string Target)>();
        foreach (var (_, source) in EnumerateDays())
        {
            string target = Path.Combine(destination, Path.GetRelativePath(HistoryDirectory, source));
            if (!File.Exists(target))
                copies.Add((source, target));
            else if (!File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(target)))
                throw new HistoryConflictException("That folder contains different notes for the same date. Choose another folder.");
        }

        foreach (var (source, target) in copies)
        {
            LocalFiles.WriteAtomic(target, output =>
            {
                using var input = File.OpenRead(source);
                input.CopyTo(output);
            }, overwrite: false);
        }

        var destinationStore = new NoteStore(DataDirectory, destination);
        destinationStore.RebuildStatusFolders();

        // A retained legacy copy must not restore notes deleted from the new default on a later launch.
        if (UsesNewDefault && SamePath(destination, DefaultHistoryDirectory) &&
            Directory.Exists(LegacyHistoryDirectory) && !File.Exists(MigrationMarker))
            LocalFiles.WriteAtomic(MigrationMarker, _ => { });
    }

    private IEnumerable<(DateOnly Date, string File)> EnumerateDays()
    {
        if (!Directory.Exists(HistoryDirectory))
            return [];

        var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint };
        return from year in Directory.EnumerateDirectories(HistoryDirectory, "????", options)
               from month in Directory.EnumerateDirectories(year, "??", options)
               from day in Directory.EnumerateDirectories(month, "????-??-??", options)
               let date = DateOnly.TryParseExact(Path.GetFileName(day), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                   DateTimeStyles.None, out var parsed) ? parsed : (DateOnly?)null
               where date.HasValue
               let file = GetDayFile(date.GetValueOrDefault())
               where string.Equals(Path.GetDirectoryName(file), day, StringComparison.OrdinalIgnoreCase) && File.Exists(file)
               select (date.GetValueOrDefault(), file);
    }

    private string GetDayFile(DateOnly date) => Path.Combine(
        HistoryDirectory,
        date.ToString("yyyy", CultureInfo.InvariantCulture),
        date.ToString("MM", CultureInfo.InvariantCulture),
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "notes.json");

    private void RemoveEmptyFolders(DirectoryInfo directory)
    {
        while (!string.Equals(directory.FullName, HistoryDirectory, StringComparison.OrdinalIgnoreCase))
        {
            try { directory.Delete(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }

            directory = directory.Parent!;
        }
    }
}

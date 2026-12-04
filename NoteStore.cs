using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ProductivitySidebar;

internal sealed record StickyNote(string Title, string Details, DateTimeOffset? CompletedAt);

internal sealed class HistoryConflictException(string message) : IOException(message);

internal sealed record NoteDay(DateOnly Date, StickyNote?[] Slots)
{
    public const int HighlightCount = 3;
    public const int SlotCount = 7;
    public const int MaxTitleLength = 100;
    public const int MaxDetailsLength = 2000;

    public static NoteDay Empty(DateOnly date) => new(date, new StickyNote?[SlotCount]);
}

internal sealed class NoteStore(string dataDirectory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string DataDirectory { get; } = Path.GetFullPath(dataDirectory);
    public string HistoryDirectory { get; private set; } = Path.Combine(Path.GetFullPath(dataDirectory), "history");

    public string ResolveHistoryDirectory(string? folder) =>
        folder is null ? Path.Combine(DataDirectory, "history") : Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    public void UseHistoryDirectory(string? folder) => HistoryDirectory = ResolveHistoryDirectory(folder);

    public NoteDay Load(DateOnly date)
    {
        try
        {
            using var input = File.OpenRead(GetDayFile(date));
            var day = JsonSerializer.Deserialize<NoteDay>(input, JsonOptions);
            if (day is null || day.Date != date || day.Slots?.Length != NoteDay.SlotCount ||
                day.Slots.Any(note => note is not null &&
                    (string.IsNullOrWhiteSpace(note.Title) || note.Title.Length > NoteDay.MaxTitleLength ||
                     note.Details is null || note.Details.Length > NoteDay.MaxDetailsLength)))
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
        if (day.Slots.All(note => note is null))
        {
            File.Delete(file);
            RemoveEmptyFolders(new DirectoryInfo(directory));
            return;
        }

        LocalFiles.WriteAtomic(file, output => JsonSerializer.Serialize(output, day, JsonOptions));
    }

    public void CopyHistoryTo(string destination)
    {
        if (string.Equals(HistoryDirectory, destination, StringComparison.OrdinalIgnoreCase))
            return;

        Directory.CreateDirectory(destination);
        if (!Directory.Exists(HistoryDirectory))
            return;

        var historyOptions = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint };
        var candidates = from year in Directory.EnumerateDirectories(HistoryDirectory, "????", historyOptions)
                         from month in Directory.EnumerateDirectories(year, "??", historyOptions)
                         from day in Directory.EnumerateDirectories(month, "????-??-??", historyOptions)
                         let date = DateOnly.TryParseExact(Path.GetFileName(day), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                             DateTimeStyles.None, out var parsed) ? parsed : (DateOnly?)null
                         where date.HasValue
                         let file = GetDayFile(date.GetValueOrDefault())
                         where string.Equals(Path.GetDirectoryName(file), day, StringComparison.OrdinalIgnoreCase) && File.Exists(file)
                         select (Source: file, Target: Path.Combine(destination, Path.GetRelativePath(HistoryDirectory, file)));

        var copies = new List<(string Source, string Target)>();
        foreach (var (source, target) in candidates)
        {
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

        // The archive remains usable from its old folder even if a copy or a preference write fails.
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

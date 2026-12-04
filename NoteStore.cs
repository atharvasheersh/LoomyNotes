using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ProductivitySidebar;

internal sealed record StickyNote(string Title, string Details, DateTimeOffset? CompletedAt);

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

    public string HistoryDirectory { get; } = Path.Combine(dataDirectory, "history");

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

        Directory.CreateDirectory(directory);
        string temporaryFile = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporaryFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, day, JsonOptions);
                output.Flush(flushToDisk: true);
            }

            File.Move(temporaryFile, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
            {
                try { File.Delete(temporaryFile); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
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

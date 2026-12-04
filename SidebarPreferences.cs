using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;

namespace ProductivitySidebar;

internal sealed record SidebarPreferences(
    string Appearance = "Modern",
    string? SaveFolder = null,
    string Typeface = "Sans serif",
    int FontSize = 14,
    bool SpellCheck = true,
    string SpellLanguage = "en-US",
    string? ProfilePicture = null,
    bool EnterSaves = true,
    string ProfileName = "")
{
    public const int MaxProfileNameLength = 64;
}

internal sealed record TypefaceChoice(string Name, string Family);
internal sealed record LanguageChoice(string Name, string Code);

internal sealed class PreferencesStore(string dataDirectory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _file = Path.Combine(dataDirectory, "settings.json");

    public static readonly TypefaceChoice[] Typefaces =
    [
        new("Sans serif", "Segoe UI Variable Text, Segoe UI"),
        new("Helvetica", "Helvetica, Arial"),
        new("Arial", "Arial"),
        new("Times New Roman", "Times New Roman"),
        new("Georgia", "Georgia"),
        new("Consolas", "Consolas")
    ];

    public static readonly LanguageChoice[] Languages =
    [
        new("English (US)", "en-US"), new("English (UK)", "en-GB")
    ];

    public static readonly int[] Sizes = [12, 14, 16, 18, 20, 22];

    public SidebarPreferences Load()
    {
        try
        {
            using var input = File.OpenRead(_file);
            var saved = JsonSerializer.Deserialize<SidebarPreferences>(input, JsonOptions) ?? new();
            string profileName = saved.ProfileName?.ReplaceLineEndings(" ").Trim() ?? "";
            return saved with
            {
                Appearance = saved.Appearance == "Classic" ? "Classic" : "Modern",
                SaveFolder = saved.SaveFolder is { } folder && Path.IsPathFullyQualified(folder) ? folder : null,
                Typeface = Typefaces.Any(choice => choice.Name == saved.Typeface) ? saved.Typeface : "Sans serif",
                FontSize = Sizes.Contains(saved.FontSize) ? saved.FontSize : 14,
                SpellLanguage = Languages.Any(choice => choice.Code == saved.SpellLanguage) ? saved.SpellLanguage : "en-US",
                ProfileName = profileName[..Math.Min(profileName.Length, SidebarPreferences.MaxProfileNameLength)]
            };
        }
        catch (FileNotFoundException) { return new(); }
        catch (DirectoryNotFoundException) { return new(); }
    }

    public void Save(SidebarPreferences value) =>
        LocalFiles.WriteAtomic(_file, output => JsonSerializer.Serialize(output, value, JsonOptions));

    public static FontFamily GetTypeface(string name) =>
        new(Typefaces.First(choice => choice.Name == name).Family);
}

internal static class LocalFiles
{
    public static void WriteAtomic(string file, Action<Stream> write, bool overwrite = true)
    {
        string directory = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(directory);
        string temporaryFile = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporaryFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(output);
                output.Flush(flushToDisk: true);
            }

            File.Move(temporaryFile, file, overwrite);
        }
        finally
        {
            try { File.Delete(temporaryFile); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ProductivitySidebar;

public partial class MainWindow
{
    private readonly PreferencesStore _settingsStore;
    private SidebarPreferences _preferences = new();
    private bool _settingsOpen;
    private bool _updatingSettings = true;
    private bool IsClassic => _preferences.Appearance == "Classic";

    private void InitializePreferences()
    {
        AppearanceChoice.ItemsSource = new[] { "Modern", "Classic" };
        TypefaceChoiceBox.ItemsSource = PreferencesStore.Typefaces;
        FontSizeChoice.ItemsSource = PreferencesStore.Sizes;
        SpellLanguageChoice.ItemsSource = PreferencesStore.Languages;

        try
        {
            var saved = _settingsStore.Load();
            _store.UseHistoryDirectory(saved.SaveFolder);
            _preferences = saved;
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException)
        {
            SetSettingsStatus("The saved settings could not be read. Using defaults.");
        }

        ApplyPreferences();
    }

    private void ApplyPreferences()
    {
        _updatingSettings = true;
        try
        {
            AppearanceChoice.SelectedItem = _preferences.Appearance;
            TypefaceChoiceBox.SelectedValue = _preferences.Typeface;
            FontSizeChoice.SelectedItem = _preferences.FontSize;
            SpellCheckChoice.IsChecked = _preferences.SpellCheck;
            SpellLanguageChoice.SelectedValue = _preferences.SpellLanguage;
            SpellLanguageChoice.IsEnabled = _preferences.SpellCheck;
            SaveLocationText.Text = _store.HistoryDirectory;
        }
        finally
        {
            _updatingSettings = false;
        }

        Resources["NoteTypeface"] = PreferencesStore.GetTypeface(_preferences.Typeface);
        Resources["NoteFontSize"] = (double)_preferences.FontSize;
        foreach (var field in new[] { TitleField, DetailsField })
        {
            field.Language = XmlLanguage.GetLanguage(_preferences.SpellLanguage);
            SpellCheck.SetIsEnabled(field, _preferences.SpellCheck);
        }

        Resources["ActiveShell"] = FindResource(IsClassic ? "ClassicShell" : "ModernShell");
        Resources["ActiveOverviewIcon"] = TryFindResource(IsClassic ? "ClassicNoteIcon" : "NoteAppIcon");
        Resources["ActiveIconGlass"] = FindResource(IsClassic ? "ClassicIconGlass" : "IconGlass");
        Resources["ActiveIconGlyph"] = FindResource(IsClassic ? "ClassicIconGlyph" : "IconGlyph");
        Resources["ActivePriorityGlass"] = FindResource(IsClassic ? "ClassicPriorityIconGlass" : "PriorityIconGlass");
        Resources["ActivePriorityGlyph"] = FindResource(IsClassic ? "ClassicPriorityGlyph" : "ModernPriorityGlyph");
        DockSurface.Width = IsClassic ? double.NaN : RailWidth;
        DockSurface.HorizontalAlignment = IsClassic ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        DockSurface.CornerRadius = new CornerRadius(IsClassic ? 0 : RailWidth / 2.0);
        foreach (var slot in _slots)
            slot.UseClassicAppearance(IsClassic);

        RenderProfilePicture();
        UpdatePanelVisibility();
    }

    private bool SavePreferences(SidebarPreferences value)
    {
        try
        {
            _settingsStore.Save(value);
            _preferences = value;
            SetSettingsStatus(null);
            ApplyPreferences();
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetSettingsStatus("Settings could not be saved. Your previous preferences are still in use.");
            ApplyPreferences();
            return false;
        }
    }

    private void PreferenceChanged(object sender, RoutedEventArgs e)
    {
        if (_updatingSettings || AppearanceChoice.SelectedItem is not string appearance ||
            TypefaceChoiceBox.SelectedValue is not string typeface || FontSizeChoice.SelectedItem is not int size ||
            SpellLanguageChoice.SelectedValue is not string language)
            return;

        bool appearanceChanged = _preferences.Appearance != appearance;
        var next = _preferences with
        {
            Appearance = appearance, Typeface = typeface, FontSize = size,
            SpellCheck = SpellCheckChoice.IsChecked == true, SpellLanguage = language
        };
        if (next == _preferences || !SavePreferences(next))
            return;

        if (appearanceChanged)
        {
            UpdateDockBounds();
            UpdateDockWidth(animate: false);
        }
    }

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        if (_settingsOpen)
            CloseSettings();
        else
            OpenSettings();
    }

    public void OpenSettings()
    {
        ShowSidebar();
        _helpOpen = false;
        _settingsOpen = true;
        UpdatePanelVisibility();
        UpdateDockWidth();
        SettingsPanel.ScrollToTop();
        if (DockContent.IsVisible)
            FocusSettings();
    }

    private void FocusSettings()
    {
        if (_settingsOpen)
            SettingsDoneButton.Focus();
    }

    private void CloseSettings()
    {
        _settingsOpen = false;
        UpdatePanelVisibility();
        UpdateDockWidth();
        if (_editingSlot.HasValue)
            TitleField.Focus();
        else
            SettingsButton.Focus();
    }

    private void ChooseFolderClick(object sender, RoutedEventArgs e)
    {
        using var picker = new Forms.FolderBrowserDialog
        {
            Description = "Choose where daily notes and history are saved",
            UseDescriptionForTitle = true,
            SelectedPath = _store.HistoryDirectory
        };
        if (picker.ShowDialog() == Forms.DialogResult.OK)
            ChangeSaveFolder(picker.SelectedPath);
    }

    private void DefaultFolderClick(object sender, RoutedEventArgs e) => ChangeSaveFolder(null);

    private void ChangeSaveFolder(string? folder)
    {
        if (_editingSlot.HasValue)
        {
            SetSettingsStatus("Save or cancel the open note before changing folders.");
            return;
        }

        try
        {
            string destination = _store.ResolveHistoryDirectory(folder);
            if (string.Equals(destination, _store.HistoryDirectory, StringComparison.OrdinalIgnoreCase))
                return;

            _store.CopyHistoryTo(destination);
            var destinationStore = new NoteStore(_store.DataDirectory);
            destinationStore.UseHistoryDirectory(destination);
            var day = destinationStore.Load(_today());
            if (!SavePreferences(_preferences with { SaveFolder = folder is null ? null : destination }))
                return;

            _store.UseHistoryDirectory(destination);
            SaveLocationText.Text = _store.HistoryDirectory;
            RenderDay(day);
            Board.IsEnabled = true;
            SetSettingsStatus("Notes will now save here. Existing history was copied.");
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException)
        {
            SetSettingsStatus(error is HistoryConflictException
                ? error.Message
                : "Could not use that folder. Your previous save location is still in use.");
        }
    }

    private void ChooseProfileClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Choose a profile picture",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files|*.*"
        };
        if (picker.ShowDialog(this) != true)
            return;

        try
        {
            using var input = File.OpenRead(picker.FileName);
            if (!SaveProfilePicture(input) && !_settingsOpen)
                OpenSettings();
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException or FormatException or NotSupportedException)
        {
            if (!_settingsOpen)
                OpenSettings();
            SetSettingsStatus("Could not open that picture. Choose another image file.");
        }
    }

    private void RemoveProfileClick(object sender, RoutedEventArgs e) =>
        SavePreferences(_preferences with { ProfilePicture = null });

    private bool SaveProfilePicture(Stream input) =>
        SavePreferences(_preferences with { ProfilePicture = EncodeProfilePicture(input) });

    private static string EncodeProfilePicture(Stream input)
    {
        var frame = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        bool isWide = frame.PixelWidth >= frame.PixelHeight;
        input.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = input;
        if (isWide)
            image.DecodePixelWidth = Math.Min(256, frame.PixelWidth);
        else
            image.DecodePixelHeight = Math.Min(256, frame.PixelHeight);
        image.EndInit();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = new MemoryStream();
        encoder.Save(output);
        return Convert.ToBase64String(output.ToArray());
    }

    private void RenderProfilePicture()
    {
        ProfilePhoto.Fill = null;
        if (_preferences.ProfilePicture is { Length: > 0 and <= 1500000 } encoded)
        {
            try
            {
                using var input = new MemoryStream(Convert.FromBase64String(encoded));
                var image = BitmapFrame.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                ProfilePhoto.Fill = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception error) when (error is FormatException or IOException or NotSupportedException or ArgumentException) { }
        }

        ProfilePhoto.Visibility = ProfilePhoto.Fill is null ? Visibility.Collapsed : Visibility.Visible;
        ProfileGlyph.Visibility = ProfilePhoto.Fill is null ? Visibility.Visible : Visibility.Collapsed;
        RemoveProfileButton.IsEnabled = _preferences.ProfilePicture is not null;
    }

    private void SetSettingsStatus(string? text)
    {
        SettingsStatus.Text = text ?? "";
        SettingsStatus.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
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
            _preferences = _settingsStore.Load();
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException)
        {
            SetSettingsStatus("The saved settings could not be read. Using defaults.");
        }

        try
        {
            _store.OpenHistoryDirectory(_preferences.SaveFolder);
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException)
        {
            SetSettingsStatus("The notes folder could not be switched. Your previous save location is still in use.");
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
            EnterSavesChoice.IsChecked = _preferences.EnterSaves;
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
        Resources["ActivePanelGlass"] = FindResource(IsClassic ? "DetailGlass" : "ModernDetailGlass");
        Resources["ActivePanelOutline"] = IsClassic ? PanelBrush(181, 255) : FindResource("GlassOutline");
        Resources["ActivePopoutBlur"] = !IsClassic;
        Resources["ActivePanelForeground"] = PanelBrush(255, IsClassic ? (byte)32 : (byte)242);
        Resources["ActivePanelMuted"] = PanelBrush(255, IsClassic ? (byte)73 : (byte)200);
        Resources["ActivePanelHeading"] = PanelBrush(255, IsClassic ? (byte)39 : (byte)243);
        Resources["ActivePanelButton"] = IsClassic ? PanelBrush(216, 255) : PanelBrush(102, 88);
        Resources["ActivePanelField"] = IsClassic ? PanelBrush(203, 255) : PanelBrush(131, 16);
        Resources["ActivePanelStroke"] = IsClassic ? PanelBrush(100, 128) : PanelBrush(123, 165);
        Resources["ActivePanelFocus"] = PanelBrush(255, IsClassic ? (byte)78 : (byte)232);
        Resources["ActivePickerSelected"] = PanelBrush(59, IsClassic ? (byte)0 : (byte)255);
        Resources["ActivePickerHover"] = PanelBrush(88, IsClassic ? (byte)0 : (byte)255);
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

    private static SolidColorBrush PanelBrush(byte alpha, byte shade)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, shade, shade, shade));
        brush.Freeze();
        return brush;
    }

    private bool SavePreferences(SidebarPreferences value)
    {
        try
        {
            _settingsStore.Save(value);
            _preferences = value;
            SetPreferenceStatus(null);
            ApplyPreferences();
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetPreferenceStatus("Changes could not be saved. Your previous preferences are still in use.");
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
            SpellCheck = SpellCheckChoice.IsChecked == true, SpellLanguage = language,
            EnterSaves = EnterSavesChoice.IsChecked == true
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
        _profileOpen = false;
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

    private void SetPreferenceStatus(string? text)
    {
        if (_profileOpen)
            SetProfileStatus(text);
        else
            SetSettingsStatus(text);
    }

    private void SetSettingsStatus(string? text)
    {
        SettingsStatus.Text = text ?? "";
        SettingsStatus.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }
}

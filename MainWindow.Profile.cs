using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace ProductivitySidebar;

public partial class MainWindow
{
    private bool _profileOpen;
    private string? _profilePictureDraft;

    private void ProfileClick(object sender, RoutedEventArgs e)
    {
        if (_profileOpen)
        {
            CloseProfile();
            return;
        }

        _helpOpen = false;
        _settingsOpen = false;
        _profileOpen = true;
        ProfileNameField.Text = _preferences.ProfileName;
        _profilePictureDraft = _preferences.ProfilePicture;
        RenderProfilePreview();
        SetProfileStatus(null);
        UpdatePanelVisibility();
        UpdateDockWidth();
        ProfilePanel.ScrollToTop();
        if (DockContent.IsVisible)
            FocusProfile();
    }

    private void FocusProfile()
    {
        if (_profileOpen)
            ProfileNameField.Focus();
    }

    private void CloseProfile()
    {
        _profileOpen = false;
        _profilePictureDraft = null;
        UpdatePanelVisibility();
        UpdateDockWidth();
        if (_editingSlot.HasValue)
            TitleField.Focus();
        else
            ProfileButton.Focus();
    }

    private void SaveProfileClick(object sender, RoutedEventArgs e) => SaveProfile();

    private void SaveProfile()
    {
        var next = _preferences with
        {
            ProfileName = ProfileNameField.Text.ReplaceLineEndings(" ").Trim(),
            ProfilePicture = _profilePictureDraft
        };
        if (next == _preferences || SavePreferences(next))
            CloseProfile();
    }

    private void CancelProfileClick(object sender, RoutedEventArgs e) => CloseProfile();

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
            SetProfilePictureDraft(input);
        }
        catch (Exception error) when (IsStorageError(error) || error is ArgumentException or FormatException or NotSupportedException)
        {
            SetProfileStatus("Could not open that picture. Choose another image file.");
        }
    }

    private void SetProfilePictureDraft(Stream input)
    {
        _profilePictureDraft = EncodeProfilePicture(input);
        RenderProfilePreview();
        SetProfileStatus(null);
    }

    private void RemoveProfileClick(object sender, RoutedEventArgs e)
    {
        _profilePictureDraft = null;
        RenderProfilePreview();
        SetProfileStatus(null);
    }

    private void RenderProfilePicture()
    {
        ProfilePhoto.Fill = CreateProfileBrush(_preferences.ProfilePicture);
        ProfilePhoto.Visibility = ProfilePhoto.Fill is null ? Visibility.Collapsed : Visibility.Visible;
        ProfileGlyph.Visibility = ProfilePhoto.Fill is null ? Visibility.Visible : Visibility.Collapsed;
        ProfileButton.ToolTip = string.IsNullOrEmpty(_preferences.ProfileName) ? "Profile" : _preferences.ProfileName;
    }

    private void RenderProfilePreview()
    {
        ProfilePreviewPhoto.Fill = CreateProfileBrush(_profilePictureDraft);
        ProfilePreviewPhoto.Visibility = ProfilePreviewPhoto.Fill is null ? Visibility.Collapsed : Visibility.Visible;
        ProfilePreviewGlyph.Visibility = ProfilePreviewPhoto.Fill is null ? Visibility.Visible : Visibility.Collapsed;
        RemoveProfileButton.IsEnabled = _profilePictureDraft is not null;
    }

    private void SetProfileStatus(string? text)
    {
        ProfileStatus.Text = text ?? "";
        ProfileStatus.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static ImageBrush? CreateProfileBrush(string? encoded)
    {
        if (encoded is not { Length: > 0 and <= 1500000 })
            return null;

        try
        {
            using var input = new MemoryStream(Convert.FromBase64String(encoded));
            var image = BitmapFrame.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        }
        catch (Exception error) when (error is FormatException or IOException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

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
}

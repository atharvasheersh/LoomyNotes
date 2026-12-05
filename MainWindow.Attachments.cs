using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace ProductivitySidebar;

public partial class MainWindow
{
    private byte[]? _editorImage;
    private bool DrawingOpen => DrawingPanel.Visibility == Visibility.Visible;

    private void ShowNoteImage(byte[]? image)
    {
        _editorImage = image;
        ImagePreview.Source = null;
        SetAttachmentStatus(null);
        if (image is null)
        {
            UpdateAttachmentVisibility();
            return;
        }

        SetStatus(null);
        try
        {
            ImagePreview.Source = NoteImage.Preview(image);
        }
        catch (Exception error) when (IsImageError(error))
        {
            SetAttachmentStatus("The attached image could not be previewed.");
        }

        UpdateAttachmentVisibility();
    }

    private void UpdateAttachmentVisibility()
    {
        AttachmentTools.Visibility = DrawingOpen ? Visibility.Collapsed : Visibility.Visible;
        ImageActions.Visibility = !DrawingOpen && _editorImage is not null ? Visibility.Visible : Visibility.Collapsed;
        ImageFrame.Visibility = !DrawingOpen && ImagePreview.Source is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PasteImageClick(object sender, RoutedEventArgs e) => TryPasteNoteImage(buttonClick: true);

    private void AttachImageClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Attach a note image",
            Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"
        };
        if (dialog.ShowDialog(this) == true)
            AttachImageFromFile(dialog.FileName);
    }

    private void AttachImageFromFile(string fileName)
    {
        try
        {
            using var file = File.OpenRead(fileName);
            var source = BitmapFrame.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            ShowNoteImage(NoteImage.Encode(source));
        }
        catch (Exception error) when (IsImageError(error) || error is UnauthorizedAccessException)
        {
            SetAttachmentStatus("This image file could not be attached.");
        }
    }

    private bool TryPasteNoteImage(bool buttonClick = false)
    {
        try
        {
            return PasteNoteImage(Clipboard.GetDataObject(), buttonClick);
        }
        catch (ExternalException error) when (error.ErrorCode == unchecked((int)0x800401D0))
        {
            SetAttachmentStatus("The clipboard is busy. Try pasting again.");
        }
        catch (Exception error) when (IsImageError(error))
        {
            SetAttachmentStatus("The clipboard image could not be attached.");
        }

        return true;
    }

    private bool PasteNoteImage(IDataObject? clipboard, bool buttonClick)
    {
        bool hasPng = clipboard?.GetDataPresent("PNG", autoConvert: false) == true;
        if (!hasPng && clipboard?.GetDataPresent(DataFormats.Bitmap) != true)
        {
            if (buttonClick)
                SetAttachmentStatus("Copy an image first, then paste it here.");
            return false;
        }

        if (DrawingOpen)
        {
            SetAttachmentStatus("Use or cancel the drawing before pasting an image.");
            return true;
        }

        using var png = hasPng ? clipboard!.GetData("PNG", autoConvert: false) as Stream : null;
        BitmapSource? source = png is not null
            ? BitmapFrame.Create(png, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad)
            : clipboard!.GetData(DataFormats.Bitmap) as BitmapSource;
        if (source is null)
            SetAttachmentStatus("The clipboard image could not be read.");
        else
            ShowNoteImage(NoteImage.Encode(source));

        return true;
    }

    private void RemoveImageClick(object sender, RoutedEventArgs e)
    {
        ShowNoteImage(null);
        PasteImageButton.Focus();
    }

    private void ExportImageClick(object sender, RoutedEventArgs e)
    {
        if (_editorImage is not { } data)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "Save note image",
            FileName = "note-image.png",
            DefaultExt = ".png",
            Filter = "PNG image (*.png)|*.png"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            LocalFiles.WriteAtomic(dialog.FileName, output => output.Write(data));
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetAttachmentStatus("The image could not be saved to that location.");
        }
    }

    private void StartDrawingClick(object sender, RoutedEventArgs e)
    {
        DrawingPanel.Visibility = Visibility.Visible;
        UpdateAttachmentVisibility();
        SetAttachmentStatus(_editorImage is null ? null : "Using the drawing will replace the attached image.");
        DrawingBoard.BringIntoView();
        DrawingBoard.Focus();
    }

    private void UseDrawingClick(object sender, RoutedEventArgs e)
    {
        if (DrawingBoard.Strokes.Count == 0 || DrawingBoard.ActualWidth <= 0 || DrawingBoard.ActualHeight <= 0)
        {
            SetAttachmentStatus("Draw something first.");
            return;
        }

        try
        {
            var png = NoteImage.FromDrawing(DrawingBoard.Strokes, DrawingBoard.ActualWidth, DrawingBoard.ActualHeight);
            CloseDrawing();
            ShowNoteImage(png);
        }
        catch (Exception error) when (IsImageError(error))
        {
            SetAttachmentStatus("The drawing could not be attached.");
        }
    }

    private void ClearDrawingClick(object sender, RoutedEventArgs e) => DrawingBoard.Strokes.Clear();

    private void CancelDrawingClick(object sender, RoutedEventArgs e) => CloseDrawing();

    private void CloseDrawing(bool focus = true)
    {
        DrawingBoard.Strokes.Clear();
        EraseDrawingChoice.IsChecked = false;
        DrawingPanel.Visibility = Visibility.Collapsed;
        UpdateAttachmentVisibility();
        SetAttachmentStatus(null);
        if (focus)
            StartDrawingButton.Focus();
    }

    private void SetAttachmentStatus(string? status)
    {
        AttachmentStatus.Text = status ?? "";
        AttachmentStatus.Visibility = status is null ? Visibility.Collapsed : Visibility.Visible;
        if (status is not null && Editor.IsVisible)
            AttachmentStatus.BringIntoView();
    }

    private static bool IsImageError(Exception error) =>
        error is IOException or InvalidDataException or ArgumentException or FormatException or InvalidOperationException
            or NotSupportedException or ExternalException;
}

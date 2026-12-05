using System;
using System.Buffers.Binary;
using System.IO;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ProductivitySidebar;

internal static class NoteImage
{
    private const int MaxDimension = 1920;
    private const int MaxBytes = 16 * 1024 * 1024;

    public static bool IsPng(byte[] data)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        return data.Length is >= 33 and <= MaxBytes && data.AsSpan(0, 8).SequenceEqual(signature)
            && data.AsSpan(12, 4).SequenceEqual("IHDR"u8)
            && BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4)) is > 0 and <= MaxDimension
            && BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20, 4)) is > 0 and <= MaxDimension;
    }

    public static byte[] Encode(BitmapSource image)
    {
        double scale = (double)MaxDimension / Math.Max(image.PixelWidth, image.PixelHeight);
        if (scale < 1)
            image = new TransformedBitmap(image, new ScaleTransform(scale, scale));

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        var data = stream.ToArray();
        if (!IsPng(data))
            throw new InvalidDataException("The note image could not be stored as a PNG.");

        return data;
    }

    public static BitmapSource Preview(byte[] data)
    {
        using var stream = new MemoryStream(data);
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = stream;
        image.DecodePixelWidth = Math.Min(640, (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4)));
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        return image;
    }

    public static byte[] FromDrawing(StrokeCollection strokes, double width, double height)
    {
        var drawing = new DrawingVisual();
        var bounds = new Rect(0, 0, width, height);
        using (var context = drawing.RenderOpen())
        {
            context.PushClip(new RectangleGeometry(bounds));
            context.DrawRectangle(Brushes.White, null, bounds);
            strokes.Draw(context);
            context.Pop();
        }

        const int density = 2;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * density), (int)Math.Ceiling(height * density),
            96 * density, 96 * density, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        return Encode(bitmap);
    }
}

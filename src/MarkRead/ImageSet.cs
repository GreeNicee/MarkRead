using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MarkRead.Core;
using SkiaSharp;

namespace MarkRead;

// One cache per open document. No URL, file path or image is written to disk.
internal sealed class ImageSet(Document doc, RemoteContent remote, bool online) : IDisposable
{
    readonly Dictionary<string, Task<Bitmap>> _images = new(StringComparer.Ordinal);
    readonly SemaphoreSlim _slots = new(3);
    readonly CancellationTokenSource _stop = new();
    long _decodedPixels;

    public Control Create(string source, string alt, Palette palette)
    {
        var note = palette.Label(string.IsNullOrWhiteSpace(alt) ? "Изображение" : alt, 14, palette.Muted);
        note.TextWrapping = TextWrapping.Wrap;
        var box = new Border
        {
            Background = palette.Panel, CornerRadius = new(8), Padding = new(14),
            Child = note, ClipToBounds = true, Margin = new(0, 5, 0, 14)
        };
        ToolTip.SetTip(box, alt);
        FillAsync(box, note, source);
        return box;
    }

    async void FillAsync(Border box, TextBlock note, string source)
    {
        try
        {
            if (!_images.TryGetValue(source, out var task))
            {
                if (_images.Count >= 64) throw new InvalidDataException();
                task = LoadAsync(source, _stop.Token);
                _images[source] = task;
            }
            var bitmap = await task;
            if (_stop.IsCancellationRequested) return;
            box.Child = new Image
            {
                Source = bitmap, Stretch = Stretch.Uniform, StretchDirection = Avalonia.Media.StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Center, MaxHeight = 1200
            };
            box.Background = Brushes.Transparent;
            box.Padding = new(0);
        }
        catch (Exception) when (_stop.IsCancellationRequested) { }
        catch (Exception)
        {
            note.Text += !online && Uri.TryCreate(source, UriKind.Absolute, out _)
                ? "  ·  Сеть отключена" : "  ·  Не удалось показать изображение";
        }
    }

    async Task<Bitmap> LoadAsync(string source, CancellationToken token)
    {
        await _slots.WaitAsync(token);
        try
        {
            byte[] data;
            if (Uri.TryCreate(source, UriKind.Absolute, out var url))
            {
                if (!online || !WebPolicy.Permitted(url)) throw new InvalidDataException();
                data = await remote.ImageAsync(url, token);
            }
            else
            {
                var file = doc.ResolveLocal(source, true) ?? throw new InvalidDataException();
                data = await Document.ReadBytesAsync(file, Document.MaxImageBytes, token);
            }

            return await Task.Run(() =>
            {
                using var codec = SKCodec.Create(new MemoryStream(data)) ?? throw new InvalidDataException();
                if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg
                    or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Gif)) throw new InvalidDataException();
                var info = codec.Info;
                long pixels = (long)info.Width * info.Height;
                if (pixels is < 1 or > 16_000_000 || info.Width > 16000 || info.Height > 16000)
                    throw new InvalidDataException();
                if (Interlocked.Add(ref _decodedPixels, pixels) > 32_000_000)
                {
                    Interlocked.Add(ref _decodedPixels, -pixels);
                    throw new InvalidDataException();
                }
                token.ThrowIfCancellationRequested();
                using var stream = new MemoryStream(data);
                return info.Width > 2000 ? Bitmap.DecodeToWidth(stream, 2000) : new Bitmap(stream);
            }, token);
        }
        finally { _slots.Release(); }
    }

    public void Dispose()
    {
        _stop.Cancel();
        foreach (var task in _images.Values) DisposeWhenReady(task);
        _images.Clear();
        _stop.Dispose();
    }

    static async void DisposeWhenReady(Task<Bitmap> task)
    {
        try { (await task).Dispose(); }
        catch (Exception) { /* Load failures are already shown in the document. */ }
    }
}

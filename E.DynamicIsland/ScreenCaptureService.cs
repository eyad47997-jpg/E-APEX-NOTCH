using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace E.DynamicIsland;

public sealed class ScreenCaptureService : IDisposable
{
    private CancellationTokenSource? _cancel;
    private Task? _recordingTask;
    private string? _recordingPath;
    public event Action<string, Exception?>? RecordingEnded;
    public bool IsRecording => _recordingTask is { IsCompleted: false };
    private static string CaptureFolder
    {
        get
        {
            var root = Environment.GetEnvironmentVariable("E_DYNAMIC_ISLAND_DATA_DIR") is { Length: > 0 }
                ? DataStore.Root
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "E Dynamic Island AI");
            var folder = Path.Combine(root, "Captures"); Directory.CreateDirectory(folder); return folder;
        }
    }
    private static string NewPath(string extension) => Path.Combine(CaptureFolder, $"E-Apex-{DateTime.Now:yyyyMMdd-HHmmss-fff}.{extension}");
    private static Bitmap Capture()
    {
        var bounds = SystemInformation.VirtualScreen;
        if (bounds.Width < 2 || bounds.Height < 2) throw new InvalidOperationException("No screen is available to capture.");
        var image = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(image);
        graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
        return image;
    }
    public Task<string> ScreenshotAsync() => Task.Run(() =>
    {
        var path = NewPath("png");
        using var frame = Capture();
        frame.Save(path, ImageFormat.Png);
        return path;
    });
    public string StartRecording()
    {
        if (IsRecording) throw new InvalidOperationException("Recording is already active.");
        var bounds = SystemInformation.VirtualScreen;
        if (bounds.Width < 2 || bounds.Height < 2) throw new InvalidOperationException("No screen is available to capture.");
        var scale = Math.Min(1d, 1280d / bounds.Width);
        var width = Math.Max(2, (int)(bounds.Width * scale) & ~1);
        var height = Math.Max(2, (int)(bounds.Height * scale) & ~1);
        var path = NewPath("avi");
        _recordingPath = path;
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        _recordingTask = Task.Run(async () =>
        {
            Exception? failure = null;
            try
            {
                using var writer = new MjpegAviWriter(path, width, height);
                using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(125));
                var started = DateTime.UtcNow;
                do
                {
                    using var full = Capture();
                    using var scaled = new Bitmap(width, height, PixelFormat.Format24bppRgb);
                    using (var graphics = Graphics.FromImage(scaled))
                    {
                        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                        graphics.DrawImage(full, 0, 0, width, height);
                    }
                    writer.WriteFrame(scaled);
                    if (DateTime.UtcNow - started >= TimeSpan.FromMinutes(30) || writer.Length >= 1_500_000_000) break;
                } while (await timer.WaitForNextTickAsync(token));
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { failure = ex; }
            finally { RecordingEnded?.Invoke(path, failure); }
        });
        return path;
    }
    public async Task StopRecordingAsync()
    {
        if (_recordingTask is null) return;
        _cancel?.Cancel();
        await _recordingTask;
        _cancel?.Dispose(); _cancel = null; _recordingTask = null; _recordingPath = null;
    }
    public void Dispose() { _cancel?.Cancel(); _cancel?.Dispose(); }
}

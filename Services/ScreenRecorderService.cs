using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using ScreenCapture.Helpers;
using ScreenCapture.Models;

namespace ScreenCapture.Services;

public class ScreenRecorderService : IDisposable
{
    private readonly AppSettings _settings;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _recordingTask;
    private RecordingState _state = RecordingState.Idle;
    private string? _currentOutputPath;
    private Process? _ffmpegProcess;
    private readonly object _lockObject = new();
    private bool _isPaused;

    public event EventHandler<RecordingState>? StateChanged;
    public event EventHandler<TimeSpan>? RecordingTimeUpdated;
    public event EventHandler<string>? RecordingCompleted;
    public event EventHandler<string>? RecordingError;

    public RecordingState State => _state;
    public bool IsRecording => _state == RecordingState.Recording;
    public bool IsPaused => _state == RecordingState.Paused;
    public bool IsFFmpegAvailable => !string.IsNullOrEmpty(FindFFmpeg());

    public ScreenRecorderService(AppSettings settings)
    {
        _settings = settings;
    }

    public Task StartRecordingAsync(Rectangle? region = null, IntPtr? windowHandle = null)
    {
        if (_state != RecordingState.Idle)
            return Task.CompletedTask;

        var captureRegion = region ?? WindowHelper.GetVirtualScreenBounds();
        if (windowHandle.HasValue && windowHandle.Value != IntPtr.Zero)
        {
            captureRegion = WindowHelper.GetWindowBounds(windowHandle.Value);
        }

        if (!Directory.Exists(_settings.VideoSavePath))
        {
            Directory.CreateDirectory(_settings.VideoSavePath);
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var extension = _settings.VideoFormat.ToLower();
        if (extension == "gif")
            extension = ".gif";
        else if (extension == "mkv")
            extension = ".mkv";
        else if (extension == "avi")
            extension = ".avi";
        else
            extension = ".mp4";

        _currentOutputPath = Path.Combine(_settings.VideoSavePath, $"Recording_{timestamp}{extension}");

        _cancellationTokenSource = new CancellationTokenSource();
        _isPaused = false;

        SetState(RecordingState.Recording);

        _recordingTask = Task.Run(() => RecordingLoop(captureRegion, _cancellationTokenSource.Token));
        return Task.CompletedTask;
    }

    private void RecordingLoop(Rectangle captureRegion, CancellationToken cancellationToken)
    {
        var ffmpegPath = FindFFmpeg();
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            RecordingError?.Invoke(this, "FFmpeg not found. Please install FFmpeg and add it to PATH.");
            SetState(RecordingState.Idle);
            return;
        }

        var width = captureRegion.Width % 2 == 0 ? captureRegion.Width : captureRegion.Width - 1;
        var height = captureRegion.Height % 2 == 0 ? captureRegion.Height : captureRegion.Height - 1;

        // Determine CRF based on Quality setting
        int crf = 23; // Medium
        if (_settings.VideoQuality == "High") crf = 18;
        else if (_settings.VideoQuality == "Low") crf = 28;

        string outputArgs;
        if (_settings.VideoFormat == "GIF")
        {
            // GIF specific encoding
            outputArgs = $"-vf \"fps={_settings.VideoFrameRate},split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse\" -loop 0 \"{_currentOutputPath}\"";
        }
        else
        {
            // Standard video encoding (MP4, MKV, AVI)
            outputArgs = $"-c:v libx264 -preset ultrafast -crf {crf} -pix_fmt yuv420p -movflags +faststart \"{_currentOutputPath}\"";
        }

        var ffmpegArgs = $"-f rawvideo -pix_fmt bgra -s {width}x{height} -r {_settings.VideoFrameRate} -i - {outputArgs}";

        var startInfo = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = ffmpegArgs,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        try
        {
            _ffmpegProcess = Process.Start(startInfo);
            if (_ffmpegProcess == null)
            {
                RecordingError?.Invoke(this, "Failed to start FFmpeg process.");
                SetState(RecordingState.Idle);
                return;
            }

            var startTime = DateTime.Now;
            var frameInterval = TimeSpan.FromMilliseconds(1000.0 / _settings.VideoFrameRate);
            var nextFrameTime = DateTime.Now;

            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);

            var stream = _ffmpegProcess.StandardInput.BaseStream;

            while (!cancellationToken.IsCancellationRequested)
            {
                if (_isPaused)
                {
                    Thread.Sleep(100);
                    continue;
                }

                var now = DateTime.Now;
                if (now < nextFrameTime)
                {
                    var sleepTime = (nextFrameTime - now).TotalMilliseconds;
                    if (sleepTime > 0)
                        Thread.Sleep((int)sleepTime);
                }
                nextFrameTime = DateTime.Now + frameInterval;

                try
                {
                    graphics.CopyFromScreen(captureRegion.Left, captureRegion.Top, 0, 0,
                        new Size(width, height), CopyPixelOperation.SourceCopy);

                    if (_settings.IncludeCursor)
                    {
                        DrawCursor(graphics, new Rectangle(captureRegion.Left, captureRegion.Top, width, height));
                    }

                    var bitmapData = bitmap.LockBits(
                        new Rectangle(0, 0, width, height),
                        ImageLockMode.ReadOnly,
                        PixelFormat.Format32bppArgb);

                    var bufferSize = bitmapData.Stride * height;
                    var buffer = new byte[bufferSize];
                    Marshal.Copy(bitmapData.Scan0, buffer, 0, bufferSize);
                    bitmap.UnlockBits(bitmapData);

                    stream.Write(buffer, 0, buffer.Length);

                    var elapsed = DateTime.Now - startTime;
                    RecordingTimeUpdated?.Invoke(this, elapsed);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Frame capture error: {ex.Message}");
                }
            }

            stream.Close();
            _ffmpegProcess.WaitForExit(5000);
        }
        catch (Exception ex)
        {
            RecordingError?.Invoke(this, $"Recording error: {ex.Message}");
        }
        finally
        {
            _ffmpegProcess?.Dispose();
            _ffmpegProcess = null;
            SetState(RecordingState.Idle);

            if (_currentOutputPath != null && File.Exists(_currentOutputPath))
            {
                RecordingCompleted?.Invoke(this, _currentOutputPath);
            }
        }
    }

    private void DrawCursor(Graphics graphics, Rectangle captureRegion)
    {
        var cursorInfo = new NativeMethods.CURSORINFO();
        cursorInfo.cbSize = Marshal.SizeOf(cursorInfo);

        if (NativeMethods.GetCursorInfo(out cursorInfo) && cursorInfo.flags == NativeMethods.CURSOR_SHOWING)
        {
            var hIcon = NativeMethods.CopyIcon(cursorInfo.hCursor);
            if (hIcon != IntPtr.Zero)
            {
                try
                {
                    if (NativeMethods.GetIconInfo(hIcon, out var iconInfo))
                    {
                        var cursorX = cursorInfo.ptScreenPos.X - captureRegion.Left - iconInfo.xHotspot;
                        var cursorY = cursorInfo.ptScreenPos.Y - captureRegion.Top - iconInfo.yHotspot;

                        using var cursorIcon = Icon.FromHandle(hIcon);
                        graphics.DrawIcon(cursorIcon, cursorX, cursorY);

                        if (iconInfo.hbmMask != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmMask);
                        if (iconInfo.hbmColor != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmColor);
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }

    public void PauseRecording()
    {
        if (_state == RecordingState.Recording)
        {
            _isPaused = true;
            SetState(RecordingState.Paused);
        }
    }

    public void ResumeRecording()
    {
        if (_state == RecordingState.Paused)
        {
            _isPaused = false;
            SetState(RecordingState.Recording);
        }
    }

    public async Task StopRecordingAsync()
    {
        if (_state == RecordingState.Idle)
            return;

        _cancellationTokenSource?.Cancel();

        if (_recordingTask != null)
        {
            await _recordingTask;
        }

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;
    }

    private void SetState(RecordingState newState)
    {
        _state = newState;
        StateChanged?.Invoke(this, newState);
    }

    private string? FindFFmpeg()
    {
        var ffmpegName = "ffmpeg.exe";
        
        // 1. Check bundled ffmpeg in application directory (ffmpeg/bin/ffmpeg.exe)
        var bundledPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg", "bin", ffmpegName);
        if (File.Exists(bundledPath))
            return bundledPath;

        // 2. Check application directory root (backward compatibility)
        var localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ffmpegName);
        if (File.Exists(localPath))
            return localPath;

        // 3. Check PATH environment variable
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var path in pathEnv.Split(';'))
            {
                try 
                {
                    var fullPath = Path.Combine(path.Trim(), ffmpegName);
                    if (File.Exists(fullPath))
                        return fullPath;
                }
                catch { continue; }
            }
        }

        return null;
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _ffmpegProcess?.Dispose();
    }
}

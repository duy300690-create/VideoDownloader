using VideoDownloader.Web.Models;
using YoutubeDLSharp;

namespace VideoDownloader.Web.Services;

public sealed class ToolManagerService
{
    private readonly string _toolsDir;
    private readonly SemaphoreSlim _installLock = new(1, 1);
    private readonly ILogger<ToolManagerService> _logger;
    private volatile bool _isInstalling;

    public ToolManagerService(IWebHostEnvironment env, ILogger<ToolManagerService> logger)
    {
        _toolsDir = Path.Combine(env.ContentRootPath, "tools");
        _logger = logger;
        Directory.CreateDirectory(_toolsDir);
    }

    public string? ResolveYtDlpPath()
    {
        var localExe = Path.Combine(_toolsDir, OperatingSystem.IsWindows() ? "yt-dlp.exe" : "yt-dlp");
        if (File.Exists(localExe))
            return localExe;

        return FindInPath(OperatingSystem.IsWindows() ? "yt-dlp.exe" : "yt-dlp");
    }

    public string? ResolveFfmpegPath()
    {
        var localExe = Path.Combine(_toolsDir, OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        if (File.Exists(localExe))
            return localExe;

        return FindInPath(OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
    }

    public ToolsStatusResponse GetStatus()
    {
        var ytDlp = ResolveYtDlpPath();
        var ffmpeg = ResolveFfmpegPath();
        var ytReady = ytDlp is not null;
        var ffReady = ffmpeg is not null;

        string message;
        if (_isInstalling)
        {
            message = "Đang tải yt-dlp và FFmpeg...";
        }
        else if (ytReady && ffReady)
        {
            message = "yt-dlp và FFmpeg đã sẵn sàng.";
        }
        else
        {
            message = "Chưa có yt-dlp hoặc FFmpeg. Hệ thống sẽ tự động tải khi cần hoặc nhấn nút Cài đặt.";
        }

        return new ToolsStatusResponse(ytReady, ffReady, ytDlp, ffmpeg, _isInstalling, message);
    }

    public async Task<(string YtDlpPath, string FfmpegPath)> EnsureToolsAsync(CancellationToken ct = default)
    {
        var ytDlp = ResolveYtDlpPath();
        var ffmpeg = ResolveFfmpegPath();

        if (ytDlp is not null && ffmpeg is not null)
            return (ytDlp, ffmpeg);

        await _installLock.WaitAsync(ct);
        try
        {
            ytDlp = ResolveYtDlpPath();
            ffmpeg = ResolveFfmpegPath();

            if (ytDlp is not null && ffmpeg is not null)
                return (ytDlp, ffmpeg);

            _isInstalling = true;
            Directory.CreateDirectory(_toolsDir);

            if (ytDlp is null)
            {
                _logger.LogInformation("Downloading yt-dlp to {ToolsDir}...", _toolsDir);
                await Utils.DownloadYtDlp(_toolsDir);
                ytDlp = ResolveYtDlpPath();
            }

            if (ffmpeg is null)
            {
                _logger.LogInformation("Downloading FFmpeg to {ToolsDir}...", _toolsDir);
                await Utils.DownloadFFmpeg(_toolsDir);
                ffmpeg = ResolveFfmpegPath();
            }

            if (ytDlp is null || ffmpeg is null)
                throw new InvalidOperationException("Không thể tải tự động yt-dlp hoặc FFmpeg. Vui lòng kiểm tra kết nối mạng.");

            return (ytDlp, ffmpeg);
        }
        finally
        {
            _isInstalling = false;
            _installLock.Release();
        }
    }

    private static string? FindInPath(string executableName)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
            return null;

        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), executableName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
                // Ignore invalid PATH entries
            }
        }

        return null;
    }
}

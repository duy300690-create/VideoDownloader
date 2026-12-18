using System.Collections.Concurrent;

using Microsoft.Extensions.Options;
using YoutubeDLSharp;
using YoutubeDLSharp.Metadata;
using YoutubeDLSharp.Options;

using VideoDownloader.Web.Models;
using VideoDownloader.Web.Options;

namespace VideoDownloader.Web.Services;

/// <summary>
/// Kết quả thao tác hủy tác vụ tải.
/// </summary>
public enum CancelJobResult
{
    NotFound,
    AlreadyFinished,
    Cancelled
}

/// <summary>
/// Dịch vụ phân tích và tải video chất lượng cao (.mp4) từ mọi nền tảng/website, tối ưu cho video thời lượng dài 1–2 tiếng.
/// </summary>
public sealed class VideoDownloadService : IDisposable
{
    private const string DefaultQualityId = "best";
    private const string Mp3QualityId = "mp3";

    private readonly ToolManagerService _toolManager;
    private readonly DownloadOptions _options;
    private readonly ILogger<VideoDownloadService> _logger;
    private readonly string _contentRootPath;
    private readonly string _downloadsRoot;
    private readonly SemaphoreSlim _concurrencyGate;
    private readonly ConcurrentDictionary<string, DownloadJobStatus> _jobs = new();
    private readonly ConcurrentDictionary<string, string> _jobFiles = new();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _jobCts = new();

    public VideoDownloadService(
        ToolManagerService toolManager,
        IWebHostEnvironment env,
        IOptions<DownloadOptions> options,
        ILogger<VideoDownloadService> logger)
    {
        ArgumentNullException.ThrowIfNull(toolManager);
        ArgumentNullException.ThrowIfNull(env);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _toolManager = toolManager;
        _options = options.Value;
        _logger = logger;
        _contentRootPath = env.ContentRootPath;

        var configuredDir = string.IsNullOrWhiteSpace(_options.DownloadsDirectory)
            ? "downloads"
            : _options.DownloadsDirectory.Trim();
        _downloadsRoot = Path.IsPathRooted(configuredDir)
            ? configuredDir
            : Path.Combine(env.ContentRootPath, configuredDir);
        Directory.CreateDirectory(_downloadsRoot);

        var maxConcurrent = Math.Max(1, _options.MaxConcurrentDownloads);
        _concurrencyGate = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    /// <summary>
    /// Kiểm tra URL hợp lệ và an toàn (giữ tương thích với chữ ký cũ).
    /// </summary>
    public static (bool IsValid, string Platform, string? Error) ValidateUrl(string? rawUrl)
    {
        var result = UrlValidationService.Validate(rawUrl);
        return (result.IsValid, result.Platform, result.Error);
    }

    /// <summary>
    /// Lấy thông tin metadata và danh sách tùy chọn chất lượng của video từ bất kỳ website hợp lệ nào.
    /// </summary>
    public async Task<VideoInfoResponse> GetVideoInfoAsync(string url, CancellationToken ct = default)
    {
        var validation = UrlValidationService.Validate(url);
        if (!validation.IsValid || validation.NormalizedUrl is null)
        {
            throw new ArgumentException(validation.Error);
        }

        var (ytDlpPath, ffmpegPath) = await _toolManager.EnsureToolsAsync(ct);

        var ytdl = new YoutubeDL
        {
            YoutubeDLPath = ytDlpPath,
            FFmpegPath = ffmpegPath
        };

        var fetchOptions = BuildBaseOptions(validation.NormalizedUrl, validation.Platform);
        var result = await ytdl.RunVideoDataFetch(validation.NormalizedUrl, ct: ct, overrideOptions: fetchOptions);
        if (!result.Success || result.Data is null)
        {
            throw new InvalidOperationException(FormatFriendlyError(result.ErrorOutput));
        }

        var data = result.Data;
        var qualities = BuildQualityOptions(data, validation.Platform);

        return new VideoInfoResponse(
            Url: validation.NormalizedUrl,
            Platform: validation.Platform,
            Title: string.IsNullOrWhiteSpace(data.Title) ? "Video không có tiêu đề" : data.Title,
            Uploader: data.Uploader ?? data.Channel ?? validation.Platform,
            Thumbnail: data.Thumbnail,
            DurationSeconds: data.Duration,
            Qualities: qualities
        );
    }

    /// <summary>
    /// Khởi tạo và đưa một tác vụ tải video vào hàng đợi xử lý nền.
    /// </summary>
    public DownloadJobStatus StartDownload(DownloadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = UrlValidationService.Validate(request.Url);
        if (!validation.IsValid || validation.NormalizedUrl is null)
        {
            throw new ArgumentException(validation.Error);
        }

        var jobId = Guid.NewGuid().ToString("N")[..12];
        var qualityId = string.IsNullOrWhiteSpace(request.QualityId)
            ? DefaultQualityId
            : request.QualityId.Trim().ToLowerInvariant();

        var job = new DownloadJobStatus
        {
            JobId = jobId,
            Url = validation.NormalizedUrl,
            Platform = validation.Platform,
            QualityId = qualityId,
            State = DownloadJobStates.Queued,
            Progress = 0
        };

        var cts = new CancellationTokenSource();
        _jobs[jobId] = job;
        _jobCts[jobId] = cts;

        _ = Task.Run(() => ExecuteDownloadAsync(job, cts));
        return job;
    }

    /// <summary>
    /// Lấy trạng thái của một tác vụ theo mã <paramref name="jobId"/>.
    /// </summary>
    public DownloadJobStatus? GetJob(string jobId) =>
        _jobs.TryGetValue(jobId, out var job) ? job : null;

    /// <summary>
    /// Lấy danh sách toàn bộ tác vụ tải sắp xếp mới nhất trước.
    /// </summary>
    public IReadOnlyList<DownloadJobStatus> GetAllJobs() =>
        _jobs.Values.OrderByDescending(j => j.CreatedAt).ToList();

    /// <summary>
    /// Lấy đường dẫn và tên tệp đã tải xong để stream về trình duyệt.
    /// </summary>
    public (string FilePath, string FileName)? GetDownloadFile(string jobId)
    {
        if (!_jobFiles.TryGetValue(jobId, out var path) || !File.Exists(path))
        {
            return null;
        }

        return (path, Path.GetFileName(path));
    }

    /// <summary>
    /// Hủy một tác vụ đang chờ hoặc đang tải, dừng ngay tiến trình yt-dlp/FFmpeg và dọn tệp tạm.
    /// </summary>
    public (CancelJobResult Result, DownloadJobStatus? Job) CancelJob(string jobId)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
        {
            return (CancelJobResult.NotFound, null);
        }

        if (DownloadJobStates.IsTerminal(job.State))
        {
            return (CancelJobResult.AlreadyFinished, job);
        }

        TriggerJobCancellation(jobId);
        job.State = DownloadJobStates.Cancelled;
        job.DownloadSpeed = null;
        job.Eta = null;
        job.Error = null;
        job.CompletedAt = DateTimeOffset.UtcNow;

        _jobFiles.TryRemove(jobId, out _);
        TryDeleteJobDirectory(jobId);

        _logger.LogInformation("Người dùng đã hủy tác vụ {JobId}.", jobId);
        return (CancelJobResult.Cancelled, job);
    }

    /// <summary>
    /// Hủy (nếu đang chạy) và xóa hoàn toàn tác vụ cùng tệp trên ổ đĩa.
    /// </summary>
    public bool DeleteJob(string jobId)
    {
        TriggerJobCancellation(jobId);
        var removed = _jobs.TryRemove(jobId, out _);
        _jobFiles.TryRemove(jobId, out _);
        TryDeleteJobDirectory(jobId);
        return removed;
    }

    /// <summary>
    /// Dọn các thư mục tải còn sót từ phiên chạy trước không gắn với tác vụ nào trong bộ nhớ.
    /// </summary>
    public int CleanupOrphanedDirectories()
    {
        if (!Directory.Exists(_downloadsRoot))
        {
            return 0;
        }

        var removedCount = 0;
        foreach (var dir in Directory.EnumerateDirectories(_downloadsRoot))
        {
            var folderName = Path.GetFileName(dir);
            if (_jobs.ContainsKey(folderName))
            {
                continue;
            }

            if (TryDeleteDirectory(dir))
            {
                removedCount++;
            }
        }

        return removedCount;
    }

    /// <summary>
    /// Xóa các tác vụ đã kết thúc cùng tệp lưu trữ vượt quá thời gian giữ tệp <paramref name="retention"/>.
    /// </summary>
    public int CleanupExpiredJobs(TimeSpan retention)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;
        var cleaned = 0;

        foreach (var pair in _jobs)
        {
            var job = pair.Value;
            if (!DownloadJobStates.IsTerminal(job.State))
            {
                continue;
            }

            var referenceTime = job.CompletedAt ?? job.CreatedAt;
            if (referenceTime <= cutoff && DeleteJob(pair.Key))
            {
                cleaned++;
            }
        }

        return cleaned;
    }

    /// <summary>
    /// Tạo chuỗi format selector cho yt-dlp, ưu tiên chất lượng cao nhất tương thích remux MP4 nhanh.
    /// </summary>
    public static string GetFormatSelector(string qualityId, string platform)
    {
        var normalized = string.IsNullOrWhiteSpace(qualityId) ? DefaultQualityId : qualityId.Trim().ToLowerInvariant();
        if (platform == "TikTok" && normalized == "720")
        {
            return "bestvideo[height<=720][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=720]+bestaudio/best[height<=720]/best";
        }

        return normalized switch
        {
            "2160" => "bestvideo[height<=2160][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=2160]+bestaudio/best[height<=2160]/best",
            "1440" => "bestvideo[height<=1440][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=1440]+bestaudio/best[height<=1440]/best",
            "1080" => "bestvideo[height<=1080][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=1080]+bestaudio/best[height<=1080]/best",
            "720" => "bestvideo[height<=720][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=720]+bestaudio/best[height<=720]/best",
            _ => "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best"
        };
    }

    /// <summary>
    /// Chuyển đổi thông báo lỗi kỹ thuật từ yt-dlp sang thông báo tiếng Việt dễ hiểu.
    /// </summary>
    public static string FormatFriendlyError(string[]? errorOutput)
    {
        if (errorOutput is not { Length: > 0 })
        {
            return "Không thể tải hoặc phân tích video. Vui lòng kiểm tra lại đường dẫn.";
        }

        var raw = string.Join(Environment.NewLine, errorOutput.TakeLast(5));
        var lower = raw.ToLowerInvariant();

        if (lower.Contains("drm"))
        {
            return "Video này được bảo vệ bản quyền (DRM) nên không thể tải về.";
        }

        if (lower.Contains("could not copy") && lower.Contains("cookie") || lower.Contains("dpapi"))
        {
            return "Không thể đọc cookie trực tiếp vì trình duyệt đang mở hoặc khóa tệp cookie. Hãy đóng hẳn trình duyệt rồi thử lại, hoặc dùng Download:CookiesFilePath (file cookies.txt).";
        }

        if (lower.Contains("sign in") || lower.Contains("login") || lower.Contains("cookies") || lower.Contains("authentication"))
        {
            return "Trang web yêu cầu đăng nhập để xem video này. Hãy cấu hình Download:CookiesFilePath (file cookies.txt) hoặc Download:CookiesFromBrowser (chrome/edge/firefox) trong appsettings.json.";
        }

        if (lower.Contains("private video") || lower.Contains("video unavailable") || lower.Contains("http error 404"))
        {
            return "Video không tồn tại, đã bị xóa hoặc đang ở chế độ riêng tư.";
        }

        if (lower.Contains("http error 403"))
        {
            return "Trang web từ chối truy cập (403 Forbidden). Hãy thử lại sau ít phút, hoặc cấu hình Download:CookiesFilePath (cookies.txt) nếu nền tảng đang giới hạn truy cập.";
        }

        if (lower.Contains("unsupported url"))
        {
            return "Không tìm thấy nguồn video có thể tải từ đường dẫn này. Hãy thử dán trực tiếp trang chứa trình phát video hoặc link stream (.m3u8/.mp4).";
        }

        return raw;
    }

    public void Dispose()
    {
        foreach (var pair in _jobCts)
        {
            try
            {
                pair.Value.Cancel();
                pair.Value.Dispose();
            }
            catch
            {
                // Bỏ qua lỗi giải phóng khi shutdown
            }
        }

        _jobCts.Clear();
        _concurrencyGate.Dispose();
    }

    private async Task ExecuteDownloadAsync(DownloadJobStatus job, CancellationTokenSource cts)
    {
        var ct = cts.Token;
        var slotAcquired = false;
        var jobDir = Path.Combine(_downloadsRoot, job.JobId);

        try
        {
            await _concurrencyGate.WaitAsync(ct);
            slotAcquired = true;

            Directory.CreateDirectory(jobDir);
            job.State = DownloadJobStates.PreparingTools;
            var (ytDlpPath, ffmpegPath) = await _toolManager.EnsureToolsAsync(ct);

            var ytdl = new YoutubeDL
            {
                YoutubeDLPath = ytDlpPath,
                FFmpegPath = ffmpegPath,
                OutputFolder = jobDir,
                OutputFileTemplate = "%(title).120B [%(id)s].%(ext)s",
                RestrictFilenames = false
            };

            await TryPopulateTitleAsync(ytdl, job, ct);

            job.State = DownloadJobStates.Downloading;
            var progress = CreateProgressHandler(job);
            var result = await RunDownloadCommandAsync(ytdl, job, progress, ct);

            ct.ThrowIfCancellationRequested();

            if (!result.Success)
            {
                MarkJobFailed(job, FormatFriendlyError(result.ErrorOutput));
                return;
            }

            var outputPath = ResolveOutputFile(result.Data, jobDir);
            if (outputPath is null || !File.Exists(outputPath))
            {
                MarkJobFailed(job, "Tải xong nhưng không tìm thấy tệp đầu ra.");
                return;
            }

            var fileInfo = new FileInfo(outputPath);
            _jobFiles[job.JobId] = outputPath;
            job.FileName = fileInfo.Name;
            job.FileSizeBytes = fileInfo.Length;
            job.Progress = 100;
            job.DownloadSpeed = null;
            job.Eta = null;
            job.State = DownloadJobStates.Completed;
            job.CompletedAt = DateTimeOffset.UtcNow;
        }
        catch (OperationCanceledException)
        {
            job.State = DownloadJobStates.Cancelled;
            job.DownloadSpeed = null;
            job.Eta = null;
            job.CompletedAt = DateTimeOffset.UtcNow;
            _jobFiles.TryRemove(job.JobId, out _);
            TryDeleteDirectory(jobDir);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tác vụ tải {JobId} gặp lỗi không mong muốn.", job.JobId);
            MarkJobFailed(job, ex.Message);
        }
        finally
        {
            if (slotAcquired)
            {
                _concurrencyGate.Release();
            }

            if (_jobCts.TryRemove(job.JobId, out var removedCts))
            {
                removedCts.Dispose();
            }
        }
    }

    private async Task TryPopulateTitleAsync(YoutubeDL ytdl, DownloadJobStatus job, CancellationToken ct)
    {
        try
        {
            var info = await ytdl.RunVideoDataFetch(job.Url, ct: ct, overrideOptions: BuildBaseOptions(job.Url, job.Platform));
            if (info.Success && info.Data is not null && !string.IsNullOrWhiteSpace(info.Data.Title))
            {
                job.Title = info.Data.Title;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Không chặn luồng tải nếu chỉ lấy metadata tiêu đề bị chậm/lỗi
            _logger.LogDebug(ex, "Không lấy được tiêu đề trước khi tải cho tác vụ {JobId}.", job.JobId);
        }
    }

    private async Task<RunResult<string>> RunDownloadCommandAsync(
        YoutubeDL ytdl,
        DownloadJobStatus job,
        IProgress<DownloadProgress> progress,
        CancellationToken ct)
    {
        var options = BuildBaseOptions(job.Url, job.Platform);
        options.Continue = true;
        options.Retries = Math.Max(1, _options.Retries);
        options.FragmentRetries = Math.Max(1, _options.FragmentRetries);
        options.AddCustomOption("--concurrent-fragments", Math.Max(1, _options.ConcurrentFragments));
        options.AddCustomOption("--windows-filenames", true);

        if (job.QualityId == Mp3QualityId)
        {
            options.AudioQuality = 0;
            return await ytdl.RunAudioDownload(
                job.Url,
                format: AudioConversionFormat.Mp3,
                ct: ct,
                progress: progress,
                overrideOptions: options);
        }

        var formatSelector = GetFormatSelector(job.QualityId, job.Platform);
        options.Format = formatSelector;
        options.MergeOutputFormat = DownloadMergeFormat.Mp4;

        return await ytdl.RunVideoDownload(
            job.Url,
            format: formatSelector,
            mergeFormat: DownloadMergeFormat.Mp4,
            ct: ct,
            progress: progress,
            overrideOptions: options);
    }

    private OptionSet BuildBaseOptions(string url, string platform)
    {
        var options = new OptionSet
        {
            NoPlaylist = true
        };

        // Chỉ gắn User-Agent/Referer cho website lạ & stream trực tiếp; giữ nguyên header chuẩn của yt-dlp cho TikTok/YouTube/Facebook...
        if (!UrlValidationService.IsKnownPlatform(platform))
        {
            if (!string.IsNullOrWhiteSpace(_options.UserAgent))
            {
                options.AddCustomOption("--user-agent", _options.UserAgent);
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                options.AddCustomOption("--referer", uri.GetLeftPart(UriPartial.Authority) + "/");
            }
        }

        // Ưu tiên tệp cookies.txt (ổn định trên Windows), fallback sang đọc cookie trực tiếp từ trình duyệt
        if (!string.IsNullOrWhiteSpace(_options.CookiesFilePath))
        {
            var rawPath = _options.CookiesFilePath.Trim();
            var resolvedPath = Path.IsPathRooted(rawPath)
                ? rawPath
                : Path.Combine(_contentRootPath, rawPath);

            if (File.Exists(resolvedPath))
            {
                options.AddCustomOption("--cookies", resolvedPath);
            }
            else
            {
                _logger.LogWarning("Không tìm thấy tệp cookie đã cấu hình tại {CookiesPath}.", resolvedPath);
            }
        }
        else if (!string.IsNullOrWhiteSpace(_options.CookiesFromBrowser))
        {
            options.AddCustomOption("--cookies-from-browser", _options.CookiesFromBrowser.Trim());
        }

        return options;
    }

    private static Progress<DownloadProgress> CreateProgressHandler(DownloadJobStatus job)
    {
        return new Progress<DownloadProgress>(p =>
        {
            if (DownloadJobStates.IsTerminal(job.State))
            {
                return;
            }

            job.Progress = Math.Clamp(Math.Round(p.Progress * 100, 1), 0, 100);
            job.DownloadSpeed = p.DownloadSpeed;
            job.Eta = p.ETA;

            if (p.State == DownloadState.PostProcessing)
            {
                job.State = DownloadJobStates.Processing;
                job.Progress = 99;
            }
        });
    }

    private void MarkJobFailed(DownloadJobStatus job, string errorMessage)
    {
        job.State = DownloadJobStates.Failed;
        job.Error = errorMessage;
        job.DownloadSpeed = null;
        job.Eta = null;
        job.CompletedAt = DateTimeOffset.UtcNow;
    }

    private void TriggerJobCancellation(string jobId)
    {
        if (_jobCts.TryGetValue(jobId, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Token đã được giải phóng khi tác vụ kết thúc
            }
        }
    }

    private void TryDeleteJobDirectory(string jobId)
    {
        var jobDir = Path.Combine(_downloadsRoot, jobId);
        TryDeleteDirectory(jobDir);
    }

    private bool TryDeleteDirectory(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            return false;
        }

        try
        {
            Directory.Delete(directoryPath, recursive: true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể xóa thư mục tải {DirectoryPath}.", directoryPath);
            return false;
        }
    }

    private static string? ResolveOutputFile(string? reportedPath, string jobDir)
    {
        if (!string.IsNullOrWhiteSpace(reportedPath) && File.Exists(reportedPath))
        {
            return reportedPath;
        }

        if (!Directory.Exists(jobDir))
        {
            return null;
        }

        return Directory.EnumerateFiles(jobDir)
            .Where(f => !f.EndsWith(".part", StringComparison.OrdinalIgnoreCase) &&
                        !f.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => new FileInfo(f).Length)
            .FirstOrDefault();
    }

    private static List<QualityOption> BuildQualityOptions(VideoData data, string platform)
    {
        var options = new List<QualityOption>
        {
            new(
                DefaultQualityId,
                "Chất lượng cao nhất (Bản gốc .MP4)",
                "Tự động chọn video + âm thanh nét nhất ngang bản gốc, remux sang .mp4")
        };

        var heights = (data.Formats ?? [])
            .Where(f => f.Height.HasValue && f.Height.Value > 0)
            .Select(f => f.Height!.Value)
            .Distinct()
            .ToHashSet();

        if (heights.Any(h => h >= 2160))
        {
            options.Add(new("2160", "4K Ultra HD (2160p)", "Video 4K siêu nét (.mp4)"));
        }

        if (heights.Any(h => h >= 1440))
        {
            options.Add(new("1440", "2K QHD (1440p)", "Video 2K sắc nét (.mp4)"));
        }

        if (heights.Any(h => h >= 1080))
        {
            options.Add(new("1080", "Full HD (1080p)", "Video 1080p phổ biến, cân bằng dung lượng (.mp4)"));
        }

        if (heights.Any(h => h >= 720))
        {
            options.Add(new("720", "HD (720p)", "Video 720p tải nhanh (.mp4)"));
        }

        options.Add(new(Mp3QualityId, "Chỉ tải âm thanh (MP3 320kbps)", "Trích xuất âm thanh chất lượng cao (.mp3)", IsAudioOnly: true));
        return options;
    }
}

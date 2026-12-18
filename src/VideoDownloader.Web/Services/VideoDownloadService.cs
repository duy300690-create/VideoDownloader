using System.Collections.Concurrent;
using VideoDownloader.Web.Models;
using YoutubeDLSharp;
using YoutubeDLSharp.Metadata;
using YoutubeDLSharp.Options;

namespace VideoDownloader.Web.Services;

public sealed class VideoDownloadService
{
    private static readonly string[] YouTubeHosts =
    [
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtu.be"
    ];

    private static readonly string[] TikTokHosts =
    [
        "tiktok.com",
        "www.tiktok.com",
        "m.tiktok.com",
        "vt.tiktok.com",
        "vm.tiktok.com"
    ];

    private readonly ToolManagerService _toolManager;
    private readonly ILogger<VideoDownloadService> _logger;
    private readonly string _downloadsRoot;
    private readonly ConcurrentDictionary<string, DownloadJobStatus> _jobs = new();
    private readonly ConcurrentDictionary<string, string> _jobFiles = new();

    public VideoDownloadService(
        ToolManagerService toolManager,
        IWebHostEnvironment env,
        ILogger<VideoDownloadService> logger)
    {
        _toolManager = toolManager;
        _logger = logger;
        _downloadsRoot = Path.Combine(env.ContentRootPath, "downloads");
        Directory.CreateDirectory(_downloadsRoot);
    }

    public static (bool IsValid, string Platform, string? Error) ValidateUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            return (false, "Unknown", "Vui lòng nhập đường dẫn video.");

        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return (false, "Unknown", "Đường dẫn không hợp lệ. Vui lòng nhập URL bắt đầu bằng http:// hoặc https://.");
        }

        var host = uri.Host.ToLowerInvariant();
        if (YouTubeHosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal)))
            return (true, "YouTube", null);

        if (TikTokHosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal)))
            return (true, "TikTok", null);

        return (false, "Unknown", "Hiện chỉ hỗ trợ link video từ YouTube và TikTok.");
    }

    public async Task<VideoInfoResponse> GetVideoInfoAsync(string url, CancellationToken ct = default)
    {
        var (isValid, platform, error) = ValidateUrl(url);
        if (!isValid)
            throw new ArgumentException(error);

        var (ytDlpPath, ffmpegPath) = await _toolManager.EnsureToolsAsync(ct);

        var ytdl = new YoutubeDL
        {
            YoutubeDLPath = ytDlpPath,
            FFmpegPath = ffmpegPath
        };

        var result = await ytdl.RunVideoDataFetch(url.Trim(), ct: ct);
        if (!result.Success || result.Data is null)
        {
            var errMsg = result.ErrorOutput is { Length: > 0 }
                ? string.Join(Environment.NewLine, result.ErrorOutput.TakeLast(5))
                : "Không thể lấy thông tin video. Vui lòng kiểm tra lại link.";
            throw new InvalidOperationException(errMsg);
        }

        var data = result.Data;
        var qualities = BuildQualityOptions(data, platform);

        return new VideoInfoResponse(
            Url: url.Trim(),
            Platform: platform,
            Title: string.IsNullOrWhiteSpace(data.Title) ? "Video không có tiêu đề" : data.Title,
            Uploader: data.Uploader ?? data.Channel ?? platform,
            Thumbnail: data.Thumbnail,
            DurationSeconds: data.Duration,
            Qualities: qualities
        );
    }

    public DownloadJobStatus StartDownload(DownloadRequest request)
    {
        var (isValid, platform, error) = ValidateUrl(request.Url);
        if (!isValid)
            throw new ArgumentException(error);

        var jobId = Guid.NewGuid().ToString("N")[..12];
        var qualityId = string.IsNullOrWhiteSpace(request.QualityId) ? "best" : request.QualityId.Trim().ToLowerInvariant();

        var job = new DownloadJobStatus
        {
            JobId = jobId,
            Url = request.Url.Trim(),
            Platform = platform,
            QualityId = qualityId,
            State = "Queued",
            Progress = 0
        };

        _jobs[jobId] = job;

        _ = Task.Run(() => ExecuteDownloadAsync(job));
        return job;
    }

    public DownloadJobStatus? GetJob(string jobId) =>
        _jobs.TryGetValue(jobId, out var job) ? job : null;

    public IReadOnlyList<DownloadJobStatus> GetAllJobs() =>
        _jobs.Values.OrderByDescending(j => j.CreatedAt).ToList();

    public (string FilePath, string FileName)? GetDownloadFile(string jobId)
    {
        if (!_jobFiles.TryGetValue(jobId, out var path) || !File.Exists(path))
            return null;

        return (path, Path.GetFileName(path));
    }

    public bool DeleteJob(string jobId)
    {
        var removed = _jobs.TryRemove(jobId, out _);
        _jobFiles.TryRemove(jobId, out _);

        var jobDir = Path.Combine(_downloadsRoot, jobId);
        if (Directory.Exists(jobDir))
        {
            try
            {
                Directory.Delete(jobDir, recursive: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete download folder {JobDir}", jobDir);
            }
        }

        return removed;
    }

    private async Task ExecuteDownloadAsync(DownloadJobStatus job)
    {
        var jobDir = Path.Combine(_downloadsRoot, job.JobId);
        Directory.CreateDirectory(jobDir);

        try
        {
            job.State = "PreparingTools";
            var (ytDlpPath, ffmpegPath) = await _toolManager.EnsureToolsAsync();

            var ytdl = new YoutubeDL
            {
                YoutubeDLPath = ytDlpPath,
                FFmpegPath = ffmpegPath,
                OutputFolder = jobDir,
                OutputFileTemplate = "%(title).120B [%(id)s].%(ext)s",
                RestrictFilenames = false
            };

            // Try to fetch title quickly for nicer UI display
            try
            {
                var info = await ytdl.RunVideoDataFetch(job.Url);
                if (info.Success && info.Data is not null && !string.IsNullOrWhiteSpace(info.Data.Title))
                {
                    job.Title = info.Data.Title;
                }
            }
            catch
            {
                // Non-fatal; proceed with download
            }

            job.State = "Downloading";

            var progress = new Progress<DownloadProgress>(p =>
            {
                job.Progress = Math.Clamp(Math.Round(p.Progress * 100, 1), 0, 100);
                job.DownloadSpeed = p.DownloadSpeed;
                job.Eta = p.ETA;

                if (p.State == DownloadState.PostProcessing)
                {
                    job.State = "Processing";
                    job.Progress = 99;
                }
            });

            RunResult<string> result;

            if (job.QualityId == "mp3")
            {
                var options = new OptionSet
                {
                    AudioQuality = 0,
                    NoPlaylist = true
                };

                result = await ytdl.RunAudioDownload(
                    job.Url,
                    format: AudioConversionFormat.Mp3,
                    progress: progress,
                    overrideOptions: options
                );
            }
            else
            {
                var formatSelector = GetFormatSelector(job.QualityId, job.Platform);
                var options = new OptionSet
                {
                    Format = formatSelector,
                    MergeOutputFormat = DownloadMergeFormat.Mp4,
                    NoPlaylist = true
                };

                result = await ytdl.RunVideoDownload(
                    job.Url,
                    format: formatSelector,
                    mergeFormat: DownloadMergeFormat.Mp4,
                    progress: progress,
                    overrideOptions: options
                );
            }

            if (!result.Success)
            {
                job.State = "Failed";
                job.Error = result.ErrorOutput is { Length: > 0 }
                    ? string.Join(Environment.NewLine, result.ErrorOutput.TakeLast(5))
                    : "Tải video thất bại.";
                return;
            }

            var outputPath = ResolveOutputFile(result.Data, jobDir);
            if (outputPath is null || !File.Exists(outputPath))
            {
                job.State = "Failed";
                job.Error = "Tải xong nhưng không tìm thấy tệp đầu ra.";
                return;
            }

            var fileInfo = new FileInfo(outputPath);
            _jobFiles[job.JobId] = outputPath;
            job.FileName = fileInfo.Name;
            job.FileSizeBytes = fileInfo.Length;
            job.Progress = 100;
            job.DownloadSpeed = null;
            job.Eta = null;
            job.State = "Completed";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Download job {JobId} failed", job.JobId);
            job.State = "Failed";
            job.Error = ex.Message;
        }
    }

    private static string? ResolveOutputFile(string? reportedPath, string jobDir)
    {
        if (!string.IsNullOrWhiteSpace(reportedPath) && File.Exists(reportedPath))
            return reportedPath;

        return Directory.EnumerateFiles(jobDir)
            .OrderByDescending(f => new FileInfo(f).Length)
            .FirstOrDefault();
    }

    private static string GetFormatSelector(string qualityId, string platform)
    {
        if (platform == "TikTok")
        {
            return qualityId switch
            {
                "720" => "bestvideo[height<=720]+bestaudio/best[height<=720]/best",
                _ => "bestvideo+bestaudio/best"
            };
        }

        return qualityId switch
        {
            "2160" => "bestvideo[height<=2160]+bestaudio/best[height<=2160]/best",
            "1440" => "bestvideo[height<=1440]+bestaudio/best[height<=1440]/best",
            "1080" => "bestvideo[height<=1080]+bestaudio/best[height<=1080]/best",
            "720" => "bestvideo[height<=720]+bestaudio/best[height<=720]/best",
            _ => "bestvideo+bestaudio/best"
        };
    }

    private static List<QualityOption> BuildQualityOptions(VideoData data, string platform)
    {
        var options = new List<QualityOption>
        {
            new("best", "Chất lượng cao nhất (Auto MP4)", platform == "TikTok"
                ? "Tự động chọn bản nét nhất (không logo nếu có)"
                : "Tự động ghép video + âm thanh nét nhất (lên đến 4K/8K)")
        };

        var heights = (data.Formats ?? [])
            .Where(f => f.Height.HasValue && f.Height.Value > 0)
            .Select(f => f.Height!.Value)
            .Distinct()
            .ToHashSet();

        if (platform == "YouTube")
        {
            if (heights.Any(h => h >= 2160))
                options.Add(new("2160", "4K Ultra HD (2160p)", "Video 4K siêu nét (.mp4)"));
            if (heights.Any(h => h >= 1440))
                options.Add(new("1440", "2K QHD (1440p)", "Video 2K sắc nét (.mp4)"));
            if (heights.Any(h => h >= 1080))
                options.Add(new("1080", "Full HD (1080p)", "Video 1080p phổ biến, cân bằng dung lượng (.mp4)"));
            if (heights.Any(h => h >= 720))
                options.Add(new("720", "HD (720p)", "Video 720p tải nhanh (.mp4)"));
        }
        else
        {
            options.Add(new("1080", "Full HD (1080p)", "Video TikTok chất lượng cao (.mp4)"));
            options.Add(new("720", "HD (720p)", "Video TikTok dung lượng nhẹ (.mp4)"));
        }

        options.Add(new("mp3", "Chỉ tải âm thanh (MP3 320kbps)", "Trích xuất âm thanh chất lượng cao (.mp3)", IsAudioOnly: true));
        return options;
    }
}

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using VideoDownloader.Web.Models;
using VideoDownloader.Web.Options;
using VideoDownloader.Web.Services;

namespace VideoDownloader.Tests;

/// <summary>
/// Kiểm thử format selector MP4, chuẩn hóa lỗi tiếng Việt, vòng đời job, hủy tải và dọn dẹp của <see cref="VideoDownloadService"/>.
/// </summary>
public sealed class VideoDownloadServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public VideoDownloadServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "VideoDownloaderTests_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempRoot);
    }

    [Theory]
    [InlineData("best", "YouTube", "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best")]
    [InlineData("best", "customsite.vn", "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best")]
    [InlineData("2160", "YouTube", "bestvideo[height<=2160][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=2160]+bestaudio/best[height<=2160]/best")]
    [InlineData("1080", "Vimeo", "bestvideo[height<=1080][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=1080]+bestaudio/best[height<=1080]/best")]
    [InlineData("720", "TikTok", "bestvideo[height<=720][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<=720]+bestaudio/best[height<=720]/best")]
    [InlineData("", "Direct Stream", "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best")]
    public void GetFormatSelector_GivenQualityAndPlatform_PrefersMp4CompatibleBestQuality(
        string qualityId,
        string platform,
        string expected)
    {
        var selector = VideoDownloadService.GetFormatSelector(qualityId, platform);

        Assert.Equal(expected, selector);
    }

    [Fact]
    public void FormatFriendlyError_DrmError_ReturnsVietnameseDrmMessage()
    {
        var message = VideoDownloadService.FormatFriendlyError(["ERROR: This video is DRM protected"]);

        Assert.Contains("DRM", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FormatFriendlyError_LoginRequired_ReturnsVietnameseLoginMessage()
    {
        var message = VideoDownloadService.FormatFriendlyError(["ERROR: Sign in to confirm your age"]);

        Assert.Contains("đăng nhập", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CookiesFilePath", message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatFriendlyError_ChromeCookieDatabaseLocked_ReturnsCookiesFileHint()
    {
        var message = VideoDownloadService.FormatFriendlyError(["ERROR: Could not copy Chrome cookie database"]);

        Assert.Contains("CookiesFilePath", message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatFriendlyError_UnsupportedUrl_ReturnsVietnameseGuidance()
    {
        var message = VideoDownloadService.FormatFriendlyError(["ERROR: Unsupported URL: https://example.com/page"]);

        Assert.Contains("Không tìm thấy nguồn video", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StartDownload_BlockedSsrfUrl_ThrowsArgumentException()
    {
        using var service = CreateService();

        Assert.Throws<ArgumentException>(() =>
            service.StartDownload(new DownloadRequest("http://127.0.0.1:8080/secret.mp4")));
    }

    [Fact]
    public void CancelJob_NonExistentJob_ReturnsNotFound()
    {
        using var service = CreateService();

        var (result, job) = service.CancelJob("missing-id");

        Assert.Equal(CancelJobResult.NotFound, result);
        Assert.Null(job);
    }

    [Fact]
    public void CancelJob_ActiveJob_CancelsAndPreventsSecondCancel()
    {
        using var service = CreateService();
        var job = service.StartDownload(new DownloadRequest("https://example.com/movie.mp4", "best"));

        var (firstResult, cancelledJob) = service.CancelJob(job.JobId);
        var (secondResult, _) = service.CancelJob(job.JobId);

        Assert.Equal(CancelJobResult.Cancelled, firstResult);
        Assert.NotNull(cancelledJob);
        Assert.Equal(DownloadJobStates.Cancelled, cancelledJob!.State);
        Assert.Equal(CancelJobResult.AlreadyFinished, secondResult);
    }

    [Fact]
    public void CleanupOrphanedDirectories_OrphanFoldersExist_RemovesThem()
    {
        using var service = CreateService();
        var downloadsDir = Path.Combine(_tempRoot, "downloads");
        var orphanDir = Path.Combine(downloadsDir, "orphan123456");
        Directory.CreateDirectory(orphanDir);
        File.WriteAllText(Path.Combine(orphanDir, "partial.mp4.part"), "temp");

        var removed = service.CleanupOrphanedDirectories();

        Assert.Equal(1, removed);
        Assert.False(Directory.Exists(orphanDir));
    }

    [Fact]
    public void CleanupExpiredJobs_CancelledJobPastRetention_RemovesJob()
    {
        using var service = CreateService();
        var job = service.StartDownload(new DownloadRequest("https://example.com/long-video.mp4", "best"));
        service.CancelJob(job.JobId);
        job.CompletedAt = DateTimeOffset.UtcNow.AddHours(-48);

        var cleaned = service.CleanupExpiredJobs(TimeSpan.FromHours(24));

        Assert.Equal(1, cleaned);
        Assert.Null(service.GetJob(job.JobId));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Bỏ qua nếu hệ điều hành còn giữ handle tạm thời
        }
    }

    private VideoDownloadService CreateService()
    {
        var env = new FakeWebHostEnvironment(_tempRoot);
        var toolManager = new ToolManagerService(env, NullLogger<ToolManagerService>.Instance);
        var options = Microsoft.Extensions.Options.Options.Create(new DownloadOptions
        {
            DownloadsDirectory = "downloads",
            MaxConcurrentDownloads = 2,
            FileRetentionHours = 24
        });

        return new VideoDownloadService(
            toolManager,
            env,
            options,
            NullLogger<VideoDownloadService>.Instance);
    }

    private sealed class FakeWebHostEnvironment(string contentRootPath) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "VideoDownloader.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = contentRootPath;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

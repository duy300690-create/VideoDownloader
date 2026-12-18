using Microsoft.Extensions.Options;

using VideoDownloader.Web.Options;

namespace VideoDownloader.Web.Services;

/// <summary>
/// Dịch vụ nền tự động dọn thư mục rác khi khởi động và xóa các tệp video đã tải quá hạn TTL.
/// </summary>
public sealed class DownloadCleanupBackgroundService : BackgroundService
{
    private readonly VideoDownloadService _downloadService;
    private readonly DownloadOptions _options;
    private readonly ILogger<DownloadCleanupBackgroundService> _logger;

    public DownloadCleanupBackgroundService(
        VideoDownloadService downloadService,
        IOptions<DownloadOptions> options,
        ILogger<DownloadCleanupBackgroundService> logger)
    {
        ArgumentNullException.ThrowIfNull(downloadService);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _downloadService = downloadService;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Dọn thư mục mồ côi từ phiên chạy trước (do danh sách job lưu trong bộ nhớ)
        _downloadService.CleanupOrphanedDirectories();

        var intervalMinutes = Math.Max(1, _options.CleanupIntervalMinutes);
        var retentionHours = Math.Max(1, _options.FileRetentionHours);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var cleaned = _downloadService.CleanupExpiredJobs(TimeSpan.FromHours(retentionHours));
                if (cleaned > 0)
                {
                    _logger.LogInformation("Đã tự động dọn {Count} tác vụ/tệp quá hạn {Hours} giờ.", cleaned, retentionHours);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Dừng sạch khi ứng dụng shutdown
        }
    }
}

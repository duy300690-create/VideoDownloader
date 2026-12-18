namespace VideoDownloader.Web.Models;

/// <summary>
/// Các hằng số trạng thái chuẩn của một tác vụ tải video.
/// </summary>
public static class DownloadJobStates
{
    public const string Queued = "Queued";
    public const string PreparingTools = "PreparingTools";
    public const string Downloading = "Downloading";
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Failed = "Failed";

    /// <summary>
    /// Kiểm tra trạng thái đã kết thúc vòng đời hay chưa.
    /// </summary>
    public static bool IsTerminal(string state) =>
        state is Completed or Cancelled or Failed;
}

/// <summary>
/// Yêu cầu phân tích thông tin video từ đường dẫn.
/// </summary>
public sealed record VideoInfoRequest(string Url);

/// <summary>
/// Tùy chọn chất lượng video/âm thanh có thể tải.
/// </summary>
public sealed record QualityOption(
    string Id,
    string Label,
    string Description,
    bool IsAudioOnly = false
);

/// <summary>
/// Thông tin tóm tắt của video sau khi phân tích.
/// </summary>
public sealed record VideoInfoResponse(
    string Url,
    string Platform,
    string Title,
    string Uploader,
    string? Thumbnail,
    double? DurationSeconds,
    IReadOnlyList<QualityOption> Qualities
);

/// <summary>
/// Yêu cầu bắt đầu một tác vụ tải video mới.
/// </summary>
public sealed record DownloadRequest(
    string Url,
    string QualityId = "best"
);

/// <summary>
/// Trạng thái và tiến độ hiện tại của một tác vụ tải video.
/// </summary>
public sealed class DownloadJobStatus
{
    public required string JobId { get; init; }
    public required string Url { get; init; }
    public required string Platform { get; init; }
    public required string QualityId { get; init; }
    public string Title { get; set; } = "Đang chuẩn bị...";
    public string State { get; set; } = DownloadJobStates.Queued;
    public double Progress { get; set; }
    public string? DownloadSpeed { get; set; }
    public string? Eta { get; set; }
    public string? Error { get; set; }
    public string? FileName { get; set; }
    public long? FileSizeBytes { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>
/// Trạng thái sẵn sàng của công cụ yt-dlp và FFmpeg.
/// </summary>
public sealed record ToolsStatusResponse(
    bool YtDlpReady,
    bool FfmpegReady,
    string? YtDlpPath,
    string? FfmpegPath,
    bool IsInstalling,
    string Message
);

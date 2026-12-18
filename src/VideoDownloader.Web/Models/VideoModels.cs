namespace VideoDownloader.Web.Models;

public sealed record VideoInfoRequest(string Url);

public sealed record QualityOption(
    string Id,
    string Label,
    string Description,
    bool IsAudioOnly = false
);

public sealed record VideoInfoResponse(
    string Url,
    string Platform,
    string Title,
    string Uploader,
    string? Thumbnail,
    double? DurationSeconds,
    IReadOnlyList<QualityOption> Qualities
);

public sealed record DownloadRequest(
    string Url,
    string QualityId = "best"
);

public sealed class DownloadJobStatus
{
    public required string JobId { get; init; }
    public required string Url { get; init; }
    public required string Platform { get; init; }
    public required string QualityId { get; init; }
    public string Title { get; set; } = "Đang chuẩn bị...";
    public string State { get; set; } = "Queued"; // Queued, PreparingTools, Downloading, Processing, Completed, Failed
    public double Progress { get; set; }
    public string? DownloadSpeed { get; set; }
    public string? Eta { get; set; }
    public string? Error { get; set; }
    public string? FileName { get; set; }
    public long? FileSizeBytes { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record ToolsStatusResponse(
    bool YtDlpReady,
    bool FfmpegReady,
    string? YtDlpPath,
    string? FfmpegPath,
    bool IsInstalling,
    string Message
);

namespace VideoDownloader.Web.Options;

/// <summary>
/// Cấu hình cho dịch vụ tải video và quản lý tài nguyên lưu trữ.
/// </summary>
public sealed class DownloadOptions
{
    /// <summary>
    /// Tên section trong <c>appsettings.json</c>.
    /// </summary>
    public const string SectionName = "Download";

    /// <summary>
    /// Thư mục lưu các tệp video đã tải (tương đối theo thư mục gốc ứng dụng hoặc đường dẫn tuyệt đối).
    /// </summary>
    public string DownloadsDirectory { get; set; } = "downloads";

    /// <summary>
    /// Số lượng tác vụ tải đồng thời tối đa.
    /// </summary>
    public int MaxConcurrentDownloads { get; set; } = 2;

    /// <summary>
    /// Thời gian giữ tệp đã tải (tính theo giờ) trước khi tự động dọn dẹp.
    /// </summary>
    public int FileRetentionHours { get; set; } = 24;

    /// <summary>
    /// Chu kỳ chạy tác vụ dọn dẹp tệp quá hạn (tính theo phút).
    /// </summary>
    public int CleanupIntervalMinutes { get; set; } = 30;

    /// <summary>
    /// Số lần thử lại khi mất kết nối tạm thời trong quá trình tải.
    /// </summary>
    public int Retries { get; set; } = 10;

    /// <summary>
    /// Số lần thử lại cho từng phân đoạn (fragment) khi tải stream HLS/DASH dài.
    /// </summary>
    public int FragmentRetries { get; set; } = 10;

    /// <summary>
    /// Số phân đoạn tải song song cho stream HLS/DASH.
    /// </summary>
    public int ConcurrentFragments { get; set; } = 4;

    /// <summary>
    /// User-Agent mặc định gửi kèm khi tải từ website bất kỳ.
    /// </summary>
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    /// <summary>
    /// Đường dẫn tệp <c>cookies.txt</c> (chuẩn Netscape) dùng khi tải video yêu cầu đăng nhập như Facebook.
    /// Ưu tiên hơn <see cref="CookiesFromBrowser"/> nếu tệp tồn tại.
    /// </summary>
    public string? CookiesFilePath { get; set; }

    /// <summary>
    /// Tên trình duyệt trên máy để yt-dlp đọc cookie trực tiếp (VD: <c>chrome</c>, <c>edge</c>, <c>firefox</c>).
    /// Để trống nếu không sử dụng.
    /// </summary>
    public string? CookiesFromBrowser { get; set; }
}

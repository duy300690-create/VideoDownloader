using System.Net;
using System.Net.Sockets;

namespace VideoDownloader.Web.Services;

/// <summary>
/// Kết quả kiểm tra tính hợp lệ và an toàn của đường dẫn video.
/// </summary>
public sealed record UrlValidationResult(bool IsValid, string Platform, string? NormalizedUrl, string? Error);

/// <summary>
/// Kiểm tra tính hợp lệ của URL video từ mọi website và ngăn chặn truy cập mạng nội bộ (SSRF).
/// </summary>
public static class UrlValidationService
{
    private static readonly (string Suffix, string Platform)[] KnownPlatforms =
    [
        ("youtube.com", "YouTube"),
        ("youtu.be", "YouTube"),
        ("tiktok.com", "TikTok"),
        ("facebook.com", "Facebook"),
        ("fb.watch", "Facebook"),
        ("instagram.com", "Instagram"),
        ("vimeo.com", "Vimeo"),
        ("dailymotion.com", "Dailymotion"),
        ("dai.ly", "Dailymotion"),
        ("twitch.tv", "Twitch"),
        ("twitter.com", "X (Twitter)"),
        ("x.com", "X (Twitter)"),
        ("bilibili.com", "Bilibili"),
        ("reddit.com", "Reddit")
    ];

    private static readonly string[] DirectStreamExtensions =
    [
        ".m3u8",
        ".mpd",
        ".mp4",
        ".webm",
        ".mkv",
        ".mov"
    ];

    /// <summary>
    /// Kiểm tra đường dẫn video có hợp lệ, an toàn (không thuộc mạng nội bộ) và nhận diện tên nguồn/website.
    /// </summary>
    public static UrlValidationResult Validate(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return new UrlValidationResult(false, "Unknown", null, "Vui lòng nhập đường dẫn video.");
        }

        var trimmed = rawUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new UrlValidationResult(
                false,
                "Unknown",
                null,
                "Đường dẫn không hợp lệ. Chỉ hỗ trợ URL bắt đầu bằng http:// hoặc https://.");
        }

        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host) || IsBlockedHost(host))
        {
            return new UrlValidationResult(
                false,
                "Unknown",
                null,
                "Đường dẫn trỏ tới địa chỉ nội bộ hoặc không được phép tải.");
        }

        var platform = DetectPlatform(uri, host);
        return new UrlValidationResult(true, platform, trimmed, null);
    }

    /// <summary>
    /// Kiểm tra nền tảng có bộ extractor riêng phổ biến trong yt-dlp hay không
    /// (không nên ghi đè User-Agent/Referer mặc định của yt-dlp cho các nền tảng này).
    /// </summary>
    public static bool IsKnownPlatform(string platform) =>
        KnownPlatforms.Any(p => string.Equals(p.Platform, platform, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Kiểm tra địa chỉ host hoặc IP có thuộc dải mạng nội bộ / loopback cần chặn để chống SSRF hay không.
    /// </summary>
    private static bool IsBlockedHost(string host)
    {
        if (host == "localhost" ||
            host.EndsWith(".localhost", StringComparison.Ordinal) ||
            host.EndsWith(".local", StringComparison.Ordinal) ||
            host.EndsWith(".internal", StringComparison.Ordinal))
        {
            return true;
        }

        if (IPAddress.TryParse(host, out var ip))
        {
            return IsPrivateOrReservedIp(ip);
        }

        // Chặn host không có dấu chấm (tên máy cục bộ trong LAN)
        return !host.Contains('.');
    }

    private static bool IsPrivateOrReservedIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
        {
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();
            return bytes[0] == 0 ||
                   bytes[0] == 10 ||
                   bytes[0] == 127 ||
                   (bytes[0] == 169 && bytes[1] == 254) ||
                   (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                   (bytes[0] == 192 && bytes[1] == 168) ||
                   (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) ||
                   bytes[0] >= 224;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast)
            {
                return true;
            }

            // Chặn dải Unique Local IPv6 (fc00::/7)
            var firstByte = ip.GetAddressBytes()[0];
            return (firstByte & 0xFE) == 0xFC;
        }

        return false;
    }

    private static string DetectPlatform(Uri uri, string host)
    {
        foreach (var (suffix, platform) in KnownPlatforms)
        {
            if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal))
            {
                return platform;
            }
        }

        var path = uri.AbsolutePath.ToLowerInvariant();
        if (DirectStreamExtensions.Any(ext => path.EndsWith(ext, StringComparison.Ordinal)))
        {
            return "Direct Stream";
        }

        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }
}

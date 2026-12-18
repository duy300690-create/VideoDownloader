using VideoDownloader.Web.Services;

namespace VideoDownloader.Tests;

/// <summary>
/// Kiểm thử logic nhận diện URL đa nền tảng/website và chống SSRF của <see cref="UrlValidationService"/>.
/// </summary>
public sealed class UrlValidationServiceTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "YouTube")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "YouTube")]
    [InlineData("https://www.tiktok.com/@user/video/123456789", "TikTok")]
    [InlineData("https://www.facebook.com/watch/?v=123456", "Facebook")]
    [InlineData("https://vimeo.com/123456789", "Vimeo")]
    [InlineData("https://www.dailymotion.com/video/x8abcde", "Dailymotion")]
    [InlineData("https://movies.example.com/watch/phim-2-tieng", "movies.example.com")]
    [InlineData("https://www.customsite.vn/video/tap-1", "customsite.vn")]
    [InlineData("https://cdn.example.org/streams/movie.m3u8", "Direct Stream")]
    [InlineData("https://cdn.example.org/files/full-hd.mp4", "Direct Stream")]
    public void Validate_ValidPublicUrls_ReturnsValidAndExpectedPlatform(string url, string expectedPlatform)
    {
        var result = UrlValidationService.Validate(url);

        Assert.True(result.IsValid);
        Assert.Equal(expectedPlatform, result.Platform);
        Assert.Equal(url.Trim(), result.NormalizedUrl);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-url")]
    [InlineData("file:///C:/Windows/System32/drivers/etc/hosts")]
    [InlineData("ftp://example.com/video.mp4")]
    [InlineData("javascript:alert(1)")]
    public void Validate_InvalidOrUnsupportedSchemes_ReturnsInvalid(string? url)
    {
        var result = UrlValidationService.Validate(url);

        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("http://localhost:5000/video.mp4")]
    [InlineData("http://sub.localhost/video.mp4")]
    [InlineData("http://127.0.0.1/video.mp4")]
    [InlineData("http://10.0.0.5/movie.mp4")]
    [InlineData("http://172.16.0.10/movie.mp4")]
    [InlineData("http://192.168.1.100/movie.mp4")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://[::1]/video.mp4")]
    [InlineData("http://[fc00::1]/video.mp4")]
    [InlineData("http://internal-server/video.mp4")]
    [InlineData("http://nas.local/movie.mp4")]
    public void Validate_PrivateOrLocalhostUrls_BlocksSsrf(string url)
    {
        var result = UrlValidationService.Validate(url);

        Assert.False(result.IsValid);
        Assert.Contains("nội bộ", result.Error, StringComparison.OrdinalIgnoreCase);
    }
}

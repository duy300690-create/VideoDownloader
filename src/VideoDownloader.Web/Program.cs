using VideoDownloader.Web.Models;
using VideoDownloader.Web.Options;
using VideoDownloader.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<DownloadOptions>(builder.Configuration.GetSection(DownloadOptions.SectionName));
builder.Services.AddSingleton<ToolManagerService>();
builder.Services.AddSingleton<VideoDownloadService>();
builder.Services.AddHostedService<DownloadCleanupBackgroundService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () =>
    Results.Ok(new { status = "ok", timestampUtc = DateTimeOffset.UtcNow }));

app.MapGet("/api/tools/status", (ToolManagerService toolManager) =>
    Results.Ok(toolManager.GetStatus()));

app.MapPost("/api/tools/install", async (ToolManagerService toolManager, CancellationToken ct) =>
{
    try
    {
        await toolManager.EnsureToolsAsync(ct);
        return Results.Ok(toolManager.GetStatus());
    }
    catch (Exception ex)
    {
        return Results.Problem(title: "Lỗi cài đặt công cụ", detail: ex.Message, statusCode: 500);
    }
});

app.MapPost("/api/video/info", async (VideoInfoRequest req, VideoDownloadService service, CancellationToken ct) =>
{
    try
    {
        var info = await service.GetVideoInfoAsync(req.Url, ct);
        return Results.Ok(info);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        return Results.Problem(title: "Không thể phân tích video", detail: ex.Message, statusCode: 500);
    }
});

app.MapPost("/api/downloads", (DownloadRequest req, VideoDownloadService service) =>
{
    try
    {
        var job = service.StartDownload(req);
        return Results.Accepted($"/api/downloads/{job.JobId}", job);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/downloads", (VideoDownloadService service) =>
    Results.Ok(service.GetAllJobs()));

app.MapGet("/api/downloads/{jobId}", (string jobId, VideoDownloadService service) =>
{
    var job = service.GetJob(jobId);
    return job is null ? Results.NotFound(new { error = "Không tìm thấy tác vụ tải." }) : Results.Ok(job);
});

app.MapPost("/api/downloads/{jobId}/cancel", (string jobId, VideoDownloadService service) =>
{
    var (result, job) = service.CancelJob(jobId);
    return result switch
    {
        CancelJobResult.NotFound => Results.NotFound(new { error = "Không tìm thấy tác vụ tải." }),
        CancelJobResult.AlreadyFinished => Results.Conflict(new { error = "Tác vụ đã kết thúc, không thể hủy." }),
        _ => Results.Ok(job)
    };
});

app.MapGet("/api/downloads/{jobId}/file", (string jobId, VideoDownloadService service) =>
{
    var file = service.GetDownloadFile(jobId);
    if (file is null)
    {
        return Results.NotFound(new { error = "Tệp chưa sẵn sàng hoặc đã bị xóa." });
    }

    var ext = Path.GetExtension(file.Value.FileName).ToLowerInvariant();
    var contentType = ext switch
    {
        ".mp4" => "video/mp4",
        ".mp3" => "audio/mpeg",
        ".webm" => "video/webm",
        ".mkv" => "video/x-matroska",
        _ => "application/octet-stream"
    };

    return Results.File(file.Value.FilePath, contentType, file.Value.FileName, enableRangeProcessing: true);
});

app.MapDelete("/api/downloads/{jobId}", (string jobId, VideoDownloadService service) =>
{
    service.DeleteJob(jobId);
    return Results.NoContent();
});

app.Run();

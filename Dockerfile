# Stage 1: Build & Publish .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/VideoDownloader.Web/VideoDownloader.Web.csproj src/VideoDownloader.Web/
RUN dotnet restore src/VideoDownloader.Web/VideoDownloader.Web.csproj

COPY src/VideoDownloader.Web/ src/VideoDownloader.Web/
RUN dotnet publish src/VideoDownloader.Web/VideoDownloader.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime + FFmpeg + yt-dlp
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Cài đặt FFmpeg, curl và yt-dlp bản chính thức mới nhất
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg curl ca-certificates python3 \
    && curl -L https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp -o /usr/local/bin/yt-dlp \
    && chmod a+rx /usr/local/bin/yt-dlp \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV Download__DownloadsDirectory=/app/downloads
EXPOSE 8080
VOLUME ["/app/downloads"]

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "VideoDownloader.Web.dll"]

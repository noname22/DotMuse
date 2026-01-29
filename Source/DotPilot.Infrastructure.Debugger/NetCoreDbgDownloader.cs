using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotPilot.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.Infrastructure.Debugger;

public sealed class NetCoreDbgDownloader
{
    private const string GitHubApiUrl = "https://api.github.com/repos/Samsung/netcoredbg/releases/latest";
    private const string ToolName = "netcoredbg";

    private readonly HttpClient _httpClient;
    private readonly ILogger<NetCoreDbgDownloader> _logger;

    public event EventHandler<ToolDownloadProgressEventArgs>? DownloadProgress;

    public NetCoreDbgDownloader(HttpClient httpClient, ILogger<NetCoreDbgDownloader> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<string> DownloadAndExtractAsync(string destinationDirectory, CancellationToken cancellationToken)
    {
        RaiseProgress(ToolDownloadProgressEventArgs.Checking(ToolName));

        var assetName = PlatformInfo.GetNetCoreDbgAssetName();
        var downloadUrl = await GetDownloadUrlAsync(assetName, cancellationToken);

        var tempFile = Path.GetTempFileName();
        try
        {
            await DownloadWithProgressAsync(downloadUrl, tempFile, cancellationToken);

            RaiseProgress(ToolDownloadProgressEventArgs.Extracting(ToolName));

            if (Directory.Exists(destinationDirectory))
            {
                Directory.Delete(destinationDirectory, recursive: true);
            }

            Directory.CreateDirectory(destinationDirectory);

            if (PlatformInfo.IsZipArchive(assetName))
            {
                await ZipFile.ExtractToDirectoryAsync(tempFile, destinationDirectory, overwriteFiles: true, cancellationToken);
            }
            else
            {
                await using var fileStream = new FileStream(tempFile, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
                await using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
                await TarFile.ExtractToDirectoryAsync(gzipStream, destinationDirectory, overwriteFiles: true, cancellationToken);
            }

            var executablePath = Path.Combine(destinationDirectory, "netcoredbg", PlatformInfo.GetExecutableName());

            if (!OperatingSystem.IsWindows())
            {
                SetExecutablePermission(executablePath);
            }

            RaiseProgress(ToolDownloadProgressEventArgs.Complete(ToolName));

            return executablePath;
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    private async Task<string> GetDownloadUrlAsync(string assetName, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, GitHubApiUrl);
        request.Headers.UserAgent.ParseAdd("DotPilot/1.0");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var release = JsonSerializer.Deserialize<GitHubRelease>(content);

        if (release?.Assets is null)
        {
            throw new InvalidOperationException("Failed to parse GitHub release info");
        }

        var asset = release.Assets.FirstOrDefault(a =>
            a.Name?.Equals(assetName, StringComparison.OrdinalIgnoreCase) == true);

        if (asset?.BrowserDownloadUrl is null)
        {
            throw new InvalidOperationException(
                $"Could not find asset '{assetName}' in the latest netcoredbg release");
        }

        _logger.LogInformation("Found netcoredbg {Version}, downloading {Asset}",
            release.TagName, assetName);

        return asset.BrowserDownloadUrl;
    }

    private async Task DownloadWithProgressAsync(string url, string destinationPath, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("DotPilot/1.0");

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? -1;
        var downloadedBytes = 0L;
        var lastReportedPercentage = -1;

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        var buffer = new byte[81920];
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            downloadedBytes += bytesRead;

            if (totalBytes > 0)
            {
                var percentage = (int)(downloadedBytes * 100 / totalBytes);
                if (percentage != lastReportedPercentage)
                {
                    lastReportedPercentage = percentage;
                    RaiseProgress(ToolDownloadProgressEventArgs.Downloading(ToolName, percentage));
                }
            }
        }
    }

    private static void SetExecutablePermission(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            var fileInfo = new FileInfo(filePath);
            fileInfo.UnixFileMode = fileInfo.UnixFileMode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        }
    }

    private void RaiseProgress(ToolDownloadProgressEventArgs args)
    {
        DownloadProgress?.Invoke(this, args);
    }
}

// GitHub API DTOs - instantiated via JsonSerializer.Deserialize
#pragma warning disable CA1812
internal sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string? TagName { get; set; }

    [JsonPropertyName("assets")]
    public List<GitHubAsset>? Assets { get; set; }
}

internal sealed class GitHubAsset
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("browser_download_url")]
    public string? BrowserDownloadUrl { get; set; }
}
#pragma warning restore CA1812

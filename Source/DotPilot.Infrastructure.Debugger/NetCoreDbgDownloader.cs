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
                ExtractZip(tempFile, destinationDirectory);
            }
            else
            {
                await ExtractTarGzAsync(tempFile, destinationDirectory, cancellationToken);
            }

            var executablePath = Path.Combine(destinationDirectory, PlatformInfo.GetExecutableName());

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

    private static void ExtractZip(string zipPath, string destinationDirectory)
    {
        using var archive = ZipFile.OpenRead(zipPath);

        // The zip usually contains a top-level directory like "netcoredbg"
        // We want to extract contents directly to destinationDirectory
        var topLevelPrefix = FindTopLevelDirectory(archive);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue; // Skip directories
            }

            var relativePath = entry.FullName;
            if (topLevelPrefix is not null && relativePath.StartsWith(topLevelPrefix, StringComparison.OrdinalIgnoreCase))
            {
                relativePath = relativePath[topLevelPrefix.Length..];
            }

            var destinationPath = Path.Combine(destinationDirectory, relativePath);
            var destinationDir = Path.GetDirectoryName(destinationPath);

            if (destinationDir is not null && !Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }

    private static string? FindTopLevelDirectory(ZipArchive archive)
    {
        var first = archive.Entries.FirstOrDefault();
        if (first is null) return null;

        var separatorIndex = first.FullName.IndexOf('/');
        if (separatorIndex < 0)
        {
            separatorIndex = first.FullName.IndexOf('\\');
        }

        if (separatorIndex > 0)
        {
            var prefix = first.FullName[..(separatorIndex + 1)];
            if (archive.Entries.All(e => e.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                return prefix;
            }
        }

        return null;
    }

    private static async Task ExtractTarGzAsync(string tarGzPath, string destinationDirectory, CancellationToken cancellationToken)
    {
        await using var fileStream = new FileStream(tarGzPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        await using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);

        // Read into a memory stream first since TarReader needs seekable stream for some operations
        using var memoryStream = new MemoryStream();
        await gzipStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        using var tarReader = new TarReader(memoryStream);

        // Find the top-level directory prefix
        string? topLevelPrefix = null;
        var entries = new List<(TarEntry Entry, byte[] Data)>();

        while (await tarReader.GetNextEntryAsync(cancellationToken: cancellationToken) is { } entry)
        {
            if (topLevelPrefix is null && entry.Name.Contains('/'))
            {
                var separatorIndex = entry.Name.IndexOf('/');
                topLevelPrefix = entry.Name[..(separatorIndex + 1)];
            }

            if (entry.DataStream is not null)
            {
                using var entryMemoryStream = new MemoryStream();
                await entry.DataStream.CopyToAsync(entryMemoryStream, cancellationToken);
                entries.Add((entry, entryMemoryStream.ToArray()));
            }
            else
            {
                entries.Add((entry, []));
            }
        }

        foreach (var (entry, data) in entries)
        {
            var relativePath = entry.Name;
            if (topLevelPrefix is not null && relativePath.StartsWith(topLevelPrefix, StringComparison.Ordinal))
            {
                relativePath = relativePath[topLevelPrefix.Length..];
            }

            if (string.IsNullOrEmpty(relativePath))
            {
                continue;
            }

            var destinationPath = Path.Combine(destinationDirectory, relativePath);

            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    Directory.CreateDirectory(destinationPath);
                    break;

                case TarEntryType.RegularFile:
                    var destinationDir = Path.GetDirectoryName(destinationPath);
                    if (destinationDir is not null && !Directory.Exists(destinationDir))
                    {
                        Directory.CreateDirectory(destinationDir);
                    }

                    await File.WriteAllBytesAsync(destinationPath, data, cancellationToken);
                    break;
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

// GitHub API DTOs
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

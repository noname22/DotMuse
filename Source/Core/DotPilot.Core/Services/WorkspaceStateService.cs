using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Core.Services;

public sealed class WorkspaceStateService : IWorkspaceStateService, IDisposable
{
    private const int SaveIntervalMinutes = 5;
    private const string OpenDocumentsFileName = "openDocuments.json";

    private string? _currentSolutionPath;
    private Func<IEnumerable<string>>? _getOpenDocumentPaths;
    private CancellationTokenSource? _timerCts;

    public string GetWorkspaceDirectory(string solutionPath)
    {
        var fullPath = Path.GetFullPath(solutionPath);
        var solutionName = Path.GetFileNameWithoutExtension(fullPath);
        var hash = ComputeHash(fullPath);
        return Path.Combine(Paths.WorkspacesDirectory, $"{solutionName}.{hash}");
    }

    public async Task<WorkspaceState> LoadStateAsync(string solutionPath, CancellationToken cancellationToken = default)
    {
        var workspaceDir = GetWorkspaceDirectory(solutionPath);
        var filePath = Path.Combine(workspaceDir, OpenDocumentsFileName);

        if (!File.Exists(filePath))
            return new WorkspaceState([]);

        try
        {
            await using var stream = File.OpenRead(filePath);
            var data = await JsonSerializer.DeserializeAsync<OpenDocumentsData>(stream, cancellationToken: cancellationToken);

            if (data?.OpenDocuments is null)
                return new WorkspaceState([]);

            var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            var absolutePaths = data.OpenDocuments
                .Select(relativePath => ToAbsolutePath(relativePath, solutionDir))
                .Where(File.Exists)
                .ToList();

            return new WorkspaceState(absolutePaths);
        }
        catch (JsonException)
        {
            return new WorkspaceState([]);
        }
    }

    public void StartTracking(string solutionPath, Func<IEnumerable<string>> getOpenDocumentPaths)
    {
        _ = StopTrackingAsync();

        _currentSolutionPath = solutionPath;
        _getOpenDocumentPaths = getOpenDocumentPaths;
        _timerCts = new CancellationTokenSource();

        _ = RunPeriodicSaveAsync(_timerCts.Token);
    }

    public async Task StopTrackingAsync()
    {
        if (_currentSolutionPath is null)
            return;

        _timerCts?.Cancel();

        var paths = _getOpenDocumentPaths?.Invoke() ?? [];
        await SaveImmediateAsync(_currentSolutionPath, paths);

        _timerCts?.Dispose();
        _timerCts = null;
        _currentSolutionPath = null;
        _getOpenDocumentPaths = null;
    }

    public async Task SaveImmediateAsync(string solutionPath, IEnumerable<string> openDocumentPaths, CancellationToken cancellationToken = default)
    {
        var workspaceDir = GetWorkspaceDirectory(solutionPath);
        Directory.CreateDirectory(workspaceDir);

        var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
        var relativePaths = openDocumentPaths
            .Select(absolutePath => ToRelativePath(absolutePath, solutionDir))
            .ToList();

        var data = new OpenDocumentsData
        {
            Version = 1,
            OpenDocuments = relativePaths,
            LastModified = DateTime.UtcNow
        };

        var filePath = Path.Combine(workspaceDir, OpenDocumentsFileName);
        await using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, data, JsonOptions, cancellationToken);
    }

    public void Dispose()
    {
        _ = StopTrackingAsync();
    }

    private async Task RunPeriodicSaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(SaveIntervalMinutes));
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (_currentSolutionPath is not null && _getOpenDocumentPaths is not null)
                {
                    await SaveImmediateAsync(_currentSolutionPath, _getOpenDocumentPaths());
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static string ComputeHash(string fullPath)
    {
        var pathBytes = Encoding.UTF8.GetBytes(fullPath);
        var hashBytes = SHA256.HashData(pathBytes);

        Span<byte> truncated = stackalloc byte[15];
        hashBytes.AsSpan(0, 15).CopyTo(truncated);

        Span<char> base64 = stackalloc char[20];
        Base64Url.EncodeToChars(truncated, base64, out _, out var charsWritten);
        return new string(base64[..charsWritten]);
    }

    private static string ToRelativePath(string absolutePath, string solutionDir)
        => Path.GetRelativePath(solutionDir, absolutePath);

    private static string ToAbsolutePath(string relativePath, string solutionDir)
        => Path.GetFullPath(Path.Combine(solutionDir, relativePath));

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private sealed class OpenDocumentsData
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("openDocuments")]
        public List<string> OpenDocuments { get; set; } = [];

        [JsonPropertyName("lastModified")]
        public DateTime LastModified { get; set; }
    }
}

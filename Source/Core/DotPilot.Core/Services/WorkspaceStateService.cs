using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DotPilot.Core.Abstractions;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Core.Services;

public sealed class WorkspaceStateService : IWorkspaceStateService, IDisposable
{
    private const int SaveIntervalMinutes = 5;
    private const string OpenDocumentsFileName = "open-documents.json";

    private string? _currentSolutionPath;
    private Func<IEnumerable<DocumentState>>? _getDocumentStates;
    private Func<IEnumerable<string>>? _getOpenWindows;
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
            return new WorkspaceState([], []);

        try
        {
            await using var stream = File.OpenRead(filePath);
            var urls = await JsonSerializer.DeserializeAsync<List<string>>(stream, cancellationToken: cancellationToken);

            if (urls is null)
                return new WorkspaceState([], []);

            var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            var documentStates = urls
                .Select(url => DotPilotUri.TryParse(url, out var uri) ? uri : null)
                .Where(uri => uri?.Kind == DotPilotUriKind.SolutionFile)
                .Select(uri => new DocumentState(
                    ToAbsolutePath(uri!.Path, solutionDir),
                    uri.CaretLine,
                    uri.CaretColumn,
                    uri.ScrollVerticalOffset,
                    uri.ScrollHorizontalOffset))
                .Where(ds => File.Exists(ds.FilePath))
                .ToList();

            var openWindows = urls
                .Select(url => DotPilotUri.TryParse(url, out var uri) ? uri : null)
                .Where(uri => uri?.Kind == DotPilotUriKind.Window)
                .Select(uri => uri!.Path)
                .ToList();

            return new WorkspaceState(documentStates, openWindows);
        }
        catch (JsonException)
        {
            return new WorkspaceState([], []);
        }
    }

    public void StartTracking(
        string solutionPath,
        Func<IEnumerable<DocumentState>> getDocumentStates,
        Func<IEnumerable<string>> getOpenWindows)
    {
        _ = StopTrackingAsync();

        _currentSolutionPath = solutionPath;
        _getDocumentStates = getDocumentStates;
        _getOpenWindows = getOpenWindows;
        _timerCts = new CancellationTokenSource();

        _ = RunPeriodicSaveAsync(_timerCts.Token);
    }

    public async Task StopTrackingAsync()
    {
        if (_currentSolutionPath is null)
            return;

        _timerCts?.Cancel();

        var states = _getDocumentStates?.Invoke() ?? [];
        var windows = _getOpenWindows?.Invoke() ?? [];
        await SaveImmediateAsync(_currentSolutionPath, states, windows);

        _timerCts?.Dispose();
        _timerCts = null;
        _currentSolutionPath = null;
        _getDocumentStates = null;
        _getOpenWindows = null;
    }

    public async Task SaveImmediateAsync(
        string solutionPath,
        IEnumerable<DocumentState> documentStates,
        IEnumerable<string> openWindows,
        CancellationToken cancellationToken = default)
    {
        var workspaceDir = GetWorkspaceDirectory(solutionPath);
        Directory.CreateDirectory(workspaceDir);

        var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
        var fileUrls = documentStates
            .Select(ds => DotPilotUri.SolutionFile(
                ToRelativePath(ds.FilePath, solutionDir),
                ds.CaretLine,
                ds.CaretColumn,
                ds.ScrollVerticalOffset,
                ds.ScrollHorizontalOffset).ToString());
        var windowUrls = openWindows
            .Select(name => DotPilotUri.Window(name).ToString());
        var urls = fileUrls.Concat(windowUrls).ToList();

        var filePath = Path.Combine(workspaceDir, OpenDocumentsFileName);
        await using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, urls, JsonOptions, cancellationToken);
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
                if (_currentSolutionPath is not null && _getDocumentStates is not null && _getOpenWindows is not null)
                {
                    await SaveImmediateAsync(_currentSolutionPath, _getDocumentStates(), _getOpenWindows());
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
        WriteIndented = true
    };
}

using System.Buffers.Text;
using System.Diagnostics;
using System.IO.Abstractions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;

namespace DotPilot.Services;

public sealed class WorkspaceStateService : IWorkspaceStateService, IDisposable
{
    private const int SaveIntervalMinutes = 5;
    private const string OpenDocumentsFileName = "open-documents.json";

    private readonly IFileSystem _fs;
    private readonly IPathService _paths;
    private string? _currentSolutionPath;
    private Func<IEnumerable<DocumentState>>? _getDocumentStates;
    private Func<IEnumerable<string>>? _getOpenWindows;
    private Func<ActiveItemState>? _getActiveItem;
    private CancellationTokenSource? _timerCts;
    private bool _isStopping;

    public WorkspaceStateService(IFileSystem fs, IPathService paths)
    {
        _fs = fs;
        _paths = paths;
    }

    public string GetWorkspaceDirectory(string solutionPath)
    {
        var fullPath = Path.GetFullPath(solutionPath);
        var solutionName = Path.GetFileNameWithoutExtension(fullPath);
        var hash = ComputeHash(fullPath);
        return Path.Combine(_paths.WorkspacesDirectory, $"{solutionName}.{hash}");
    }

    public async Task<WorkspaceState> LoadStateAsync(string solutionPath, CancellationToken cancellationToken = default)
    {
        var workspaceDir = GetWorkspaceDirectory(solutionPath);
        var filePath = Path.Combine(workspaceDir, OpenDocumentsFileName);

        if (!_fs.File.Exists(filePath))
            return new WorkspaceState([], [], null);

        try
        {
            await using var stream = _fs.File.OpenRead(filePath);
            var dto = await JsonSerializer.DeserializeAsync<WorkspaceStateDto>(stream, cancellationToken: cancellationToken);

            if (dto is null)
                return new WorkspaceState([], [], null);

            var urls = dto.OpenItems;
            var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            var documentStates = urls
                .Select(url => DotPilotUri.TryParse(url, out var uri) ? uri : null)
                .Where(uri => uri?.Kind == DotPilotUriKind.SolutionFile)
                .Select(uri => new DocumentState(
                    ToAbsolutePath(uri!.Path, solutionDir),
                    uri.CaretLine,
                    uri.CaretColumn,
                    uri.ScrollLine,
                    uri.ScrollColumn))
                .Where(ds => _fs.File.Exists(ds.FilePath))
                .ToList();

            var openWindows = urls
                .Select(url => DotPilotUri.TryParse(url, out var uri) ? uri : null)
                .Where(uri => uri?.Kind == DotPilotUriKind.Window)
                .Select(uri => uri!.Path)
                .ToList();

            return new WorkspaceState(documentStates, openWindows, dto.ActiveItem);
        }
        catch (JsonException)
        {
            return new WorkspaceState([], [], null);
        }
    }

    public void StartTracking(
        string solutionPath,
        Func<IEnumerable<DocumentState>> getDocumentStates,
        Func<IEnumerable<string>> getOpenWindows,
        Func<ActiveItemState> getActiveItem)
    {
        _ = StopTrackingAsync();

        _currentSolutionPath = solutionPath;
        _getDocumentStates = getDocumentStates;
        _getOpenWindows = getOpenWindows;
        _getActiveItem = getActiveItem;
        _timerCts = new CancellationTokenSource();

        _ = RunPeriodicSaveAsync(_timerCts.Token);
    }

    public async Task StopTrackingAsync()
    {
        if (_currentSolutionPath is null || _isStopping)
            return;

        _isStopping = true;
        try
        {
            if (_timerCts is not null)
                await _timerCts.CancelAsync();

            var states = _getDocumentStates?.Invoke() ?? [];
            var windows = _getOpenWindows?.Invoke() ?? [];
            var activeItem = _getActiveItem?.Invoke() ?? ActiveItemState.None;
            await SaveImmediateAsync(_currentSolutionPath, states, windows, activeItem);

            _timerCts?.Dispose();
            _timerCts = null;
            _currentSolutionPath = null;
            _getDocumentStates = null;
            _getOpenWindows = null;
            _getActiveItem = null;
        }
        finally
        {
            _isStopping = false;
        }
    }

    public async Task SaveImmediateAsync(
        string solutionPath,
        IEnumerable<DocumentState> documentStates,
        IEnumerable<string> openWindows,
        ActiveItemState activeItem,
        CancellationToken cancellationToken = default)
    {
        var workspaceDir = GetWorkspaceDirectory(solutionPath);
        _fs.Directory.CreateDirectory(workspaceDir);

        var solutionDir = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
        var fileUrls = documentStates
            .Select(ds => DotPilotUri.SolutionFile(
                ToRelativePath(ds.FilePath, solutionDir),
                ds.CaretLine,
                ds.CaretColumn,
                ds.ScrollLine,
                ds.ScrollColumn).ToString());
        var windowUrls = openWindows
            .Select(name => DotPilotUri.Window(name).ToString());

        var dto = new WorkspaceStateDto
        {
            OpenItems = fileUrls.Concat(windowUrls).ToList(),
            ActiveItem = ToActiveItemUri(activeItem, solutionDir)
        };

        var filePath = Path.Combine(workspaceDir, OpenDocumentsFileName);
        Debug.WriteLine("Saving workspace state");
        await using var stream = _fs.File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, dto, JsonOptions, cancellationToken);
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
                    await SaveImmediateAsync(_currentSolutionPath, _getDocumentStates(), _getOpenWindows(), _getActiveItem?.Invoke() ?? ActiveItemState.None, cancellationToken);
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

    private static string? ToActiveItemUri(ActiveItemState activeItem, string solutionDir)
    {
        if (activeItem.FilePath is not null)
            return DotPilotUri.SolutionFile(ToRelativePath(activeItem.FilePath, solutionDir)).ToString();

        if (activeItem.WindowName is not null)
            return DotPilotUri.Window(activeItem.WindowName).ToString();

        return null;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private sealed class WorkspaceStateDto
    {
        public List<string> OpenItems { get; set; } = [];
        public string? ActiveItem { get; set; }
    }
}

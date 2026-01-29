using System.Diagnostics;
using System.Text;
using DotPilot.Infrastructure.Build.Sarif;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using Microsoft.Extensions.Logging;

namespace DotPilot.Infrastructure.Build;

public class BuildService : IBuildService, IDisposable
{
    private readonly ISolutionService _solutionService;
    private readonly IMessenger _messenger;
    private readonly ILogger<BuildService> _logger;
    private readonly IProcessRunner _processRunner;
    private CancellationTokenSource? _currentBuildCts;
    private IProcessHandle? _currentProcess;
    private bool _disposed;

    public bool IsBuilding => _currentProcess is not null && !_currentProcess.HasExited;

    public BuildService(
        ISolutionService solutionService,
        IMessenger messenger,
        ILogger<BuildService> logger,
        IProcessRunner processRunner)
    {
        _solutionService = solutionService;
        _messenger = messenger;
        _logger = logger;
        _processRunner = processRunner;
    }

    public Task<BuildResult> BuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build", configuration, platform, cancellationToken);
    }

    public Task<BuildResult> BuildProjectAsync(string projectPath, string? configuration = null, string? platform = null, CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build", configuration, platform, cancellationToken, projectPath);
    }

    public Task<BuildResult> RebuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build --no-incremental", configuration, platform, cancellationToken);
    }

    public Task<BuildResult> CleanSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("clean", configuration, platform, cancellationToken);
    }

    public async Task<BuildResult> PublishSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default)
    {
        // Build first to get proper diagnostics (SARIF has issues with multi-project solutions on publish)
        var buildResult = await ExecuteBuildAsync("build", configuration, platform, cancellationToken);
        if (!buildResult.Success)
        {
            return buildResult;
        }

        // If build succeeded, publish without rebuilding
        return await ExecuteBuildAsync("publish --no-build", configuration, platform, cancellationToken);
    }

    public void CancelBuild()
    {
        _currentBuildCts?.Cancel();
        try
        {
            _currentProcess?.Kill();
        }
        catch
        {
            // Process may have already exited
        }
    }

    private async Task<BuildResult> ExecuteBuildAsync(
        string command,
        string? configuration,
        string? platform,
        CancellationToken cancellationToken,
        string? projectPath = null)
    {
        var solutionPath = projectPath ?? _solutionService.CurrentSolution?.FilePath;
        if (solutionPath is null)
        {
            return new BuildResult(false, [], TimeSpan.Zero, "No solution loaded");
        }

        _currentBuildCts?.Dispose();
        _currentBuildCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _currentBuildCts.Token;

        _messenger.Send(new BuildStartedMessage(solutionPath, command));

        var stopwatch = Stopwatch.StartNew();
        var outputBuilder = new StringBuilder();

        var isBuildCommand = command.StartsWith("build", StringComparison.Ordinal);
        var sarifPath = isBuildCommand ? Path.GetTempFileName() : null;
        // Comma must be percent-encoded as %2C to prevent MSBuild from treating version as a separate property
        var errorLogArg = sarifPath is not null ? $" -p:ErrorLog={sarifPath}%2Cversion=2.1" : "";
        var configArg = !string.IsNullOrEmpty(configuration) ? $" -c {configuration}" : "";
        var platformArg = !string.IsNullOrEmpty(platform) ? $" -p:Platform=\"{platform}\"" : "";
        var workingDirectory = Path.GetDirectoryName(solutionPath);

        var diagnostics = new List<DiagnosticInfo>();
        var exitCode = -1;

        try
        {
            _currentProcess = _processRunner.Start(
                "dotnet",
                $"{command} \"{solutionPath}\" --nologo{configArg}{platformArg}{errorLogArg}",
                workingDirectory,
                line => { outputBuilder.AppendLine(line); _messenger.Send(new BuildOutputMessage(line, false)); },
                line => { outputBuilder.AppendLine(line); _messenger.Send(new BuildOutputMessage(line, true)); });

            await _currentProcess.WaitForExitAsync(token);
            exitCode = _currentProcess.ExitCode;

            if (sarifPath is not null && File.Exists(sarifPath))
            {
                try
                {
                    diagnostics = await SarifParser.ParseAsync(sarifPath, workingDirectory, _logger, token);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to parse SARIF");
                }
            }
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogInformation(ex, "Build cancelled");
        }
        finally
        {
            if (sarifPath is not null && File.Exists(sarifPath))
            {
                try
                {
                    File.Delete(sarifPath);
                }
                catch
                {
                    // Ignore cleanup errors
                }
            }

            _currentProcess?.Dispose();
            _currentProcess = null;
            _currentBuildCts = null;
        }

        stopwatch.Stop();

        var success = exitCode == 0 && !diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
        var result = new BuildResult(success, diagnostics, stopwatch.Elapsed, outputBuilder.ToString());

        _messenger.Send(new BuildCompletedMessage(result, command));

        return result;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;
        _disposed = true;

        if (disposing)
        {
            _currentBuildCts?.Dispose();
            _currentProcess?.Dispose();
        }
    }
}

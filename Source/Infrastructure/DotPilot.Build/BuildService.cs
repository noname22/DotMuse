using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.Build;

public partial class BuildService : IBuildService
{
    private readonly ISolutionService _solutionService;
    private readonly ILogger<BuildService> _logger;
    private CancellationTokenSource? _currentBuildCts;
    private Process? _currentProcess;

    public bool IsBuilding => _currentProcess is not null && !_currentProcess.HasExited;

    public event EventHandler<BuildStartedEventArgs>? BuildStarted;
    public event EventHandler<BuildCompletedEventArgs>? BuildCompleted;
    public event EventHandler<BuildOutputEventArgs>? BuildOutput;
    public event EventHandler<DiagnosticReceivedEventArgs>? DiagnosticReceived;

    public BuildService(ISolutionService solutionService, ILogger<BuildService> logger)
    {
        _solutionService = solutionService;
        _logger = logger;
    }

    public Task<BuildResult> BuildSolutionAsync(CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build", cancellationToken);
    }

    public Task<BuildResult> BuildProjectAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build", cancellationToken, projectPath);
    }

    public Task<BuildResult> RebuildSolutionAsync(CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("build --no-incremental", cancellationToken);
    }

    public Task<BuildResult> CleanSolutionAsync(CancellationToken cancellationToken = default)
    {
        return ExecuteBuildAsync("clean", cancellationToken);
    }

    public void CancelBuild()
    {
        _currentBuildCts?.Cancel();
        try
        {
            _currentProcess?.Kill(entireProcessTree: true);
        }
        catch
        {
            // Process may have already exited
        }
    }

    private async Task<BuildResult> ExecuteBuildAsync(
        string command,
        CancellationToken cancellationToken,
        string? projectPath = null)
    {
        var solutionPath = projectPath ?? _solutionService.CurrentSolution?.FilePath;
        if (solutionPath is null)
        {
            return new BuildResult(false, [], TimeSpan.Zero, "No solution loaded");
        }

        _currentBuildCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _currentBuildCts.Token;

        BuildStarted?.Invoke(this, new BuildStartedEventArgs(solutionPath));

        var stopwatch = Stopwatch.StartNew();
        var outputBuilder = new StringBuilder();
        var diagnostics = new HashSet<DiagnosticInfo>();

        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"{command} \"{solutionPath}\" --nologo",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(solutionPath)
        };

        _currentProcess = new Process { StartInfo = startInfo };

        _currentProcess.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            outputBuilder.AppendLine(e.Data);
            BuildOutput?.Invoke(this, new BuildOutputEventArgs(e.Data));

            var diagnostic = ParseDiagnostic(e.Data);
            if (diagnostic is not null && diagnostics.Add(diagnostic))
            {
                DiagnosticReceived?.Invoke(this, new DiagnosticReceivedEventArgs(diagnostic));
            }
        };

        _currentProcess.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            outputBuilder.AppendLine(e.Data);
            BuildOutput?.Invoke(this, new BuildOutputEventArgs(e.Data, isError: true));

            var diagnostic = ParseDiagnostic(e.Data);
            if (diagnostic is not null && diagnostics.Add(diagnostic))
            {
                DiagnosticReceived?.Invoke(this, new DiagnosticReceivedEventArgs(diagnostic));
            }
        };

        try
        {
            _currentProcess.Start();
            _currentProcess.BeginOutputReadLine();
            _currentProcess.BeginErrorReadLine();

            await _currentProcess.WaitForExitAsync(token);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Build cancelled");
        }
        finally
        {
            _currentProcess.Dispose();
            _currentProcess = null;
            _currentBuildCts = null;
        }

        stopwatch.Stop();

        var diagnosticList = diagnostics.ToList();
        var success = !diagnosticList.Any(d => d.Severity == DiagnosticSeverity.Error);
        var result = new BuildResult(success, diagnosticList, stopwatch.Elapsed, outputBuilder.ToString());

        BuildCompleted?.Invoke(this, new BuildCompletedEventArgs(result));

        return result;
    }

    private static DiagnosticInfo? ParseDiagnostic(string line)
    {
        var match = DiagnosticPattern().Match(line);
        if (!match.Success) return null;

        var filePath = match.Groups["file"].Value;
        var lineNumber = int.TryParse(match.Groups["line"].Value, out var l) ? l : 1;
        var column = int.TryParse(match.Groups["column"].Value, out var c) ? c : 1;
        var severityStr = match.Groups["severity"].Value.ToLowerInvariant();
        var code = match.Groups["code"].Value;
        var message = match.Groups["message"].Value;
        var projectPath = match.Groups["project"].Value;

        var severity = severityStr switch
        {
            "error" => DiagnosticSeverity.Error,
            "warning" => DiagnosticSeverity.Warning,
            _ => DiagnosticSeverity.Info
        };

        var projectName = string.IsNullOrEmpty(projectPath)
            ? null
            : Path.GetFileNameWithoutExtension(projectPath);

        return new DiagnosticInfo(
            code,
            message,
            severity,
            filePath,
            lineNumber,
            column,
            lineNumber,
            column,
            projectName,
            line);
    }

    [GeneratedRegex(@"(?<file>[^(]+)\((?<line>\d+),(?<column>\d+)\):\s*(?<severity>error|warning)\s+(?<code>\w+):\s*(?<message>.+?)\s*(?:\[(?<project>[^\]]+)\])?$")]
    private static partial Regex DiagnosticPattern();
}

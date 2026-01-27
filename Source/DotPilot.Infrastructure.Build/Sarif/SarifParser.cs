using DotPilot.Abstractions.Models;
using Microsoft.CodeAnalysis.Sarif;
using Microsoft.Extensions.Logging;

namespace DotPilot.Infrastructure.Build.Sarif;

internal static class SarifParser
{
    public static Task<List<DiagnosticInfo>> ParseAsync(
        string sarifPath,
        string? workingDirectory,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var log = SarifLog.Load(sarifPath);
        var diagnostics = new List<DiagnosticInfo>();

        if (log?.Runs is null || log.Runs.Count == 0)
        {
            return Task.FromResult(diagnostics);
        }

        foreach (var run in log.Runs)
        {
            if (run.Results is null || run.Results.Count == 0)
            {
                continue;
            }

            foreach (var result in run.Results)
            {
                var diagnostic = ConvertToDiagnostic(result, workingDirectory);
                if (diagnostic is not null)
                {
                    logger.LogDebug(
                        "SARIF diagnostic: {Severity} {RuleId} in {File} - {Message}",
                        diagnostic.Severity,
                        diagnostic.Id,
                        diagnostic.FilePath,
                        diagnostic.Message);
                    diagnostics.Add(diagnostic);
                }
            }
        }

        return Task.FromResult(diagnostics);
    }

    private static DiagnosticInfo? ConvertToDiagnostic(Result result, string? workingDirectory)
    {
        var message = result.Message?.Text;
        if (result.RuleId is null || message is null)
        {
            return null;
        }

        var location = result.Locations?.FirstOrDefault();
        var physicalLocation = location?.PhysicalLocation;
        var region = physicalLocation?.Region;

        if (physicalLocation?.ArtifactLocation?.Uri is null || region is null)
        {
            return null;
        }

        var filePath = ResolveFilePath(physicalLocation.ArtifactLocation.Uri, workingDirectory);
        if (filePath is null)
        {
            return null;
        }

        var severity = MapSeverity(result.Level);

        return new DiagnosticInfo(
            result.RuleId,
            message,
            severity,
            filePath,
            region.StartLine,
            region.StartColumn,
            region.EndLine,
            region.EndColumn,
            ProjectName: null,
            OriginalLine: null,
            Source: DiagnosticSource.Build);
    }

    private static string? ResolveFilePath(Uri uri, string? workingDirectory)
    {
        if (uri.IsAbsoluteUri && uri.IsFile)
        {
            return uri.LocalPath;
        }

        var path = uri.OriginalString;

        if (Path.IsPathRooted(path))
        {
            return path;
        }

        if (workingDirectory is not null)
        {
            return Path.GetFullPath(Path.Combine(workingDirectory, path));
        }

        return path;
    }

    private static DiagnosticSeverity MapSeverity(FailureLevel level)
    {
        return level switch
        {
            FailureLevel.Error => DiagnosticSeverity.Error,
            FailureLevel.Warning => DiagnosticSeverity.Warning,
            FailureLevel.Note => DiagnosticSeverity.Info,
            _ => DiagnosticSeverity.Info
        };
    }
}

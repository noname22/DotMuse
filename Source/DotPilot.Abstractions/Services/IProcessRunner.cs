namespace DotPilot.Abstractions.Services;

public interface IProcessRunner
{
    IProcessHandle Start(
        string fileName,
        string arguments,
        string? workingDirectory,
        Action<string>? onOutput,
        Action<string>? onError);

    void RevealInFileManager(string path);
}

public interface IProcessHandle : IDisposable
{
    bool HasExited { get; }
    int ExitCode { get; }
    Task WaitForExitAsync(CancellationToken cancellationToken);
    void Kill();
}

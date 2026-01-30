using System.Diagnostics;
using DotPilot.Abstractions.Services;

namespace DotPilot.Infrastructure.Build;

public sealed class ProcessRunner : IProcessRunner
{
    public IProcessHandle Start(
        string fileName,
        string arguments,
        string? workingDirectory,
        Action<string>? onOutput,
        Action<string>? onError)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory
        };

        var process = new Process { StartInfo = startInfo };

        if (onOutput is not null)
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) onOutput(e.Data); };

        if (onError is not null)
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) onError(e.Data); };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        return new ProcessHandle(process);
    }

    public void RevealInFileManager(string path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        var isFile = File.Exists(path);
        var isDirectory = Directory.Exists(path);

        if (!isFile && !isDirectory)
            return;

        if (OperatingSystem.IsWindows())
        {
            if (isFile)
                Process.Start("explorer.exe", $"/select,\"{path}\"");
            else
                Process.Start("explorer.exe", $"\"{path}\"");
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (isFile)
                Process.Start("open", $"-R \"{path}\"");
            else
                Process.Start("open", $"\"{path}\"");
        }
        else if (OperatingSystem.IsLinux())
        {
            if (isFile)
            {
                var uri = new Uri(path).AbsoluteUri;
                Process.Start(new ProcessStartInfo
                {
                    FileName = "dbus-send",
                    Arguments = $"--session --dest=org.freedesktop.FileManager1 --type=method_call " +
                                $"/org/freedesktop/FileManager1 org.freedesktop.FileManager1.ShowItems " +
                                $"array:string:\"{uri}\" string:\"\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
        }
    }
}

public sealed class ProcessHandle : IProcessHandle
{
    private readonly Process _process;

    public ProcessHandle(Process process) => _process = process;

    public bool HasExited => _process.HasExited;
    public int ExitCode => _process.ExitCode;
    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);
    public void Kill() => _process.Kill(entireProcessTree: true);
    public void Dispose() => _process.Dispose();
}

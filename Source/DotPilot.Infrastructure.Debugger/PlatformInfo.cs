using System.Runtime.InteropServices;

namespace DotPilot.Infrastructure.Debugger;

/// <summary>
/// Provides platform detection and maps OS/architecture to GitHub release asset names.
/// </summary>
public static class PlatformInfo
{
    public static string GetNetCoreDbgAssetName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "netcoredbg-win64.zip";
        }

        if (OperatingSystem.IsMacOS())
        {
            // ARM64 Macs run via Rosetta 2
            return "netcoredbg-osx-amd64.tar.gz";
        }

        if (OperatingSystem.IsLinux())
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => "netcoredbg-linux-arm64.tar.gz",
                _ => "netcoredbg-linux-amd64.tar.gz"
            };
        }

        throw new PlatformNotSupportedException(
            $"Unsupported platform: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})");
    }

    public static bool IsZipArchive(string assetName) =>
        assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    public static string GetExecutableName() =>
        OperatingSystem.IsWindows() ? "netcoredbg.exe" : "netcoredbg";
}

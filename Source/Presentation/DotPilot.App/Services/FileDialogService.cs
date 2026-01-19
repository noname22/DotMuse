using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.App.Services;

public class FileDialogService : IFileDialogService
{
    public async Task<string?> OpenSolutionFileAsync()
    {
        var topLevel = GetTopLevel();
        if (topLevel is null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Solution File",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Solution Files")
                {
                    Patterns = ["*.sln", "*.slnx"]
                }
            ]
        });

        if (files.Count == 0)
            return null;

        return files[0].Path.LocalPath;
    }

    public async Task<string?> OpenProjectFileAsync()
    {
        var topLevel = GetTopLevel();
        if (topLevel is null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Add Existing Project",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("C# Project Files")
                {
                    Patterns = ["*.csproj"]
                }
            ]
        });

        if (files.Count == 0)
            return null;

        return files[0].Path.LocalPath;
    }

    private static TopLevel? GetTopLevel()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            return desktop.MainWindow;
        }

        return null;
    }
}

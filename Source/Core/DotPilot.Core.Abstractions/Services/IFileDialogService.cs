namespace DotPilot.Core.Abstractions.Services;

public interface IFileDialogService
{
    Task<string?> OpenSolutionFileAsync();
    Task<string?> OpenProjectFileAsync();
}

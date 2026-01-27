namespace DotPilot.Abstractions.Services;

public interface IFileDialogService
{
    Task<string?> OpenSolutionFileAsync();
    Task<string?> OpenProjectFileAsync();
}

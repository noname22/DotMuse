namespace DotPilot.Core.Abstractions.Services;

public sealed record NavigationHistoryEntry(string FilePath, int Line, int Column);

public interface INavigationHistoryService
{
    bool CanGoBack { get; }
    bool CanGoForward { get; }

    void RecordNavigation(NavigationHistoryEntry currentLocation);
    NavigationHistoryEntry? GoBack(NavigationHistoryEntry currentLocation);
    NavigationHistoryEntry? GoForward(NavigationHistoryEntry currentLocation);
    void Clear();
}

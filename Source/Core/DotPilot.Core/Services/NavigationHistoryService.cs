using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Core.Services;

public sealed class NavigationHistoryService : INavigationHistoryService
{
    private const int MaxHistorySize = 100;

    private readonly Stack<NavigationHistoryEntry> _backStack = new();
    private readonly Stack<NavigationHistoryEntry> _forwardStack = new();

    public bool CanGoBack => _backStack.Count > 0;
    public bool CanGoForward => _forwardStack.Count > 0;

    public void RecordNavigation(NavigationHistoryEntry currentLocation)
    {
        _backStack.Push(currentLocation);
        _forwardStack.Clear();
        TrimStack(_backStack);
    }

    public NavigationHistoryEntry? GoBack(NavigationHistoryEntry currentLocation)
    {
        if (_backStack.Count == 0) return null;
        _forwardStack.Push(currentLocation);
        return _backStack.Pop();
    }

    public NavigationHistoryEntry? GoForward(NavigationHistoryEntry currentLocation)
    {
        if (_forwardStack.Count == 0) return null;
        _backStack.Push(currentLocation);
        return _forwardStack.Pop();
    }

    public void Clear()
    {
        _backStack.Clear();
        _forwardStack.Clear();
    }

    private static void TrimStack(Stack<NavigationHistoryEntry> stack)
    {
        if (stack.Count > MaxHistorySize)
        {
            var items = stack.ToArray();
            stack.Clear();
            for (int i = MaxHistorySize - 1; i >= 0; i--)
                stack.Push(items[i]);
        }
    }
}

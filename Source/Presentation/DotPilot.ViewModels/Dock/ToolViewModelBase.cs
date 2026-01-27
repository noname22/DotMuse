using Dock.Model.Avalonia.Controls;

namespace DotPilot.ViewModels.Dock;

public abstract class ToolViewModelBase : Tool
{
    protected ToolViewModelBase()
    {
        CanClose = true;
        CanPin = true;
        CanFloat = true;
    }
}

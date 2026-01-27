using Dock.Model.Avalonia.Controls;

namespace DotPilot.Ui.Presenters.Dock;

public abstract class ToolViewModelBase : Tool
{
    protected ToolViewModelBase()
    {
        CanClose = true;
        CanPin = true;
        CanFloat = true;
    }
}

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using DotPilot.ViewModels;
using DotPilot.ViewModels.Dock;
using DotPilot.ViewModels.Tools;
using DotPilot.Views.Documents;
using DotPilot.Views.Tools;

namespace DotPilot.Views;

public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        if (param is null) return null;

        Control? view = param switch
        {
            SolutionExplorerToolViewModel => new SolutionExplorerView(),
            ErrorListToolViewModel => new ErrorListView(),
            BuildOutputToolViewModel => new BuildOutputView(),
            DebugOutputToolViewModel => new DebugOutputView(),
            CallStackToolViewModel => new CallStackView(),
            LocalsToolViewModel => new LocalsView(),
            CodeEditorDocumentViewModel => new CodeEditorDocumentView(),
            WelcomeDocumentViewModel => new WelcomeDocumentView(),
            _ => CreateDefaultView(param)
        };

        if (view is not null)
        {
            view.DataContext = param;
        }

        return view;
    }

    private static Control CreateDefaultView(object param)
    {
        var name = param.GetType().FullName!
            .Replace("ViewModel", "View")
            .Replace("DotPilot.ViewModels", "DotPilot.Views");

        var type = Type.GetType(name);

        if (type is not null)
        {
            return (Control)Activator.CreateInstance(type)!;
        }

        return new TextBlock { Text = $"View not found: {name}" };
    }

    public bool Match(object? data)
    {
        return data is ViewModelBase or ToolViewModelBase or DocumentViewModelBase or WelcomeDocumentViewModel;
    }
}

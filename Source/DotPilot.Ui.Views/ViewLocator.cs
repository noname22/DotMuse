using Avalonia.Controls;
using Avalonia.Controls.Templates;
using DotPilot.Ui.Presenters.Dock;
using DotPilot.Ui.Views.Documents;

namespace DotPilot.Ui.Views;

public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        if (param is null) return null;

        Control? view = param switch
        {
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
            .Replace("DotPilot.Ui.Presenters", "DotPilot.Ui.Views");

        var type = Type.GetType(name);

        if (type is not null)
        {
            return (Control)Activator.CreateInstance(type)!;
        }

        return new TextBlock { Text = $"View not found: {name}" };
    }

    public bool Match(object? data)
    {
        return data is DocumentViewModelBase or WelcomeDocumentViewModel;
    }
}

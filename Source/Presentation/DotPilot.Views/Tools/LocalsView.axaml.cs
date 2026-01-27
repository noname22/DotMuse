using Avalonia.Controls;
using Avalonia.Interactivity;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class LocalsView : UserControl, ILocalsView
{
    private string _title = "Locals";
    private string _id = "Locals";

    public event EventHandler<VariableModel>? VariableExpanding;

    public string Title
    {
        get => _title;
        set => _title = value;
    }

    public string Id
    {
        get => _id;
        set => _id = value;
    }

    public bool CanClose => true;
    public bool CanFloat => true;
    public bool CanPin => true;

    public LocalsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (this.FindControl<TreeView>("VariablesTree") is { } tree)
        {
            tree.AddHandler(TreeViewItem.ExpandedEvent, OnItemExpanded, RoutingStrategies.Bubble);
        }
    }

    private async void OnItemExpanded(object? sender, RoutedEventArgs e)
    {
        // Support MVVM pattern (existing)
        if (e.Source is TreeViewItem { DataContext: VariableViewModel variable } &&
            DataContext is LocalsToolViewModel vm)
        {
            await vm.ExpandVariableAsync(variable);
        }
        // Support MVP pattern (new)
        else if (e.Source is TreeViewItem { DataContext: VariableModel variableModel })
        {
            VariableExpanding?.Invoke(this, variableModel);
        }
    }
}

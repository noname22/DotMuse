using Avalonia.Controls;
using Avalonia.Interactivity;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class LocalsView : UserControl
{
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
        if (e.Source is TreeViewItem { DataContext: VariableViewModel variable } &&
            DataContext is LocalsToolViewModel vm)
        {
            await vm.ExpandVariableAsync(variable);
        }
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Views.Tools;

public partial class LocalsView : UserControl, ILocalsView
{
    public event EventHandler<VariableModel>? VariableExpanding;

    public string Title { get; set; } = "Locals";
    public string Id { get; set; } = "Locals";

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

    private void OnItemExpanded(object? sender, RoutedEventArgs e)
    {
        if (e.Source is TreeViewItem { DataContext: VariableModel variableModel })
        {
            VariableExpanding?.Invoke(this, variableModel);
        }
    }
}

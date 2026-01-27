using Avalonia.Controls;
using Avalonia.Interactivity;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;

namespace DotPilot.Ui.Views.Tools;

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

    private void OnItemExpanded(object? sender, RoutedEventArgs e)
    {
        if (e.Source is TreeViewItem { DataContext: VariableModel variableModel })
        {
            VariableExpanding?.Invoke(this, variableModel);
        }
    }
}

using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.Ui.Abstractions.Models;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Views.Tools;

public partial class ErrorListView : UserControl, IErrorListView
{
    private string _title = "Error List";
    private string _id = "ErrorList";

    public event EventHandler<DiagnosticItemModel>? DiagnosticDoubleClicked;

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

    public ErrorListView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
        DiagnosticsGrid.AddHandler(KeyDownEvent, DiagnosticsGrid_KeyDown, RoutingStrategies.Tunnel);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control { DataContext: DiagnosticItemModel itemModel })
        {
            DiagnosticDoubleClicked?.Invoke(this, itemModel);
        }
    }

    private void DiagnosticsGrid_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
        {
            CopySelectedLines();
            e.Handled = true;
        }
    }

    private void CopyLine_Click(object? sender, RoutedEventArgs e)
    {
        CopySelectedLines();
    }

    private async void CopySelectedLines()
    {
        if (DiagnosticsGrid.SelectedItems?.Count > 0)
        {
            var lines = DiagnosticsGrid.SelectedItems
                .OfType<DiagnosticItemModel>()
                .Select(d => d.OriginalLine);

            var text = string.Join(Environment.NewLine, lines);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private async void CopyEverything_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ErrorListModel model)
        {
            var text = string.Join(Environment.NewLine,
                model.Diagnostics.Where(d => d.IsVisible).Select(d => d.OriginalLine));
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }
}

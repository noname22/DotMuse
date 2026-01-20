using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class ErrorListView : UserControl
{
    public ErrorListView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
        DiagnosticsGrid.AddHandler(KeyDownEvent, DiagnosticsGrid_KeyDown, RoutingStrategies.Tunnel);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control control &&
            control.DataContext is DiagnosticItemViewModel item &&
            DataContext is ErrorListToolViewModel viewModel)
        {
            viewModel.NavigateToDiagnosticCommand.Execute(item);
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
            var text = string.Join(Environment.NewLine,
                DiagnosticsGrid.SelectedItems.Cast<DiagnosticItemViewModel>().Select(d => d.OriginalLine));
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private async void CopyEverything_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ErrorListToolViewModel vm)
        {
            var text = string.Join(Environment.NewLine,
                vm.Diagnostics.Where(d => d.IsVisible).Select(d => d.OriginalLine));
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }
}

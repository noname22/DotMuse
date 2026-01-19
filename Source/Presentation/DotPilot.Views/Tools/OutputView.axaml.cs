using System;
using System.Collections.Specialized;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class OutputView : UserControl
{
    public OutputView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is OutputToolViewModelBase vm)
        {
            vm.Lines.CollectionChanged += OnLinesCollectionChanged;
        }
    }

    private void OnLinesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && DataContext is OutputToolViewModelBase vm && vm.Lines.Count > 0)
        {
            OutputList.ScrollIntoView(vm.Lines[^1]);
        }
    }

    private void OutputList_KeyDown(object? sender, KeyEventArgs e)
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
        if (OutputList.SelectedItems?.Count > 0)
        {
            var text = string.Join(Environment.NewLine, OutputList.SelectedItems.Cast<string>());
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private async void CopyEverything_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OutputToolViewModelBase vm)
        {
            var text = string.Join(Environment.NewLine, vm.Lines);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }
}

using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class BuildOutputView : UserControl
{
    public BuildOutputView()
    {
        InitializeComponent();
    }

    private async void CopyLine_Click(object? sender, RoutedEventArgs e)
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
        if (DataContext is BuildOutputToolViewModel vm)
        {
            var text = string.Join(Environment.NewLine, vm.Lines);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }
}

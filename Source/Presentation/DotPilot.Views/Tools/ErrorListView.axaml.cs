using Avalonia.Controls;
using Avalonia.Input;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class ErrorListView : UserControl
{
    public ErrorListView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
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
}

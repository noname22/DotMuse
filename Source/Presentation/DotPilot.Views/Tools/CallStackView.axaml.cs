using Avalonia.Controls;
using Avalonia.Input;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class CallStackView : UserControl
{
    public CallStackView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is CallStackToolViewModel viewModel &&
            viewModel.SelectedFrame is not null)
        {
            viewModel.NavigateToFrameCommand.Execute(viewModel.SelectedFrame);
        }
    }
}

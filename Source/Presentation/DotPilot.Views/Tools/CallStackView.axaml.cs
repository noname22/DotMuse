using Avalonia.Controls;
using Avalonia.Input;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class CallStackView : UserControl, ICallStackView
{
    private string _title = "Call Stack";
    private string _id = "CallStack";

    public event EventHandler<StackFrameModel>? FrameDoubleClicked;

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

    public CallStackView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // Support MVVM pattern (existing)
        if (DataContext is CallStackToolViewModel viewModel &&
            viewModel.SelectedFrame is not null)
        {
            viewModel.NavigateToFrameCommand.Execute(viewModel.SelectedFrame);
        }
        // Support MVP pattern (new)
        else if (DataContext is CallStackModel model && model.SelectedFrame is not null)
        {
            FrameDoubleClicked?.Invoke(this, model.SelectedFrame);
        }
    }
}

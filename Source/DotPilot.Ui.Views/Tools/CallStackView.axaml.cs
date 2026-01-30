using Avalonia.Controls;
using Avalonia.Input;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Views.Tools;

public partial class CallStackView : UserControl, ICallStackView
{
    public event EventHandler<StackFrameModel>? FrameDoubleClicked;

    public string Title { get; set; } = "Call Stack";
    public string Id { get; set; } = "CallStack";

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
        if (DataContext is CallStackModel model && model.SelectedFrame is not null)
        {
            FrameDoubleClicked?.Invoke(this, model.SelectedFrame);
        }
    }
}

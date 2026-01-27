using Avalonia.Controls;
using Avalonia.Input;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;

namespace DotPilot.Ui.Views.Tools;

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
        if (DataContext is CallStackModel model && model.SelectedFrame is not null)
        {
            FrameDoubleClicked?.Invoke(this, model.SelectedFrame);
        }
    }
}

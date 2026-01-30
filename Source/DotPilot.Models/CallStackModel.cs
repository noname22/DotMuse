using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class CallStackModel : ObservableModel
{
    private StackFrameModel? _selectedFrame;

    public ObservableCollection<StackFrameModel> Frames { get; } = [];

    public StackFrameModel? SelectedFrame
    {
        get => _selectedFrame;
        set => SetProperty(ref _selectedFrame, value);
    }
}

using System.Collections.ObjectModel;

namespace DotPilot.Core.Abstractions.Mvp.Models;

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

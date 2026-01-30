using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class CallStackModel : ObservableModel
{
    public ObservableCollection<StackFrameModel> Frames { get; } = [];

    public StackFrameModel? SelectedFrame { get; set => SetProperty(ref field, value); }
}

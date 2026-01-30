namespace DotPilot.Models;

public class DebugModel : ObservableModel
{
    public DebugState State { get; set => SetProperty(ref field, value); } = DebugState.Idle;
    public int? ActiveThreadId { get; set => SetProperty(ref field, value); }
    public string? CurrentConfiguration { get; set => SetProperty(ref field, value); }
}

namespace DotPilot.Models;

public class BuildModel : ObservableModel
{
    public bool IsBuilding { get; set => SetProperty(ref field, value); }
    public string? CurrentProject { get; set => SetProperty(ref field, value); }
    public int ErrorCount { get; set => SetProperty(ref field, value); }
    public int WarningCount { get; set => SetProperty(ref field, value); }
    public BuildResultStatus? LastResult { get; set => SetProperty(ref field, value); }
}

public enum BuildResultStatus
{
    Success,
    Failed,
    Cancelled
}

namespace DotPilot.Models.Extensions;

public static class BuildModelExtensions
{
    public static void Reset(this BuildModel model)
    {
        model.IsBuilding = false;
        model.CurrentProject = null;
        model.ErrorCount = 0;
        model.WarningCount = 0;
    }
}

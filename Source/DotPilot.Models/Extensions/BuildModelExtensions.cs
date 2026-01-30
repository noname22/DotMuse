namespace DotPilot.Models.Extensions;

public static class BuildModelExtensions
{
    extension(BuildModel model)
    {
        public void Reset()
        {
            model.IsBuilding = false;
            model.CurrentProject = null;
            model.ErrorCount = 0;
            model.WarningCount = 0;
        }
    }
}

namespace DotPilot.Models.Extensions;

public static class DebugModelExtensions
{
    public static void Reset(this DebugModel model)
    {
        model.State = DebugState.Idle;
        model.ActiveThreadId = null;
    }
}

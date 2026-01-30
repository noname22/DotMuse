namespace DotPilot.Services.Roslyn;

public interface IRoslynBackgroundWorkService
{
    Guid Request(RoslynWorkRequest request);

    void InvalidateCompletionSession(Guid sessionId);
}

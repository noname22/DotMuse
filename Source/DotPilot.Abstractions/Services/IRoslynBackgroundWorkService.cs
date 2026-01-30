namespace DotPilot.Abstractions.Services;

public interface IRoslynBackgroundWorkService
{
    Guid Request(RoslynWorkRequest request);

    void InvalidateCompletionSession(Guid sessionId);
}

namespace DotPilot.Infrastructure.LanguageServices;

public interface IRoslynBackgroundWorkService
{
    Guid Request(RoslynWorkRequest request);

    void InvalidateCompletionSession(Guid sessionId);
}

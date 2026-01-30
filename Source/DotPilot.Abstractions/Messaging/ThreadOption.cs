namespace DotPilot.Abstractions.Messaging;

/// <summary>
/// Specifies which thread the message handler should be invoked on.
/// </summary>
public enum ThreadOption
{
    /// <summary>
    /// Handler invoked on sender's thread (default, backwards compatible).
    /// </summary>
    PublisherThread,

    /// <summary>
    /// Handler marshaled to UI thread before invocation.
    /// </summary>
    UIThread,

    /// <summary>
    /// Handler queued to thread pool.
    /// </summary>
    BackgroundThread
}

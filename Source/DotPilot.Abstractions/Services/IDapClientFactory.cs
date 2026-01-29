namespace DotPilot.Abstractions.Services;

/// <summary>
/// Factory for creating DAP client instances.
/// </summary>
public interface IDapClientFactory
{
    IDapClient Create();
}

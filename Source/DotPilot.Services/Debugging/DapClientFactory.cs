using DotPilot.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.Services.Debugging;

public sealed class DapClientFactory : IDapClientFactory
{
    private readonly ILoggerFactory _loggerFactory;

    public DapClientFactory(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    public IDapClient Create() => new DapClient(_loggerFactory.CreateLogger<DapClient>());
}

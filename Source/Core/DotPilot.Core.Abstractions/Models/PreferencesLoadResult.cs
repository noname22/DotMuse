namespace DotPilot.Core.Abstractions.Models;

public sealed record PreferencesLoadResult
{
    public Preferences? Preferences { get; init; }
    public string? ErrorMessage { get; init; }
    public bool IsSuccess => Preferences is not null && ErrorMessage is null;

    public static PreferencesLoadResult Success(Preferences preferences) => new() { Preferences = preferences };
    public static PreferencesLoadResult Failure(string errorMessage) => new() { ErrorMessage = errorMessage };
}

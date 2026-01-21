namespace DotPilot.Core.Abstractions.Models;

public sealed record SignatureHelpInfo(
    IReadOnlyList<SignatureInfo> Signatures,
    int ActiveSignature,
    int ActiveParameter);

public sealed record SignatureInfo(
    string Label,
    string? Documentation,
    IReadOnlyList<ParameterInfo> Parameters);

public sealed record ParameterInfo(
    string Label,
    string? Documentation);

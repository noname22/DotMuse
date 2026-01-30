namespace DotPilot.Models;

public record StackFrameModel(
    int Id,
    string Name,
    string? FilePath,
    int? Line,
    int? Column,
    string? ModuleName);

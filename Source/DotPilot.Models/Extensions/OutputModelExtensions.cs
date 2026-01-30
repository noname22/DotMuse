namespace DotPilot.Models.Extensions;

public static class OutputModelExtensions
{
    public static void Clear(this OutputModel model) => model.Lines.Clear();
    public static void AddLine(this OutputModel model, string line) => model.Lines.Add(line);
}

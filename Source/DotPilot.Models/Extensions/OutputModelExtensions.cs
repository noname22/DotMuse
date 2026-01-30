namespace DotPilot.Models.Extensions;

public static class OutputModelExtensions
{
    extension(OutputModel model)
    {
        public void Clear() => model.Lines.Clear();
        public void AddLine(string line) => model.Lines.Add(line);
    }
}

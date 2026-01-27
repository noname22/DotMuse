namespace DotPilot.Core.Abstractions.Mvp;

public interface IView
{
    object? DataContext { get; set; }
}

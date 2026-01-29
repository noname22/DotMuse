namespace DotPilot.Abstractions.Views;

public sealed class MainViewKeyEventArgs(int key, int modifiers) : EventArgs
{
    public int Key { get; } = key;
    public int Modifiers { get; } = modifiers;
    public bool Handled { get; set; }
}

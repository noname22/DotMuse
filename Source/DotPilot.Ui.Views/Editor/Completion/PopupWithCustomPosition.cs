using Avalonia;
using Avalonia.Controls.Primitives;

namespace DotPilot.Ui.Views.Editor.Completion;

internal sealed class PopupWithCustomPosition : Popup
{
    public Point Offset
    {
        get => new(HorizontalOffset, VerticalOffset);
        set
        {
            HorizontalOffset = value.X;
            VerticalOffset = value.Y;
        }
    }
}

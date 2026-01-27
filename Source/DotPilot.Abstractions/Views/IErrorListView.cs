using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Views;

public interface IErrorListView : IDockableView
{
    event EventHandler<DiagnosticItemModel>? DiagnosticDoubleClicked;
}

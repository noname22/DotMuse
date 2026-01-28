using DotPilot.Abstractions;
using DotPilot.Ui.Abstractions.Models;

namespace DotPilot.Ui.Abstractions.Views;

public interface IErrorListView : IDockableView
{
    event EventHandler<DiagnosticItemModel>? DiagnosticDoubleClicked;
}

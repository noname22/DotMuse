using DotPilot.Core.Abstractions.Mvp.Models;

namespace DotPilot.Core.Abstractions.Mvp.Views;

public interface IErrorListView : IDockableView
{
    event EventHandler<DiagnosticItemModel>? DiagnosticDoubleClicked;
}

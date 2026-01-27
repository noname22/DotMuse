using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Mvp.Views;

public interface IMainView : IView
{
    void SetTitle(string title);
    void UpdateMenuGestures(KeyboardShortcutsPreferences shortcuts);
    void UpdateToolbarTooltips(KeyboardShortcutsPreferences shortcuts);
    void Close();

    event EventHandler? WindowOpened;
    event EventHandler? WindowClosing;
}

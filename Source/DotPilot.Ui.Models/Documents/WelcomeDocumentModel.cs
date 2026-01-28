using System.Collections.ObjectModel;
using System.Windows.Input;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Models.Documents;

public class WelcomeDocumentModel : ObservableModel
{
    public string Id { get; } = "Welcome";
    public string Title { get; } = "Welcome";
    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];
    public ICommand? OpenSolutionCommand { get; set; }
    public ICommand? OpenRecentSolutionCommand { get; set; }
}

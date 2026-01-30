using System.Collections.ObjectModel;
using System.Windows.Input;

namespace DotPilot.Models;

public class WelcomeDocumentModel : ObservableModel
{
    public string Id { get; } = "Welcome";
    public string Title { get; } = "Welcome";
    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];
    public ICommand? OpenSolutionCommand { get; set; }
    public ICommand? OpenRecentSolutionCommand { get; set; }
}

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Dock.Model.Mvvm.Controls;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;

namespace DotPilot.ViewModels.Dock;

public partial class WelcomeDocumentViewModel : Document
{
    private readonly IMessenger _messenger;
    private readonly IRecentSolutionsService _recentSolutionsService;

    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];

    public WelcomeDocumentViewModel(IMessenger messenger, IRecentSolutionsService recentSolutionsService)
    {
        _messenger = messenger;
        _recentSolutionsService = recentSolutionsService;
        CanClose = true;
        CanFloat = false;

        RefreshRecentSolutions();
        _recentSolutionsService.RecentSolutionsChanged += OnRecentSolutionsChanged;
    }

    private void OnRecentSolutionsChanged(object? sender, EventArgs e)
    {
        RefreshRecentSolutions();
    }

    private void RefreshRecentSolutions()
    {
        RecentSolutions.Clear();
        foreach (var entry in _recentSolutionsService.RecentSolutions)
        {
            RecentSolutions.Add(entry);
        }
    }

    [RelayCommand]
    private void OpenSolution()
    {
        _messenger.Send(new OpenSolutionRequestedMessage());
    }

    [RelayCommand]
    private void OpenRecentSolution(string filePath)
    {
        _messenger.Send(new OpenRecentSolutionMessage(filePath));
    }
}

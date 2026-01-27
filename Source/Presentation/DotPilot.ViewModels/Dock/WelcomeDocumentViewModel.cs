using System.Collections.ObjectModel;
using System.Windows.Input;
using Dock.Model.Avalonia.Controls;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;

namespace DotPilot.ViewModels.Dock;

public class WelcomeDocumentViewModel : Document
{
    private readonly IMessenger _messenger;
    private readonly IRecentSolutionsService _recentSolutionsService;

    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];
    public ICommand OpenSolutionCommand { get; }
    public ICommand OpenRecentSolutionCommand { get; }

    public WelcomeDocumentViewModel(IMessenger messenger, IRecentSolutionsService recentSolutionsService)
    {
        _messenger = messenger;
        _recentSolutionsService = recentSolutionsService;
        CanClose = true;
        CanFloat = false;

        OpenSolutionCommand = new RelayCommand(OpenSolution);
        OpenRecentSolutionCommand = new RelayCommand<string>(OpenRecentSolution);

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

    private void OpenSolution()
    {
        _messenger.Send(new OpenSolutionRequestedMessage());
    }

    private void OpenRecentSolution(string? filePath)
    {
        if (filePath is not null)
            _messenger.Send(new OpenRecentSolutionMessage(filePath));
    }

    private sealed class RelayCommand : ICommand
    {
        private readonly Action _execute;

#pragma warning disable CS0067 // Event is never used - required by ICommand interface
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

        public RelayCommand(Action execute) => _execute = execute;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute();
    }

    private sealed class RelayCommand<T> : ICommand
    {
        private readonly Action<T?> _execute;

#pragma warning disable CS0067 // Event is never used - required by ICommand interface
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

        public RelayCommand(Action<T?> execute) => _execute = execute;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute((T?)parameter);
    }
}

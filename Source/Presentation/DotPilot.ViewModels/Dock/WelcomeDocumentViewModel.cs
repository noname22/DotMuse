using CommunityToolkit.Mvvm.Input;
using Dock.Model.Mvvm.Controls;
using DotPilot.Core.Messaging;

namespace DotPilot.ViewModels.Dock;

public partial class WelcomeDocumentViewModel : Document
{
    private readonly IMessenger _messenger;

    public WelcomeDocumentViewModel(IMessenger messenger)
    {
        _messenger = messenger;
        CanClose = true;
        CanFloat = false;
    }

    [RelayCommand]
    private void OpenSolution()
    {
        _messenger.Send(new OpenSolutionRequestedMessage());
    }
}

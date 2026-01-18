using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class DebugToolViewModel : ToolViewModelBase
{
    private readonly IDebugService _debugService;
    private readonly IBreakpointService _breakpointService;
    private readonly ISolutionService _solutionService;
    private readonly IMessenger _messenger;

    [ObservableProperty]
    private DebugState _debugState = DebugState.Idle;

    [ObservableProperty]
    private bool _canStart = true;

    [ObservableProperty]
    private bool _canStop;

    [ObservableProperty]
    private bool _canPause;

    [ObservableProperty]
    private bool _canContinue;

    [ObservableProperty]
    private bool _canStep;

    public DebugToolViewModel(
        IDebugService debugService,
        IBreakpointService breakpointService,
        ISolutionService solutionService,
        IMessenger messenger)
    {
        _debugService = debugService;
        _breakpointService = breakpointService;
        _solutionService = solutionService;
        _messenger = messenger;

        _debugService.StateChanged += OnDebugStateChanged;
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        DebugState = e.NewState;
        UpdateCanExecute();
    }

    private void UpdateCanExecute()
    {
        CanStart = DebugState == DebugState.Idle && _solutionService.CurrentSolution is not null;
        CanStop = DebugState is DebugState.Running or DebugState.Paused;
        CanPause = DebugState == DebugState.Running;
        CanContinue = DebugState == DebugState.Paused;
        CanStep = DebugState == DebugState.Paused;
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartDebuggingAsync()
    {
        if (_solutionService.CurrentSolution is null) return;

        var project = _solutionService.CurrentSolution.Projects
            .FirstOrDefault(p => p.Kind is ProjectKind.Console or ProjectKind.WinExe or ProjectKind.WebApplication);

        if (project is null) return;

        var outputPath = Path.Combine(
            Path.GetDirectoryName(project.FilePath)!,
            "bin", "Debug", "net10.0",
            $"{project.Name}.dll");

        var config = new DebugConfiguration(
            Name: project.Name,
            Program: outputPath,
            WorkingDirectory: Path.GetDirectoryName(project.FilePath)!,
            Arguments: [],
            EnvironmentVariables: new Dictionary<string, string>());

        try
        {
            await _debugService.StartDebuggingAsync(config);
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopDebuggingAsync()
    {
        await _debugService.StopDebuggingAsync();
    }

    [RelayCommand(CanExecute = nameof(CanPause))]
    private async Task PauseAsync()
    {
        await _debugService.PauseAsync();
    }

    [RelayCommand(CanExecute = nameof(CanContinue))]
    private async Task ContinueAsync()
    {
        await _debugService.ContinueAsync();
    }

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepOverAsync()
    {
        await _debugService.StepOverAsync();
    }

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepIntoAsync()
    {
        await _debugService.StepIntoAsync();
    }

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepOutAsync()
    {
        await _debugService.StepOutAsync();
    }
}

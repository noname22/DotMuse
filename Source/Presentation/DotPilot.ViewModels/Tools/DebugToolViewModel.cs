using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public class DebugToolViewModel : ToolViewModelBase
{
    private readonly IDebugService _debugService;
    private readonly IBreakpointService _breakpointService;
    private readonly ISolutionService _solutionService;
    private readonly IMessenger _messenger;

    private DebugState _debugState = DebugState.Idle;
    private bool _canStart = true;
    private bool _canStop;
    private bool _canPause;
    private bool _canContinue;
    private bool _canStep;

    public new event PropertyChangedEventHandler? PropertyChanged;

    public DebugState DebugState
    {
        get => _debugState;
        set
        {
            if (_debugState == value) return;
            _debugState = value;
            OnPropertyChanged();
        }
    }

    public bool CanStart
    {
        get => _canStart;
        set
        {
            if (_canStart == value) return;
            _canStart = value;
            OnPropertyChanged();
            _startDebuggingCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool CanStop
    {
        get => _canStop;
        set
        {
            if (_canStop == value) return;
            _canStop = value;
            OnPropertyChanged();
            _stopDebuggingCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool CanPause
    {
        get => _canPause;
        set
        {
            if (_canPause == value) return;
            _canPause = value;
            OnPropertyChanged();
            _pauseCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool CanContinue
    {
        get => _canContinue;
        set
        {
            if (_canContinue == value) return;
            _canContinue = value;
            OnPropertyChanged();
            _continueCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool CanStep
    {
        get => _canStep;
        set
        {
            if (_canStep == value) return;
            _canStep = value;
            OnPropertyChanged();
            _stepOverCommand?.RaiseCanExecuteChanged();
            _stepIntoCommand?.RaiseCanExecuteChanged();
            _stepOutCommand?.RaiseCanExecuteChanged();
        }
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private readonly AsyncRelayCommand _startDebuggingCommand;
    private readonly AsyncRelayCommand _stopDebuggingCommand;
    private readonly AsyncRelayCommand _pauseCommand;
    private readonly AsyncRelayCommand _continueCommand;
    private readonly AsyncRelayCommand _stepOverCommand;
    private readonly AsyncRelayCommand _stepIntoCommand;
    private readonly AsyncRelayCommand _stepOutCommand;

    public ICommand StartDebuggingCommand => _startDebuggingCommand;
    public ICommand StopDebuggingCommand => _stopDebuggingCommand;
    public ICommand PauseCommand => _pauseCommand;
    public ICommand ContinueCommand => _continueCommand;
    public ICommand StepOverCommand => _stepOverCommand;
    public ICommand StepIntoCommand => _stepIntoCommand;
    public ICommand StepOutCommand => _stepOutCommand;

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

        _startDebuggingCommand = new AsyncRelayCommand(StartDebuggingAsync, () => CanStart);
        _stopDebuggingCommand = new AsyncRelayCommand(StopDebuggingAsync, () => CanStop);
        _pauseCommand = new AsyncRelayCommand(PauseAsync, () => CanPause);
        _continueCommand = new AsyncRelayCommand(ContinueAsync, () => CanContinue);
        _stepOverCommand = new AsyncRelayCommand(StepOverAsync, () => CanStep);
        _stepIntoCommand = new AsyncRelayCommand(StepIntoAsync, () => CanStep);
        _stepOutCommand = new AsyncRelayCommand(StepOutAsync, () => CanStep);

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

    private async Task StopDebuggingAsync()
    {
        await _debugService.StopDebuggingAsync();
    }

    private async Task PauseAsync()
    {
        await _debugService.PauseAsync();
    }

    private async Task ContinueAsync()
    {
        await _debugService.ContinueAsync();
    }

    private async Task StepOverAsync()
    {
        await _debugService.StepOverAsync();
    }

    private async Task StepIntoAsync()
    {
        await _debugService.StepIntoAsync();
    }

    private async Task StepOutAsync()
    {
        await _debugService.StepOutAsync();
    }

    private sealed class AsyncRelayCommand : ICommand
    {
        private readonly Func<Task> _execute;
        private readonly Func<bool> _canExecute;
        private bool _isExecuting;

        public event EventHandler? CanExecuteChanged;

        public AsyncRelayCommand(Func<Task> execute, Func<bool> canExecute)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object? parameter) => !_isExecuting && _canExecute();

        public async void Execute(object? parameter)
        {
            if (_isExecuting) return;
            _isExecuting = true;
            RaiseCanExecuteChanged();
            try
            {
                await _execute();
            }
            finally
            {
                _isExecuting = false;
                RaiseCanExecuteChanged();
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}

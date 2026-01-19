using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class LocalsToolViewModel : ToolViewModelBase
{
    private readonly IDebugService _debugService;

    [ObservableProperty]
    private ObservableCollection<VariableViewModel> _variables = [];

    private int _currentFrameId;

    public LocalsToolViewModel(IDebugService debugService)
    {
        _debugService = debugService;

        _debugService.Stopped += OnDebuggerStopped;
        _debugService.StateChanged += OnDebugStateChanged;
    }

    private async void OnDebuggerStopped(object? sender, DebugStoppedEventArgs e)
    {
        var frames = await _debugService.GetStackFramesAsync(e.ThreadId);
        if (frames.Count > 0)
        {
            _currentFrameId = frames[0].Id;
            await RefreshVariablesAsync();
        }
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (e.NewState == DebugState.Idle)
        {
            Dispatcher.UIThread.Post(() => Variables.Clear());
        }
    }

    private async Task RefreshVariablesAsync()
    {
        var scopes = await _debugService.GetScopesAsync(_currentFrameId);

        await Dispatcher.UIThread.InvokeAsync(() => Variables.Clear());

        foreach (var scope in scopes)
        {
            if (scope.VariablesReference > 0)
            {
                var vars = await _debugService.GetVariablesAsync(scope.VariablesReference);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    foreach (var v in vars)
                    {
                        Variables.Add(new VariableViewModel(v, _debugService));
                    }
                });
            }
        }
    }

    public async Task ExpandVariableAsync(VariableViewModel variable)
    {
        if (!variable.HasChildren || variable.IsExpanded) return;

        var children = await _debugService.GetVariablesAsync(variable.VariablesReference);
        variable.Children.Clear();

        foreach (var child in children)
        {
            variable.Children.Add(new VariableViewModel(child, _debugService));
        }

        variable.IsExpanded = true;
    }
}

public partial class VariableViewModel : ObservableObject
{
    private readonly IDebugService _debugService;

    public string Name { get; }
    public string Value { get; }
    public string Type { get; }
    public int VariablesReference { get; }
    public bool HasChildren { get; }

    [ObservableProperty]
    private bool _isExpanded;

    public ObservableCollection<VariableViewModel> Children { get; } = [];

    public VariableViewModel(Variable variable, IDebugService debugService)
    {
        _debugService = debugService;
        Name = variable.Name;
        Value = variable.Value;
        Type = variable.Type;
        VariablesReference = variable.VariablesReference;
        HasChildren = variable.HasChildren;
    }
}

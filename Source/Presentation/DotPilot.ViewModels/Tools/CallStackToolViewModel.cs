using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class CallStackToolViewModel : ToolViewModelBase
{
    private readonly IDebugService _debugService;
    private readonly IMessenger _messenger;

    [ObservableProperty]
    private ObservableCollection<StackFrameViewModel> _stackFrames = [];

    [ObservableProperty]
    private StackFrameViewModel? _selectedFrame;

    public CallStackToolViewModel(IDebugService debugService, IMessenger messenger)
    {
        _debugService = debugService;
        _messenger = messenger;

        _debugService.Stopped += OnDebuggerStopped;
        _debugService.StateChanged += OnDebugStateChanged;
    }

    private async void OnDebuggerStopped(object? sender, DebugStoppedEventArgs e)
    {
        await RefreshStackFramesAsync(e.ThreadId);
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (e.NewState == DebugState.Idle)
        {
            Dispatcher.UIThread.Post(() =>
            {
                StackFrames.Clear();
                SelectedFrame = null;
            });
        }
    }

    private async Task RefreshStackFramesAsync(int threadId)
    {
        var frames = await _debugService.GetStackFramesAsync(threadId);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            StackFrames.Clear();
            foreach (var frame in frames)
            {
                StackFrames.Add(new StackFrameViewModel(frame));
            }

            if (StackFrames.Count > 0)
            {
                SelectedFrame = StackFrames[0];
            }
        });
    }

    [RelayCommand]
    private void NavigateToFrame(StackFrameViewModel? frame)
    {
        if (frame?.FilePath is null || frame.Line is null) return;

        var location = new Location(
            frame.FilePath,
            frame.Line.Value,
            frame.Column ?? 1,
            frame.Line.Value,
            frame.Column ?? 1);

        _messenger.Send(new NavigateToLocationMessage(location));
    }
}

public class StackFrameViewModel
{
    public int Id { get; }
    public string Name { get; }
    public string? FilePath { get; }
    public string? FileName { get; }
    public int? Line { get; }
    public int? Column { get; }
    public string? ModuleName { get; }
    public string DisplayText { get; }

    public StackFrameViewModel(Core.Abstractions.Models.StackFrame frame)
    {
        Id = frame.Id;
        Name = frame.Name;
        FilePath = frame.FilePath;
        FileName = frame.FilePath is not null ? Path.GetFileName(frame.FilePath) : null;
        Line = frame.Line;
        Column = frame.Column;
        ModuleName = frame.ModuleName;

        DisplayText = FilePath is not null && Line is not null
            ? $"{Name} at {FileName}:{Line}"
            : Name;
    }
}

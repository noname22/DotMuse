using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class OutputToolViewModel : ToolViewModelBase
{
    private readonly IBuildService _buildService;
    private readonly IDebugService _debugService;
    private readonly StringBuilder _buildOutput = new();
    private readonly StringBuilder _debugOutput = new();

    [ObservableProperty]
    private string _currentOutput = string.Empty;

    [ObservableProperty]
    private OutputChannel _selectedChannel = OutputChannel.Build;

    public OutputToolViewModel(IBuildService buildService, IDebugService debugService)
    {
        _buildService = buildService;
        _debugService = debugService;

        _buildService.BuildOutput += OnBuildOutput;
        _buildService.BuildStarted += OnBuildStarted;
        _debugService.Output += OnDebugOutput;
    }

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        _buildOutput.Clear();
        _buildOutput.AppendLine($"Build started: {e.TargetPath}");
        _buildOutput.AppendLine(new string('-', 60));
        RefreshOutput();
    }

    private void OnBuildOutput(object? sender, BuildOutputEventArgs e)
    {
        _buildOutput.AppendLine(e.Message);
        RefreshOutput();
    }

    private void OnDebugOutput(object? sender, DebugOutputEventArgs e)
    {
        _debugOutput.AppendLine(e.Output);
        RefreshOutput();
    }

    partial void OnSelectedChannelChanged(OutputChannel value)
    {
        RefreshOutput();
    }

    private void RefreshOutput()
    {
        CurrentOutput = SelectedChannel switch
        {
            OutputChannel.Build => _buildOutput.ToString(),
            OutputChannel.Debug => _debugOutput.ToString(),
            _ => string.Empty
        };
    }

    [RelayCommand]
    private void Clear()
    {
        switch (SelectedChannel)
        {
            case OutputChannel.Build:
                _buildOutput.Clear();
                break;
            case OutputChannel.Debug:
                _debugOutput.Clear();
                break;
        }
        RefreshOutput();
    }

    public void AppendLine(OutputChannel channel, string message)
    {
        switch (channel)
        {
            case OutputChannel.Build:
                _buildOutput.AppendLine(message);
                break;
            case OutputChannel.Debug:
                _debugOutput.AppendLine(message);
                break;
        }

        if (SelectedChannel == channel)
        {
            RefreshOutput();
        }
    }
}

public enum OutputChannel
{
    Build,
    Debug
}

using System;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels;
using DotPilot.Views.Dialogs;
using DotPilot.Views.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views;

public partial class MainWindow : Window, IMainView
{
    private IShortcutManager? _shortcutManager;
    private IWorkspaceStateService? _workspaceStateService;
    private IMessenger? _messenger;

    public event EventHandler? WindowOpened;
    public event EventHandler? WindowClosing;

    public MainWindow()
    {
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        var preferencesService = ServiceLocator.Services!.GetRequiredService<IPreferencesService>();
        if (preferencesService.LastLoadError is { } error)
        {
            var dialog = new ErrorDialog(error);
            await dialog.ShowDialog(this);
            Environment.Exit(1);
        }

        _shortcutManager = ServiceLocator.Services!.GetRequiredService<IShortcutManager>();
        _workspaceStateService = ServiceLocator.Services!.GetRequiredService<IWorkspaceStateService>();
        _messenger = ServiceLocator.Services!.GetRequiredService<IMessenger>();
        _messenger.Register<CloseWindowRequestedMessage>(this, _ => Close());
        SubscribeToShortcutEvents();

        UpdateMenuInputGestures(preferencesService.Current.KeyboardShortcuts);
        UpdateToolbarTooltips(preferencesService.Current.KeyboardShortcuts);

        WindowOpened?.Invoke(this, EventArgs.Empty);
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        WindowClosing?.Invoke(this, EventArgs.Empty);

        if (_workspaceStateService is not null)
        {
            await _workspaceStateService.StopTrackingAsync();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (_shortcutManager is not null && !e.Handled)
        {
            if (_shortcutManager.ProcessKeyDown(e.Key, e.KeyModifiers, ShortcutContext.Global))
            {
                e.Handled = true;
            }
        }
    }

    private void SubscribeToShortcutEvents()
    {
        if (_shortcutManager is null || DataContext is not MainWindowViewModel vm)
            return;

        _shortcutManager.BuildSolutionRequested += (_, _) => vm.BuildSolutionCommand.Execute(null);
        _shortcutManager.BuildProjectRequested += (_, _) => vm.BuildProjectCommand.Execute(null);
        _shortcutManager.StartDebuggingRequested += (_, _) => vm.StartDebuggingCommand.Execute(null);
        _shortcutManager.StopDebuggingRequested += (_, _) => vm.StopDebuggingCommand.Execute(null);
        _shortcutManager.StepOverRequested += (_, _) => vm.StepOverCommand.Execute(null);
        _shortcutManager.StepIntoRequested += (_, _) => vm.StepIntoCommand.Execute(null);
        _shortcutManager.StepOutRequested += (_, _) => vm.StepOutCommand.Execute(null);
        _shortcutManager.SaveRequested += (_, _) => vm.SaveCommand.Execute(null);
        _shortcutManager.SaveAllRequested += (_, _) => vm.SaveAllCommand.Execute(null);
        _shortcutManager.ShowSolutionExplorerRequested += (_, _) => vm.ShowSolutionExplorerCommand.Execute(null);
        _shortcutManager.ShowErrorListRequested += (_, _) => vm.ShowErrorListCommand.Execute(null);
        _shortcutManager.ShowBuildOutputRequested += (_, _) => vm.ShowBuildOutputCommand.Execute(null);
        _shortcutManager.ZoomRequested += (_, args) => vm.ZoomLevel = Math.Clamp(vm.ZoomLevel + args.Delta, 25, 250);
        _shortcutManager.ChordStateChanged += (_, args) => vm.ChordStatusText = args.State.IsWaitingForNextKey
            ? $"({args.State.PendingChord}) was pressed. Waiting for second key of chord..."
            : null;
    }

    public void SetTitle(string title)
    {
        Title = title;
    }

    public void UpdateMenuGestures(KeyboardShortcutsPreferences shortcuts)
    {
        UpdateMenuInputGestures(shortcuts);
    }

    public void UpdateToolbarTooltips(KeyboardShortcutsPreferences shortcuts)
    {
        UpdateToolbarTooltipsInternal(shortcuts);
    }

    private void UpdateMenuInputGestures(KeyboardShortcutsPreferences shortcuts)
    {
        SaveMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.Save);
        SaveAllMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.SaveAll);
        SolutionExplorerMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.ShowSolutionExplorer);
        ErrorListMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.ShowErrorList);
        BuildOutputMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.ShowBuildOutput);
        BuildSolutionMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.BuildSolution);
        BuildProjectMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.BuildProject);
        StartDebuggingMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StartDebugging);
        StopDebuggingMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StopDebugging);
        ContinueMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StartDebugging);
        StepOverMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StepOver);
        StepIntoMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StepInto);
        StepOutMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.StepOut);
        ToggleBreakpointMenuItem.InputGesture = KeyGestureParser.Parse(shortcuts.ToggleBreakpoint);
    }

    private void UpdateToolbarTooltipsInternal(KeyboardShortcutsPreferences shortcuts)
    {
        var converter = new FuncValueConverter<DebugState, string>(state => state switch
        {
            DebugState.Running or DebugState.Starting => "Pause",
            DebugState.Paused => $"Continue ({shortcuts.StartDebugging})",
            _ => $"Start Debugging ({shortcuts.StartDebugging})"
        });

        StartDebuggingButton.Bind(
            ToolTip.TipProperty,
            new Binding(nameof(MainWindowViewModel.DebugState)) { Converter = converter });

        StopDebuggingButton.SetValue(ToolTip.TipProperty, $"Stop Debugging ({shortcuts.StopDebugging})");
        StepOverButton.SetValue(ToolTip.TipProperty, $"Step Over ({shortcuts.StepOver})");
        StepIntoButton.SetValue(ToolTip.TipProperty, $"Step Into ({shortcuts.StepInto})");
        StepOutButton.SetValue(ToolTip.TipProperty, $"Step Out ({shortcuts.StepOut})");
        BuildSolutionButton.SetValue(ToolTip.TipProperty, $"Build Solution ({shortcuts.BuildSolution})");
        BuildProjectButton.SetValue(ToolTip.TipProperty, $"Build Project ({shortcuts.BuildProject})");
    }
}

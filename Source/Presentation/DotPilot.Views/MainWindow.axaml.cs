using System;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels;
using DotPilot.Views.Dialogs;
using DotPilot.Views.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views;

public partial class MainWindow : Window
{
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

        RegisterKeyboardShortcuts(preferencesService);
        UpdateMenuInputGestures(preferencesService.Current.KeyboardShortcuts);
        UpdateToolbarTooltips(preferencesService.Current.KeyboardShortcuts);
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

    private void UpdateToolbarTooltips(KeyboardShortcutsPreferences shortcuts)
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

    private void RegisterKeyboardShortcuts(IPreferencesService preferencesService)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;

        var shortcuts = preferencesService.Current.KeyboardShortcuts;

        // Build
        AddKeyBinding(shortcuts.BuildSolution, vm.BuildSolutionCommand);
        AddKeyBinding(shortcuts.BuildProject, vm.BuildProjectCommand);

        // Debug
        AddKeyBinding(shortcuts.StartDebugging, vm.StartDebuggingCommand);
        AddKeyBinding(shortcuts.StopDebugging, vm.StopDebuggingCommand);
        AddKeyBinding(shortcuts.StepOver, vm.StepOverCommand);
        AddKeyBinding(shortcuts.StepInto, vm.StepIntoCommand);
        AddKeyBinding(shortcuts.StepOut, vm.StepOutCommand);

        // Zoom
        AddKeyBinding(shortcuts.ZoomIn, new ZoomCommand(vm, 5));
        AddKeyBinding(shortcuts.ZoomOut, new ZoomCommand(vm, -5));

        // File
        AddKeyBinding(shortcuts.Save, vm.SaveCommand);
        AddKeyBinding(shortcuts.SaveAll, vm.SaveAllCommand);

        // View Panels
        AddKeyBinding(shortcuts.ShowSolutionExplorer, vm.ShowSolutionExplorerCommand);
        AddKeyBinding(shortcuts.ShowErrorList, vm.ShowErrorListCommand);
        AddKeyBinding(shortcuts.ShowBuildOutput, vm.ShowBuildOutputCommand);
    }

    private void AddKeyBinding(string shortcut, ICommand command)
    {
        if (KeyGestureParser.Parse(shortcut) is { } gesture)
            KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = command });
    }

    private sealed class ZoomCommand : ICommand
    {
        private readonly MainWindowViewModel _vm;
        private readonly int _delta;

        public ZoomCommand(MainWindowViewModel vm, int delta)
        {
            _vm = vm;
            _delta = delta;
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter)
        {
            _vm.ZoomLevel = Math.Clamp(_vm.ZoomLevel + _delta, 25, 250);
        }

        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}

using System;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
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

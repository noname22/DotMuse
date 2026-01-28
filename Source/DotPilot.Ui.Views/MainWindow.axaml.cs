using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;
using DotPilot.Ui.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Views.Dialogs;
using DotPilot.Ui.Views.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Ui.Views;

public partial class MainWindow : Window, IMainView, IServiceConsumer
{
    private IServiceProvider? _services;
    private IShortcutManager? _shortcutManager;
    private IWorkspaceStateService? _workspaceStateService;
    private IMessenger? _messenger;

    public event EventHandler? WindowOpened;
    public event EventHandler? WindowClosing;

    // File menu events
    public event EventHandler? OpenSolutionRequested;
    public event EventHandler<string>? OpenRecentSolutionRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? SaveAllRequested;
    public event EventHandler? CloseSolutionRequested;
    public event EventHandler? ExitRequested;

    // Build menu events
    public event EventHandler? BuildSolutionRequested;
    public event EventHandler? RebuildSolutionRequested;
    public event EventHandler? CleanSolutionRequested;
    public event EventHandler? PublishSolutionRequested;
    public event EventHandler? BuildProjectRequested;
    public event EventHandler? CancelBuildRequested;

    // Debug menu events
    public event EventHandler? StartDebuggingRequested;
    public event EventHandler? StopDebuggingRequested;
    public event EventHandler? PauseRequested;
    public event EventHandler? ContinueRequested;
    public event EventHandler? StepOverRequested;
    public event EventHandler? StepIntoRequested;
    public event EventHandler? StepOutRequested;
    public event EventHandler? ToggleBreakpointRequested;

    // View menu events
    public event EventHandler? ShowSolutionExplorerRequested;
    public event EventHandler? ShowErrorListRequested;
    public event EventHandler? ShowBuildOutputRequested;
    public event EventHandler? ShowDebugOutputRequested;
    public event EventHandler? ToggleThemeRequested;
    public event EventHandler<int>? SetZoomRequested;

    // Navigation events
    public event EventHandler? NavigateBackRequested;
    public event EventHandler? NavigateForwardRequested;

    public MainWindow()
    {
        InitializeComponent();
        RecentSolutionsMenu.SubmenuOpened += OnRecentSolutionsSubmenuOpened;
    }

    public void InjectServices(IServiceProvider services)
    {
        _services = services;
    }

    private void OnRecentSolutionsSubmenuOpened(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem parent) return;

        foreach (var item in parent.Items.OfType<MenuItem>())
        {
            item.Click -= OnRecentSolutionItem_Click;
            item.Click += OnRecentSolutionItem_Click;
        }
    }

    private void OnRecentSolutionItem_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string filePath })
        {
            OpenRecentSolutionRequested?.Invoke(this, filePath);
        }
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (_services is null)
        {
            throw new InvalidOperationException("Services not injected. View must be created via IViewFactory.");
        }

        var preferencesService = _services.GetRequiredService<IPreferencesService>();
        if (preferencesService.LastLoadError is { } error)
        {
            var dialog = new ErrorDialog(error);
            await dialog.ShowDialog(this);
            Environment.Exit(1);
        }

        _shortcutManager = _services.GetRequiredService<IShortcutManager>();
        _workspaceStateService = _services.GetRequiredService<IWorkspaceStateService>();
        _messenger = _services.GetRequiredService<IMessenger>();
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
        if (_shortcutManager is null) return;

        _shortcutManager.BuildSolutionRequested += (_, _) => BuildSolutionRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.BuildProjectRequested += (_, _) => BuildProjectRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.StartDebuggingRequested += (_, _) => StartDebuggingRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.StopDebuggingRequested += (_, _) => StopDebuggingRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.StepOverRequested += (_, _) => StepOverRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.StepIntoRequested += (_, _) => StepIntoRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.StepOutRequested += (_, _) => StepOutRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.SaveRequested += (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.SaveAllRequested += (_, _) => SaveAllRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.ShowSolutionExplorerRequested += (_, _) => ShowSolutionExplorerRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.ShowErrorListRequested += (_, _) => ShowErrorListRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.ShowBuildOutputRequested += (_, _) => ShowBuildOutputRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.ZoomRequested += (_, args) =>
        {
            if (DataContext is MainModel model)
            {
                var newZoom = Math.Clamp(model.ZoomLevel + args.Delta, 25, 250);
                SetZoomRequested?.Invoke(this, newZoom);
            }
        };
        _shortcutManager.ChordStateChanged += (_, args) =>
        {
            if (DataContext is MainModel model)
            {
                model.ChordStatusText = args.State.IsWaitingForNextKey
                    ? $"({args.State.PendingChord}) was pressed. Waiting for second key of chord..."
                    : null;
            }
        };
        _shortcutManager.NavigateBackRequested += (_, _) => NavigateBackRequested?.Invoke(this, EventArgs.Empty);
        _shortcutManager.NavigateForwardRequested += (_, _) => NavigateForwardRequested?.Invoke(this, EventArgs.Empty);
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
            new Binding(nameof(MainModel.DebugState)) { Converter = converter });

        StopDebuggingButton.SetValue(ToolTip.TipProperty, $"Stop Debugging ({shortcuts.StopDebugging})");
        StepOverButton.SetValue(ToolTip.TipProperty, $"Step Over ({shortcuts.StepOver})");
        StepIntoButton.SetValue(ToolTip.TipProperty, $"Step Into ({shortcuts.StepInto})");
        StepOutButton.SetValue(ToolTip.TipProperty, $"Step Out ({shortcuts.StepOut})");
        BuildSolutionButton.SetValue(ToolTip.TipProperty, $"Build Solution ({shortcuts.BuildSolution})");
        BuildProjectButton.SetValue(ToolTip.TipProperty, $"Build Project ({shortcuts.BuildProject})");
    }

    // File menu click handlers
    private void OnOpenSolution_Click(object? sender, RoutedEventArgs e)
        => OpenSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnSave_Click(object? sender, RoutedEventArgs e)
        => SaveRequested?.Invoke(this, EventArgs.Empty);

    private void OnSaveAll_Click(object? sender, RoutedEventArgs e)
        => SaveAllRequested?.Invoke(this, EventArgs.Empty);

    private void OnCloseSolution_Click(object? sender, RoutedEventArgs e)
        => CloseSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnExit_Click(object? sender, RoutedEventArgs e)
        => ExitRequested?.Invoke(this, EventArgs.Empty);

    // Build menu click handlers
    private void OnBuildSolution_Click(object? sender, RoutedEventArgs e)
        => BuildSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnBuildProject_Click(object? sender, RoutedEventArgs e)
        => BuildProjectRequested?.Invoke(this, EventArgs.Empty);

    private void OnRebuildSolution_Click(object? sender, RoutedEventArgs e)
        => RebuildSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnCleanSolution_Click(object? sender, RoutedEventArgs e)
        => CleanSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnPublishSolution_Click(object? sender, RoutedEventArgs e)
        => PublishSolutionRequested?.Invoke(this, EventArgs.Empty);

    private void OnCancelBuild_Click(object? sender, RoutedEventArgs e)
        => CancelBuildRequested?.Invoke(this, EventArgs.Empty);

    // Debug menu click handlers
    private void OnStartDebugging_Click(object? sender, RoutedEventArgs e)
        => StartDebuggingRequested?.Invoke(this, EventArgs.Empty);

    private void OnStopDebugging_Click(object? sender, RoutedEventArgs e)
        => StopDebuggingRequested?.Invoke(this, EventArgs.Empty);

    private void OnPause_Click(object? sender, RoutedEventArgs e)
        => PauseRequested?.Invoke(this, EventArgs.Empty);

    private void OnContinue_Click(object? sender, RoutedEventArgs e)
        => ContinueRequested?.Invoke(this, EventArgs.Empty);

    private void OnStepOver_Click(object? sender, RoutedEventArgs e)
        => StepOverRequested?.Invoke(this, EventArgs.Empty);

    private void OnStepInto_Click(object? sender, RoutedEventArgs e)
        => StepIntoRequested?.Invoke(this, EventArgs.Empty);

    private void OnStepOut_Click(object? sender, RoutedEventArgs e)
        => StepOutRequested?.Invoke(this, EventArgs.Empty);

    private void OnToggleBreakpoint_Click(object? sender, RoutedEventArgs e)
        => ToggleBreakpointRequested?.Invoke(this, EventArgs.Empty);

    // View menu click handlers
    private void OnShowSolutionExplorer_Click(object? sender, RoutedEventArgs e)
        => ShowSolutionExplorerRequested?.Invoke(this, EventArgs.Empty);

    private void OnShowErrorList_Click(object? sender, RoutedEventArgs e)
        => ShowErrorListRequested?.Invoke(this, EventArgs.Empty);

    private void OnShowBuildOutput_Click(object? sender, RoutedEventArgs e)
        => ShowBuildOutputRequested?.Invoke(this, EventArgs.Empty);

    private void OnShowDebugOutput_Click(object? sender, RoutedEventArgs e)
        => ShowDebugOutputRequested?.Invoke(this, EventArgs.Empty);

    private void OnToggleTheme_Click(object? sender, RoutedEventArgs e)
        => ToggleThemeRequested?.Invoke(this, EventArgs.Empty);

    private void OnSetZoom_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tagStr } && int.TryParse(tagStr, out var level))
        {
            SetZoomRequested?.Invoke(this, level);
        }
    }

    // Navigation click handlers
    private void OnNavigateBack_Click(object? sender, RoutedEventArgs e)
        => NavigateBackRequested?.Invoke(this, EventArgs.Empty);

    private void OnNavigateForward_Click(object? sender, RoutedEventArgs e)
        => NavigateForwardRequested?.Invoke(this, EventArgs.Empty);
}

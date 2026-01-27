using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.ViewModels.Tools;

namespace DotPilot.Views.Tools;

public partial class OutputView : UserControl, IOutputView
{
    private string _title = "Output";
    private string _id = "Output";
    private INotifyCollectionChanged? _currentCollection;

    public event EventHandler? ClearRequested;

    public string Title
    {
        get => _title;
        set => _title = value;
    }

    public string Id
    {
        get => _id;
        set => _id = value;
    }

    public bool CanClose => true;
    public bool CanFloat => true;
    public bool CanPin => true;

    public OutputView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    public void ScrollToEnd()
    {
        if (DataContext is OutputModel model && model.Lines.Count > 0)
        {
            OutputList.ScrollIntoView(model.Lines[^1]);
        }
        else if (DataContext is OutputToolViewModelBase vm && vm.Lines.Count > 0)
        {
            OutputList.ScrollIntoView(vm.Lines[^1]);
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        // Unsubscribe from previous collection
        if (_currentCollection is not null)
        {
            _currentCollection.CollectionChanged -= OnLinesCollectionChanged;
        }

        // Subscribe to new collection
        if (DataContext is OutputToolViewModelBase vm)
        {
            _currentCollection = vm.Lines;
            vm.Lines.CollectionChanged += OnLinesCollectionChanged;
        }
        else if (DataContext is OutputModel model)
        {
            _currentCollection = model.Lines;
            model.Lines.CollectionChanged += OnLinesCollectionChanged;
        }
    }

    private void OnLinesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            ScrollToEnd();
        }
    }

    private void OutputList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
        {
            CopySelectedLines();
            e.Handled = true;
        }
    }

    private void CopyLine_Click(object? sender, RoutedEventArgs e)
    {
        CopySelectedLines();
    }

    private async void CopySelectedLines()
    {
        if (OutputList.SelectedItems?.Count > 0)
        {
            var text = string.Join(Environment.NewLine, OutputList.SelectedItems.Cast<string>());
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private async void CopyEverything_Click(object? sender, RoutedEventArgs e)
    {
        ObservableCollection<string>? lines = null;

        if (DataContext is OutputToolViewModelBase vm)
            lines = vm.Lines;
        else if (DataContext is OutputModel model)
            lines = model.Lines;

        if (lines is not null)
        {
            var text = string.Join(Environment.NewLine, lines);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private void Clear_Click(object? sender, RoutedEventArgs e)
    {
        // MVP pattern - raise event for presenter to handle
        ClearRequested?.Invoke(this, EventArgs.Empty);
    }
}

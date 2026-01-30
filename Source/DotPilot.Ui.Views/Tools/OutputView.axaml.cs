using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Views.Tools;

public partial class OutputView : UserControl, IOutputView
{
    private INotifyCollectionChanged? _currentCollection;

    public event EventHandler? ClearRequested;

    public string Title { get; set; } = "Output";
    public string Id { get; set; } = "Output";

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
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_currentCollection is not null)
        {
            _currentCollection.CollectionChanged -= OnLinesCollectionChanged;
        }

        if (DataContext is OutputModel model)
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
            _ = CopySelectedLinesAsync();
            e.Handled = true;
        }
    }

    private void CopyLine_Click(object? sender, RoutedEventArgs e)
    {
        _ = CopySelectedLinesAsync();
    }

    private async Task CopySelectedLinesAsync()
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
        if (DataContext is OutputModel model)
        {
            var text = string.Join(Environment.NewLine, model.Lines);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetTextAsync(text);
        }
    }

    private void Clear_Click(object? sender, RoutedEventArgs e)
    {
        ClearRequested?.Invoke(this, EventArgs.Empty);
    }
}

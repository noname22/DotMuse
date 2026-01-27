using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Document;
using Location = DotPilot.Abstractions.Models.Location;

namespace DotPilot.Ui.Views.Editor.Navigation;

public sealed class NavigationPopup : IDisposable
{
    private readonly TextEditor _editor;
    private readonly TextArea _textArea;
    private Popup? _popup;
    private DataGrid? _dataGrid;
    private bool _disposed;

    public event EventHandler<Location>? LocationSelected;

    public NavigationPopup(TextEditor editor)
    {
        _editor = editor;
        _textArea = editor.TextArea;
    }

    public void Show(IReadOnlyList<Location> locations, TextViewPosition position)
    {
        if (locations.Count == 0) return;

        EnsurePopupCreated();

        _dataGrid!.ItemsSource = locations.Select(ToDisplayItem).ToList();
        _dataGrid.SelectedIndex = 0;

        // Get the visual position below the provided position (in document coordinates)
        var visualPosition = _textArea.TextView.GetVisualPosition(
            position,
            AvaloniaEdit.Rendering.VisualYPosition.LineBottom);

        // Subtract scroll offset to get position relative to the visible viewport
        var scrollOffset = _textArea.TextView.ScrollOffset;
        var viewportPosition = new Point(
            visualPosition.X - scrollOffset.X,
            visualPosition.Y - scrollOffset.Y);

        // Transform from TextView coordinates to TextArea coordinates (PlacementTarget)
        var transform = _textArea.TextView.TransformToVisual(_textArea);
        if (transform.HasValue)
        {
            var textAreaPos = transform.Value.Transform(viewportPosition);
            _popup!.PlacementRect = new Rect(textAreaPos.X, textAreaPos.Y, 1, 1);
        }

        _popup!.IsOpen = true;
    }

    public void Close()
    {
        if (_popup is not null)
        {
            _popup.IsOpen = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Close();

        if (_popup is not null)
        {
            _popup.Closed -= OnPopupClosed;
            _popup.Opened -= OnPopupOpened;

            // Remove from parent
            if (_popup.Parent is Panel panel)
            {
                panel.Children.Remove(_popup);
            }

            _popup = null;
        }

        if (_dataGrid is not null)
        {
            _dataGrid.RemoveHandler(InputElement.KeyDownEvent, OnDataGridKeyDown);
            _dataGrid.DoubleTapped -= OnDataGridDoubleTapped;
            _dataGrid = null;
        }
    }

    private void EnsurePopupCreated()
    {
        if (_popup is not null) return;

        _dataGrid = new DataGrid
        {
            MaxHeight = 200,
            MinWidth = 400,
            MaxWidth = 700,
            Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
            Foreground = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
            BorderThickness = new Thickness(1),
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserResizeColumns = true,
            GridLinesVisibility = DataGridGridLinesVisibility.None,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            SelectionMode = DataGridSelectionMode.Single,
            RowBackground = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
            Focusable = true
        };

        _dataGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Symbol",
            Binding = new Binding("SymbolName"),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        _dataGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "File",
            Binding = new Binding("FileName"),
            Width = new DataGridLength(150)
        });
        _dataGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Line",
            Binding = new Binding("StartLine"),
            Width = new DataGridLength(50)
        });

        _dataGrid.AddHandler(InputElement.KeyDownEvent, OnDataGridKeyDown, RoutingStrategies.Tunnel);
        _dataGrid.DoubleTapped += OnDataGridDoubleTapped;

        _popup = new Popup
        {
            Child = _dataGrid,
            PlacementTarget = _textArea,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            IsLightDismissEnabled = true,
            WindowManagerAddShadowHint = false
        };

        _popup.Closed += OnPopupClosed;
        _popup.Opened += OnPopupOpened;

        // Set the popup's logical parent
        ((ISetLogicalParent)_popup).SetParent(_textArea);
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        // Popup closed
    }

    private void OnPopupOpened(object? sender, EventArgs e)
    {
        // Focus the DataGrid when popup opens
        _dataGrid?.Focus();
    }

    private void OnDataGridKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                SelectCurrentItem();
                e.Handled = true;
                break;
            case Key.Escape:
                Close();
                e.Handled = true;
                break;
        }
    }

    private void OnDataGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        SelectCurrentItem();
    }

    private void SelectCurrentItem()
    {
        if (_dataGrid?.SelectedItem is LocationDisplayItem item)
        {
            Close();
            LocationSelected?.Invoke(this, item.Location);
        }
    }

    private static LocationDisplayItem ToDisplayItem(Location location)
    {
        return new LocationDisplayItem(
            location.SymbolName,
            Path.GetFileName(location.FilePath),
            location.StartLine,
            location);
    }

    private sealed record LocationDisplayItem(
        string? SymbolName,
        string FileName,
        int StartLine,
        Location Location);
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using Location = DotPilot.Core.Abstractions.Models.Location;

namespace DotPilot.Editor.Navigation;

public sealed class NavigationPopup : IDisposable
{
    private readonly TextEditor _editor;
    private readonly TextArea _textArea;
    private Popup? _popup;
    private ListBox? _listBox;
    private IReadOnlyList<Location>? _locations;
    private bool _disposed;

    public event EventHandler<Location>? LocationSelected;

    public NavigationPopup(TextEditor editor)
    {
        _editor = editor;
        _textArea = editor.TextArea;
    }

    public void Show(IReadOnlyList<Location> locations)
    {
        if (locations.Count == 0) return;

        _locations = locations;
        EnsurePopupCreated();

        _listBox!.ItemsSource = locations.Select(FormatLocation).ToList();
        _listBox.SelectedIndex = 0;

        // Get the visual position below the current line (in TextView coordinates)
        var visualPosition = _textArea.TextView.GetVisualPosition(
            _textArea.Caret.Position,
            AvaloniaEdit.Rendering.VisualYPosition.LineBottom);

        // Transform from TextView coordinates to TextArea coordinates (PlacementTarget)
        var transform = _textArea.TextView.TransformToVisual(_textArea);
        if (transform.HasValue)
        {
            var textAreaPos = transform.Value.Transform(visualPosition);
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

        if (_listBox is not null)
        {
            _listBox.KeyDown -= OnListBoxKeyDown;
            _listBox.DoubleTapped -= OnListBoxDoubleTapped;
            _listBox = null;
        }
    }

    private void EnsurePopupCreated()
    {
        if (_popup is not null) return;

        _listBox = new ListBox
        {
            MaxHeight = 200,
            MinWidth = 300,
            MaxWidth = 600,
            Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
            Foreground = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Focusable = true
        };

        _listBox.KeyDown += OnListBoxKeyDown;
        _listBox.DoubleTapped += OnListBoxDoubleTapped;

        _popup = new Popup
        {
            Child = _listBox,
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
        _locations = null;
    }

    private void OnPopupOpened(object? sender, EventArgs e)
    {
        // Focus the listbox when popup opens
        _listBox?.Focus();
    }

    private void OnListBoxKeyDown(object? sender, KeyEventArgs e)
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

    private void OnListBoxDoubleTapped(object? sender, TappedEventArgs e)
    {
        SelectCurrentItem();
    }

    private void SelectCurrentItem()
    {
        if (_listBox is null || _locations is null) return;

        var index = _listBox.SelectedIndex;
        if (index >= 0 && index < _locations.Count)
        {
            var location = _locations[index];
            Close();
            LocationSelected?.Invoke(this, location);
        }
    }

    private static string FormatLocation(Location location)
    {
        var fileName = Path.GetFileName(location.FilePath);
        if (!string.IsNullOrEmpty(location.SymbolName))
        {
            return $"{location.SymbolName} - {fileName}:{location.StartLine}";
        }
        return $"{fileName}:{location.StartLine}";
    }
}

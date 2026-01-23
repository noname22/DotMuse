// Copyright (c) 2014 AlphaSierraPapa for the SharpDevelop Team
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of this
// software and associated documentation files (the "Software"), to deal in the Software
// without restriction, including without limitation the rights to use, copy, modify, merge,
// publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons
// to whom the Software is furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
// INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
// PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE
// FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
// OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
// DEALINGS IN THE SOFTWARE.

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.CodeCompletion;

namespace DotPilot.Editor.Completion;

/// <summary>
/// A simple completion list display that receives pre-filtered items from the background thread.
/// </summary>
public class CompletionList : TemplatedControl
{
    /// <summary>
    /// Dependency property for <see cref="EmptyTemplate" />.
    /// </summary>
    public static readonly StyledProperty<ControlTemplate?> EmptyTemplateProperty =
        AvaloniaProperty.Register<CompletionList, ControlTemplate?>(nameof(EmptyTemplate));

    /// <summary>
    /// Content of EmptyTemplate will be shown when CompletionList contains no items.
    /// If EmptyTemplate is null, nothing will be shown.
    /// </summary>
    public ControlTemplate? EmptyTemplate
    {
        get => GetValue(EmptyTemplateProperty);
        set => SetValue(EmptyTemplateProperty, value);
    }

    /// <summary>
    /// Is raised when the completion list indicates that the user has chosen
    /// an entry to be completed.
    /// </summary>
    public event EventHandler? InsertionRequested;

    /// <summary>
    /// Raises the InsertionRequested event.
    /// </summary>
    public void RequestInsertion(EventArgs e)
    {
        InsertionRequested?.Invoke(this, e);
    }

    private CompletionListBox? _listBox;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _listBox = e.NameScope.Find("PART_ListBox") as CompletionListBox;
        if (_listBox != null)
        {
            _listBox.ItemsSource = _completionData;
            AddPointerHandler(CompletionAcceptAction);
        }
    }

    /// <summary>
    /// Gets the list box.
    /// </summary>
    public CompletionListBox? ListBox
    {
        get
        {
            if (_listBox == null)
                ApplyTemplate();
            return _listBox;
        }
    }

    /// <summary>
    /// Gets or sets the pointer action used to request insertion of a completion item.
    /// </summary>
    public CompletionAcceptAction CompletionAcceptAction
    {
        get => _completionAcceptAction;
        set
        {
            if (_completionAcceptAction == value)
                return;

            RemovePointerHandler(_completionAcceptAction);
            _completionAcceptAction = value;
            AddPointerHandler(value);
        }
    }

    private CompletionAcceptAction _completionAcceptAction;

    /// <summary>
    /// Gets or sets the array of keys that are supposed to request insertion of the completion.
    /// </summary>
    public Key[] CompletionAcceptKeys { get; set; } = [Key.Enter, Key.Tab];

    /// <summary>
    /// Gets the scroll viewer used in this list box.
    /// Note: The ScrollViewer property in CompletionListBox is internal,
    /// so we use FindDescendantOfType to locate it.
    /// </summary>
    public ScrollViewer? ScrollViewer => _listBox?.FindDescendantOfType<ScrollViewer>();

    private readonly List<ICompletionData> _completionData = [];

    /// <summary>
    /// Gets the list to which completion data can be added.
    /// </summary>
    public IList<ICompletionData> CompletionData => _completionData;

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled)
        {
            HandleKey(e);
        }
    }

    /// <summary>
    /// Handles a key press. Used to let the completion list handle key presses while the
    /// focus is still on the text editor.
    /// </summary>
    public void HandleKey(KeyEventArgs e)
    {
        if (_listBox == null)
            return;

        if (_listBox.Items.Count == 0)
            return;

        // We have to do some key handling manually, because the default doesn't work with
        // our simulated events.
        // Also, the default PageUp/PageDown implementation changes the focus, so we avoid it.
        switch (e.Key)
        {
            case Key.Down:
                e.Handled = true;
                _listBox.SelectIndex((_listBox.SelectedIndex + 1) % _listBox.Items.Count);
                break;
            case Key.Up:
                e.Handled = true;
                _listBox.SelectIndex(_listBox.SelectedIndex == 0
                    ? _listBox.Items.Count - 1
                    : _listBox.SelectedIndex - 1);
                break;
            case Key.PageDown:
                e.Handled = true;
                _listBox.SelectIndex(_listBox.SelectedIndex + _listBox.VisibleItemCount);
                break;
            case Key.PageUp:
                e.Handled = true;
                _listBox.SelectIndex(_listBox.SelectedIndex - _listBox.VisibleItemCount);
                break;
            case Key.Home:
                e.Handled = true;
                _listBox.SelectIndex(0);
                break;
            case Key.End:
                e.Handled = true;
                _listBox.SelectIndex(_listBox.ItemCount - 1);
                break;
            default:
                if (CompletionAcceptKeys.Contains(e.Key) && CurrentList.Count > 0)
                {
                    e.Handled = true;
                    RequestInsertion(e);
                }

                break;
        }
    }

    private void AddPointerHandler(CompletionAcceptAction completionAcceptAction)
    {
        if (_listBox == null)
            return;

        switch (completionAcceptAction)
        {
            case CompletionAcceptAction.PointerPressed:
                _listBox.AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Bubble, true);
                break;
            case CompletionAcceptAction.PointerReleased:
                _listBox.AddHandler(PointerReleasedEvent, OnPointerReleased);
                break;
            case CompletionAcceptAction.DoubleTapped:
                AddHandler(DoubleTappedEvent, OnDoubleTapped);
                _listBox.AddHandler(DoubleTappedEvent, OnDoubleTapped);
                break;
            default:
                Debug.Fail("Invalid CompletionAcceptAction");
                break;
        }
    }

    private void RemovePointerHandler(CompletionAcceptAction completionAcceptAction)
    {
        if (_listBox == null)
            return;

        switch (completionAcceptAction)
        {
            case CompletionAcceptAction.PointerPressed:
                _listBox.RemoveHandler(PointerPressedEvent, OnPointerPressed);
                break;
            case CompletionAcceptAction.PointerReleased:
                _listBox.RemoveHandler(PointerReleasedEvent, OnPointerReleased);
                break;
            case CompletionAcceptAction.DoubleTapped:
                _listBox.RemoveHandler(DoubleTappedEvent, OnDoubleTapped);
                break;
            default:
                Debug.Fail("Invalid CompletionAcceptAction");
                break;
        }
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var visual = e.Source as Visual;
        if (!e.GetCurrentPoint(visual).Properties.IsLeftButtonPressed)
            return;

        RequestInsertion(e);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left)
            return;

        // Ignore event if pointer is released outside the selected item.
        var listBoxItem = _listBox!.ContainerFromIndex(_listBox.SelectedIndex);
        if (listBoxItem == null || !this.GetVisualsAt(e.GetPosition(this)).Any(v => v == listBoxItem || listBoxItem.IsVisualAncestorOf(v)))
            return;

        RequestInsertion(e);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        RequestInsertion(e);
    }

    /// <summary>
    /// Gets/Sets the selected item.
    /// </summary>
    /// <remarks>
    /// The setter of this property does not scroll to the selected item.
    /// You might want to also call <see cref="ScrollIntoView"/>.
    /// </remarks>
    public ICompletionData? SelectedItem
    {
        get => _listBox?.SelectedItem as ICompletionData;
        set
        {
            if (_listBox == null && value != null)
                ApplyTemplate();
            if (_listBox != null) // may still be null if ApplyTemplate fails, or if listBox and value both are null
                _listBox.SelectedItem = value;
        }
    }

    /// <summary>
    /// Scrolls the specified item into view.
    /// </summary>
    public void ScrollIntoView(ICompletionData item)
    {
        if (_listBox == null)
            ApplyTemplate();
        _listBox?.ScrollIntoView(item);
    }

    /// <summary>
    /// Occurs when the SelectedItem property changes.
    /// </summary>
    public event EventHandler<SelectionChangedEventArgs> SelectionChanged
    {
        add => AddHandler(SelectingItemsControl.SelectionChangedEvent, value);
        remove => RemoveHandler(SelectingItemsControl.SelectionChangedEvent, value);
    }

    /// <summary>
    /// Gets the list of currently displayed items.
    /// </summary>
    public IReadOnlyList<ICompletionData> CurrentList => _completionData;

    /// <summary>
    /// Replaces all items in the completion list with the provided items.
    /// Called by CodeEditor when background filtering returns results.
    /// </summary>
    public void ReplaceItems(IEnumerable<ICompletionData> items)
    {
        // Materialize into a NEW list - important to avoid binding/render issues
        // The original AvaloniaEdit creates a fresh list for each filter operation
        var newItems = items.ToList();

        _completionData.Clear();
        _completionData.AddRange(newItems);

        if (_listBox != null)
        {
            // Bind to the new list instance, not _completionData
            // This avoids issues with modifying a bound collection during render
            _listBox.ItemsSource = newItems;
        }
    }

    /// <summary>
    /// Selects the first item in the list.
    /// Deferred to let ListBox sync with the data.
    /// </summary>
    public void SelectFirst()
    {
        // Defer selection until ListBox has synced with the new data
        Dispatcher.UIThread.Post(() =>
        {
            if (_listBox != null && _listBox.ItemCount > 0)
                _listBox.SelectIndex(0);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Clears the selection.
    /// </summary>
    public void ClearSelection()
    {
        _listBox?.ClearSelection();
    }
}

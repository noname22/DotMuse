using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DotPilot.Views;

public partial class InputDialogView : Window
{
    public string Prompt { get; set; } = "Enter value:";
    public string InputText { get; set; } = string.Empty;
    public bool Confirmed { get; private set; }

    public InputDialogView()
    {
        InitializeComponent();
        Title = "Input";
        DataContext = this;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        InputTextBox.Focus();
        InputTextBox.SelectAll();
    }

    private void OK_Click(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Confirmed = false;
        Close();
    }
}

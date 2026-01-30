using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DotPilot.Views;

public partial class ErrorDialogView : Window
{
    public ErrorDialogView()
    {
        InitializeComponent();
    }

    public ErrorDialogView(string message) : this()
    {
        MessageText.Text = message;
    }

    private void Ok_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}

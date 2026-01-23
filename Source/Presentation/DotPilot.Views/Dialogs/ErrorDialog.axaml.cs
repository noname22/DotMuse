using System;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DotPilot.Views.Dialogs;

public partial class ErrorDialog : Window
{
    public string Message { get; set; } = "An error occurred.";
    public bool ExitOnClose { get; set; } = true;

    public ErrorDialog()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
        OkButton.Focus();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (ExitOnClose)
        {
            Environment.Exit(1);
        }
    }

    private void Ok_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}

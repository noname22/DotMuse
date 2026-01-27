using System;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DotPilot.Ui.Views.Dialogs;

public partial class ConfirmationDialog : Window
{
    public string Message { get; set; } = "Are you sure?";
    public bool Confirmed { get; private set; }

    public ConfirmationDialog()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
        YesButton.Focus();
    }

    private void Yes_Click(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void No_Click(object? sender, RoutedEventArgs e)
    {
        Confirmed = false;
        Close();
    }
}

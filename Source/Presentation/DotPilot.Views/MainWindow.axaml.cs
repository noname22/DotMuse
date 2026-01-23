using System;
using Avalonia.Controls;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Views.Dialogs;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        var preferencesService = ViewModels.ServiceLocator.Services!.GetRequiredService<IPreferencesService>();
        if (preferencesService.LastLoadError is { } error)
        {
            var dialog = new ErrorDialog(error);
            await dialog.ShowDialog(this);
            Environment.Exit(1);
        }
    }
}

using RimuruMusicPlayer.Activation;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer;
using ZLinq;

namespace RimuruMusicPlayer.Services;

public sealed class ActivationService(IEnumerable<IActivationHandler> activationHandlers)
    : IActivationService
{
    private readonly IEnumerable<IActivationHandler> _activationHandlers = activationHandlers;
    private readonly IThemeSelectorService _themeSelectorService =
        App.GetService<IThemeSelectorService>();
    private readonly IMaterialSelectorService _materialSelectorService =
        App.GetService<IMaterialSelectorService>();
    private readonly IDynamicBackgroundService _dynamicBackgroundService =
        App.GetService<IDynamicBackgroundService>();

    public async Task ActivateAsync(object activationArgs)
    {
        await Settings.InitializeAsync(); // Load the selected visual shell before creating its window.
        App.MainWindow = new MainWindow();
        var mainWindow = (MainWindow)App.MainWindow;
        mainWindow.Activate(); // Show the animated curtain before composition/shader startup work.
        try
        {
            await Task.Delay(120); // Let the first animated frame reach the compositor.
            mainWindow.SetStartupStatus("Preparing your listening space...");
            await InitializeAsync();
            await HandleActivationAsync(activationArgs);
            mainWindow.SetStartupStatus("Tuning the glass and audio...");
            await StartupAsync();
        }
        finally
        {
            await mainWindow.CompleteStartupAsync();
        }
    }
    private async Task InitializeAsync()
    {
        _themeSelectorService.Initialize();
        await _materialSelectorService.InitializeAsync();
    }

    private async Task HandleActivationAsync(object activationArgs)
    {
        var activationHandler = _activationHandlers
            .AsValueEnumerable()
            .FirstOrDefault(h => h.CanHandle(activationArgs));

        if (activationHandler is not null)
        {
            await activationHandler.HandleAsync(activationArgs);
        }
    }

    private async Task StartupAsync()
    {
        await _dynamicBackgroundService.InitializeAsync();
    }
}

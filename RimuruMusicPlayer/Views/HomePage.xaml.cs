using Microsoft.UI.Xaml.Controls;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.ViewModels;

namespace RimuruMusicPlayer.Views;

public sealed partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; }

    public HomePage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        ViewModel = App.GetService<HomeViewModel>();
        InitializeComponent();
        Data.HomePage = this;
    }

    public Task SearchSongsAsync(string keywords)
    {
        AutoSuggestBox.Text = keywords;
        return ViewModel.SearchSongsAsync(keywords);
    }

    private void FocusSearch(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = AutoSuggestBox.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
    }

    public void SetSearchText(string text) => AutoSuggestBox.Text = text;

    public Frame GetFrame()
    {
        return SelectFrame;
    }
}

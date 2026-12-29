using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MsrPlayer.ViewModels;

namespace MsrPlayer.Views.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
    }

    private async void OnBrowseCacheClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel viewModel)
        {
            return;
        }

        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider == null)
        {
            return;
        }

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = viewModel.CacheDirectoryLabel,
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            viewModel.SetCacheDirectory(folders[0].Path.LocalPath);
        }
    }
}

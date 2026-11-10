using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MsrPlayer.ViewModels;

namespace MsrPlayer.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();

        DataContextChanged += (_, _) =>
        {
            if (DataContext is SettingsViewModel viewModel)
            {
                viewModel.RequestClose += (_, _) => Close();
            }
        };
    }

    private async void OnBrowseCacheClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel viewModel)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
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

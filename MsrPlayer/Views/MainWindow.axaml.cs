using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using MsrPlayer.Models;
using MsrPlayer.ViewModels;
using System;
using System.Linq;
using System.Reflection;

namespace MsrPlayer.Views;

public partial class MainWindow : Window
{
    private bool _isUserSeekingProgress;

    public MainWindow()
    {
        InitializeComponent();

        // Seek slider: drag the thumb or click anywhere on the track to jump.
        // Tunnel strategy so the press reaches us before the Track's repeat
        // button and the Thumb's own pointer handling, which mark it handled.
        ProgressSlider.AddHandler(PointerPressedEvent, OnProgressSliderPointerPressed, RoutingStrategies.Tunnel);
        ProgressSlider.AddHandler(PointerReleasedEvent, OnProgressSliderPointerReleased, RoutingStrategies.Tunnel);

        // Appends version number to title (release versions are injected via CI with -p:Version, local development is 0.0.0)
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        if (version is not null)
        {
            Title = $"Monster Siren Player v{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    private void OnSongDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border border && border.DataContext is Song song)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.AddToPlaylistCommand.Execute(song);
            }
        }
    }

    private void OnAddButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border addBtn)
        {
            var parentBorder = addBtn.FindAncestorOfType<Border>();
            if (parentBorder?.DataContext is Song song)
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    vm.AddToPlaylistCommand.Execute(song);
                }
            }
        }
    }

    private void OnPlaylistItemDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border border && border.DataContext is PlaylistItem item)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.PlayItemCommand.Execute(item);
            }
        }
    }

    private void OnRemoveButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border removeBtn)
        {
            var parentBorder = removeBtn.FindAncestorOfType<Border>();
            if (parentBorder?.DataContext is PlaylistItem item)
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    vm.RemoveItemCommand.Execute(item);
                }
            }
        }
    }

    private void OnUpdateCacheButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border updateBtn)
        {
            var parentBorder = updateBtn.FindAncestorOfType<Border>();
            if (parentBorder?.DataContext is PlaylistItem item)
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    vm.UpdateCacheCommand.Execute(item);
                }
            }
        }
    }

    private async void OnCacheSettingsTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            var storageProvider = StorageProvider;
            var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = vm.SelectCacheDirectoryTitle,
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                var folderPath = folders[0].Path.LocalPath;
                vm.SetCacheDirectory(folderPath);
            }
        }
    }

    /// <summary>
    /// Starts a user seek on the progress slider. Pressing anywhere except the
    /// thumb jumps the slider to that position (Avalonia's Slider has no
    /// WPF-style IsMoveToPointEnabled); pressing the thumb keeps native drag.
    /// </summary>
    private void OnProgressSliderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        _isUserSeekingProgress = true;
        vm.BeginUserSeek();

        // A press on the thumb (or a visual inside it) is a drag: leave it to
        // the Thumb so it captures the pointer and moves the value natively.
        if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<Thumb>().Any())
        {
            return;
        }

        var width = ProgressSlider.Bounds.Width;
        if (width > 0)
        {
            var ratio = Math.Clamp(e.GetPosition(ProgressSlider).X / width, 0, 1);
            ProgressSlider.Value = ProgressSlider.Minimum + ratio * (ProgressSlider.Maximum - ProgressSlider.Minimum);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Commits the user seek when the pointer is released.
    /// </summary>
    private void OnProgressSliderPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isUserSeekingProgress && DataContext is MainWindowViewModel vm)
        {
            _isUserSeekingProgress = false;
            vm.EndUserSeek(ProgressSlider.Value);
        }
    }
}
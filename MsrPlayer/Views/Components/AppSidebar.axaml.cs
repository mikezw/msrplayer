using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MsrPlayer.Models;
using MsrPlayer.ViewModels;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;

namespace MsrPlayer.Views.Components;

public partial class AppSidebar : UserControl
{
    public AppSidebar()
    {
        InitializeComponent();
        PlaylistList.HeaderSelector = item => (item as MusicPlaylist)?.Name ?? string.Empty;
    }

    private void OnPlaylistItemInvoked(object? sender, TreeViewItemEventArgs e)
    {
        if (e.Item is MusicPlaylist playlist && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.PlaylistLibrary.SelectedPlaylist = playlist;
            viewModel.ShowPlaylistCommand.Execute(null);
        }
    }

    private void OnPlaylistMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.DataContext is MusicPlaylist playlist)
        {
            OpenPlaylistMenu(control, playlist);
            e.Handled = true;
        }
    }

    private void OnPlaylistContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Control source && FindPlaylist(e.Source) is { } playlist && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.PlaylistLibrary.SelectedPlaylist = playlist;
            viewModel.ShowPlaylistCommand.Execute(null);
            OpenPlaylistMenu(source, playlist, e.TryGetPosition(source, out var position) ? position : null);
            e.Handled = true;
        }
    }

    private static MusicPlaylist? FindPlaylist(object? source)
    {
        while (source is Control control)
        {
            if (control.DataContext is MusicPlaylist playlist)
            {
                return playlist;
            }

            source = control.Parent;
        }

        return null;
    }

    private void OpenPlaylistMenu(Control anchor, MusicPlaylist playlist, Point? position = null)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var menu = new MenuSurface
        {
            Variant = MenuSurfaceVariant.Context,
            FocusReturnTarget = anchor,
            ClosesOnViewportChange = true
        };

        var play = new MenuEntry { Header = viewModel.MenuPlayAllText, Icon = Lucide.Geometry(LucideIconKind.Play) };
        play.Click += (_, _) => viewModel.PlayPlaylist(playlist);
        menu.Items.Add(play);

        var load = new MenuEntry { Header = viewModel.LibraryLoadToQueueText, Icon = Lucide.Geometry(LucideIconKind.ListMusic) };
        load.Click += (_, _) => viewModel.LoadPlaylist(playlist);
        menu.Items.Add(load);

        var delete = new MenuEntry { Header = viewModel.MenuDeletePlaylistText, Icon = Lucide.Geometry(LucideIconKind.Trash2), IsDestructive = true };
        delete.Click += (_, _) => viewModel.DeletePlaylist(playlist);
        menu.Items.Add(delete);

        if (position is { } point)
        {
            menu.OpenAt(anchor, point);
        }
        else
        {
            menu.Open(anchor);
        }
    }
}

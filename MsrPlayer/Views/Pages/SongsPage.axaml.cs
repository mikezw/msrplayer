using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MsrPlayer.Models;
using MsrPlayer.ViewModels;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;

namespace MsrPlayer.Views.Pages;

public partial class SongsPage : UserControl
{
    public SongsPage()
    {
        InitializeComponent();
    }

    private void OnSongMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.DataContext is Song song)
        {
            OpenSongMenu(control, song);
            e.Handled = true;
        }
    }

    private void OnSongRowContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Control source && source.DataContext is Song song && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectedSong = song;
            OpenSongMenu(source, song, e.TryGetPosition(source, out var position) ? position : null);
            e.Handled = true;
        }
    }

    private void OpenSongMenu(Control anchor, Song song, Point? position = null)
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

        var play = new MenuEntry { Header = viewModel.MenuPlayNowText, Icon = Lucide.Geometry(LucideIconKind.Play) };
        play.Click += (_, _) => viewModel.PlaySongNow(song);
        menu.Items.Add(play);

        var queue = new MenuEntry { Header = viewModel.MenuAddToQueueText, Icon = Lucide.Geometry(LucideIconKind.Plus) };
        queue.Click += (_, _) => viewModel.QueueSong(song);
        menu.Items.Add(queue);

        var addToPlaylist = new MenuEntry { Header = viewModel.MenuAddToPlaylistText, Icon = Lucide.Geometry(LucideIconKind.ListMusic) };
        foreach (var playlist in viewModel.PlaylistLibrary.Playlists)
        {
            var entry = new MenuEntry { Header = playlist.Name };
            var target = playlist;
            entry.Click += (_, _) => viewModel.AddSongToPlaylist(song, target);
            addToPlaylist.Items.Add(entry);
        }

        var create = new MenuEntry { Header = viewModel.MenuNewPlaylistText, Icon = Lucide.Geometry(LucideIconKind.Plus) };
        create.Click += (_, _) => viewModel.AddSongToNewPlaylist(song);
        addToPlaylist.Items.Add(create);
        menu.Items.Add(addToPlaylist);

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

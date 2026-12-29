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

public partial class QueuePage : UserControl
{
    public QueuePage()
    {
        InitializeComponent();
    }

    private void OnQueueMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.DataContext is PlaylistItem item)
        {
            OpenQueueMenu(control, item);
            e.Handled = true;
        }
    }

    private void OnQueueRowContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Control source && source.DataContext is PlaylistItem item && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectedQueueItem = item;
            OpenQueueMenu(source, item, e.TryGetPosition(source, out var position) ? position : null);
            e.Handled = true;
        }
    }

    private void OnQueueTableContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Handled || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var clear = new MenuEntry
        {
            Header = viewModel.MenuClearQueueText,
            Icon = Lucide.Geometry(LucideIconKind.Trash2),
            IsDestructive = true,
            IsEnabled = viewModel.Playlist.Count > 0
        };
        clear.Click += (_, _) => viewModel.ClearPlaylistCommand.Execute(null);

        var menu = new MenuSurface
        {
            Variant = MenuSurfaceVariant.Context,
            FocusReturnTarget = sender as Control,
            ClosesOnViewportChange = true
        };
        menu.Items.Add(clear);

        if (sender is Control anchor)
        {
            if (e.TryGetPosition(anchor, out var position))
            {
                menu.OpenAt(anchor, position);
            }
            else
            {
                menu.Open(anchor);
            }
        }

        e.Handled = true;
    }

    private void OpenQueueMenu(Control anchor, PlaylistItem item, Point? position = null)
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
        play.Click += (_, _) => viewModel.PlayItemCommand.Execute(item);
        menu.Items.Add(play);

        var updateCache = new MenuEntry { Header = viewModel.QueueUpdateCacheText, Icon = Lucide.Geometry(LucideIconKind.RefreshCw) };
        updateCache.Click += (_, _) => viewModel.UpdateCacheCommand.Execute(item);
        menu.Items.Add(updateCache);

        var addToPlaylist = new MenuEntry { Header = viewModel.MenuAddToPlaylistText, Icon = Lucide.Geometry(LucideIconKind.ListMusic) };
        foreach (var playlist in viewModel.PlaylistLibrary.Playlists)
        {
            var entry = new MenuEntry { Header = playlist.Name };
            var target = playlist;
            entry.Click += (_, _) => viewModel.AddItemToPlaylist(item, target);
            addToPlaylist.Items.Add(entry);
        }

        var create = new MenuEntry { Header = viewModel.MenuNewPlaylistText, Icon = Lucide.Geometry(LucideIconKind.Plus) };
        create.Click += (_, _) => viewModel.AddItemToNewPlaylist(item);
        addToPlaylist.Items.Add(create);
        menu.Items.Add(addToPlaylist);

        var remove = new MenuEntry
        {
            Header = viewModel.QueueRemoveText,
            Icon = Lucide.Geometry(LucideIconKind.X),
            IsDestructive = true
        };
        remove.Click += (_, _) => viewModel.RemoveItemCommand.Execute(item);
        menu.Items.Add(remove);

        var clear = new MenuEntry
        {
            Header = viewModel.MenuClearQueueText,
            Icon = Lucide.Geometry(LucideIconKind.Trash2),
            IsDestructive = true,
            HasSeparatorBefore = true,
            IsEnabled = viewModel.Playlist.Count > 0
        };
        clear.Click += (_, _) => viewModel.ClearPlaylistCommand.Execute(null);
        menu.Items.Add(clear);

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

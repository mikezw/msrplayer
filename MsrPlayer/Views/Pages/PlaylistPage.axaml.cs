using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MsrPlayer.Models;
using MsrPlayer.ViewModels;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;

namespace MsrPlayer.Views.Pages;

public partial class PlaylistPage : UserControl
{
    public PlaylistPage()
    {
        InitializeComponent();
    }

    private void OnPlaylistRowContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Control source && source.DataContext is PlaylistItem item)
        {
            OpenPlaylistMenu(source, item, e.TryGetPosition(source, out var position) ? position : null);
            e.Handled = true;
        }
    }

    private void OnPlaylistTableContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Handled || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var clear = new MenuEntry
        {
            Header = viewModel.MenuClearPlaylistText,
            Icon = Lucide.Geometry(LucideIconKind.Trash2),
            IsDestructive = true,
            IsEnabled = viewModel.PlaylistLibrary.SelectedPlaylist?.Items.Count > 0
        };
        clear.Click += (_, _) => viewModel.ClearSelectedPlaylistCommand.Execute(null);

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

    private void OpenPlaylistMenu(Control anchor, PlaylistItem item, Point? position = null)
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
        play.Click += (_, _) => viewModel.PlaylistLibrary.PlayItemCommand.Execute(item);
        menu.Items.Add(play);

        var remove = new MenuEntry
        {
            Header = viewModel.PlaylistRemoveItemText,
            Icon = Lucide.Geometry(LucideIconKind.X),
            IsDestructive = true
        };
        remove.Click += (_, _) => viewModel.PlaylistLibrary.RemoveItemCommand.Execute(item);
        menu.Items.Add(remove);

        var clear = new MenuEntry
        {
            Header = viewModel.MenuClearPlaylistText,
            Icon = Lucide.Geometry(LucideIconKind.Trash2),
            IsDestructive = true,
            HasSeparatorBefore = true,
            IsEnabled = viewModel.PlaylistLibrary.SelectedPlaylist?.Items.Count > 0
        };
        clear.Click += (_, _) => viewModel.ClearSelectedPlaylistCommand.Execute(null);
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

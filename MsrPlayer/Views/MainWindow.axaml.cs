using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MsrPlayer.Models;
using MsrPlayer.Services;
using MsrPlayer.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace MsrPlayer.Views;

public partial class MainWindow : Window
{
    private bool _isUserSeekingProgress;

    private readonly DispatcherTimer _lyricsScrollResumeTimer;
    private LyricsViewModel? _lyricsViewModel;
    private bool _lyricsAutoScrollPaused;

    public MainWindow()
    {
        InitializeComponent();

        // Seek slider: drag the thumb or click anywhere on the track to jump.
        // Tunnel strategy so the press reaches us before the Track's repeat
        // button and the Thumb's own pointer handling, which mark it handled.
        ProgressSlider.AddHandler(PointerPressedEvent, OnProgressSliderPointerPressed, RoutingStrategies.Tunnel);
        ProgressSlider.AddHandler(PointerReleasedEvent, OnProgressSliderPointerReleased, RoutingStrategies.Tunnel);

        // Lyrics auto-scroll: follow the highlighted line, but let manual
        // scrolling take over for a few seconds.
        _lyricsScrollResumeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _lyricsScrollResumeTimer.Tick += OnLyricsScrollResumeTick;
        LyricsScroller.AddHandler(PointerWheelChangedEvent, OnLyricsPointerWheel, RoutingStrategies.Bubble, handledEventsToo: true);
        DataContextChanged += (_, _) => AttachLyricsWatcher();
        Loaded += (_, _) => AttachLyricsWatcher();

        // Appends version number to title (release versions are injected via CI with -p:Version, local development is 0.0.0)
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        if (version is not null)
        {
            Title = $"Monster Siren Player v{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    private void AttachLyricsWatcher()
    {
        if (_lyricsViewModel != null)
        {
            _lyricsViewModel.PropertyChanged -= OnLyricsPropertyChanged;
            _lyricsViewModel.Rows.CollectionChanged -= OnLyricsRowsChanged;
        }

        _lyricsViewModel = (DataContext as MainWindowViewModel)?.Lyrics;

        if (_lyricsViewModel != null)
        {
            _lyricsViewModel.PropertyChanged += OnLyricsPropertyChanged;
            _lyricsViewModel.Rows.CollectionChanged += OnLyricsRowsChanged;
        }
    }

    private void OnLyricsRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // A new song replaces the lines: jump back to the top until the
        // highlight moves to the current line.
        LyricsScroller.Offset = new Vector(0, 0);
    }

    private void OnLyricsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LyricsViewModel.CurrentIndex))
        {
            ScrollToCurrentLyric();
        }
    }

    private void ScrollToCurrentLyric()
    {
        if (_lyricsAutoScrollPaused || _lyricsViewModel == null)
        {
            return;
        }

        var index = _lyricsViewModel.CurrentIndex;
        if (index < 0)
        {
            return;
        }

        var container = LyricsList.ContainerFromIndex(index);
        if (container is not Control control)
        {
            return;
        }

        var viewportHeight = LyricsScroller.Viewport.Height;
        if (viewportHeight <= 0 || control.Bounds.Height <= 0)
        {
            // Layout not ready yet; fall back to the minimal scroll.
            control.BringIntoView();
            return;
        }

        // Keep the highlighted line vertically centered. BringIntoView() only
        // guarantees visibility, which parks the line at the bottom edge.
        var centered = control.Bounds.Y - (viewportHeight - control.Bounds.Height) / 2;
        var maxOffset = Math.Max(0, LyricsScroller.Extent.Height - viewportHeight);
        LyricsScroller.Offset = new Vector(0, Math.Clamp(centered, 0, maxOffset));
    }

    private void OnLyricsPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        // Manual scrolling wins: pause auto-follow for a few seconds.
        _lyricsAutoScrollPaused = true;
        _lyricsScrollResumeTimer.Stop();
        _lyricsScrollResumeTimer.Start();
    }

    private void OnLyricsScrollResumeTick(object? sender, EventArgs e)
    {
        _lyricsScrollResumeTimer.Stop();
        _lyricsAutoScrollPaused = false;
        ScrollToCurrentLyric();
    }

    private void OnSongsListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is ListBox list
            && list.SelectedItem is Song song
            && DataContext is MainWindowViewModel vm)
        {
            vm.AddToPlaylistCommand.Execute(song);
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

    private void OnQueueListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is ListBox list
            && list.SelectedItem is PlaylistItem item
            && DataContext is MainWindowViewModel vm)
        {
            vm.PlayItemCommand.Execute(item);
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

    private void OnLibraryItemDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border border && border.DataContext is PlaylistItem item)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.PlayLibraryItem(item);
            }
        }
    }

    private void OnLibraryRemoveButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border removeButton
            && removeButton.FindAncestorOfType<Border>()?.DataContext is PlaylistItem item
            && DataContext is MainWindowViewModel vm)
        {
            vm.RemoveLibraryItem(item);
        }
    }

    private void OnSongsListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not ListBox list
            || e.Source is not Control source
            || source.DataContext is not Song song
            || DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        // Right-click selects the row; the ListBox selection provides the
        // persistent highlight, then the menu acts on that selected song.
        list.SelectedItem = song;
        vm.SelectedSong = song;
        OpenSongMenu(vm, source, song);
        e.Handled = true;
    }

    private void OnSongMenuTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control control
            && control.FindAncestorOfType<Border>()?.DataContext is Song song
            && DataContext is MainWindowViewModel vm)
        {
            SongsList.SelectedItem = song;
            vm.SelectedSong = song;
            OpenSongMenu(vm, control, song);
            e.Handled = true;
        }
    }

    private void OnQueueListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not ListBox list
            || e.Source is not Control source
            || source.DataContext is not PlaylistItem item
            || DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        list.SelectedItem = item;
        vm.SelectedQueueItem = item;

        var menu = new ContextMenu();
        OpenBelowPointer(menu);
        menu.Items.Add(BuildAddToPlaylistMenu(vm, item));
        OpenMenuLater(menu, source);
        e.Handled = true;
    }

    private void OnPlaylistLibraryContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is not Control source
            || source.DataContext is not MusicPlaylist playlist
            || DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        // Right-click selects the playlist row through the ListBox selection.
        if (sender is ListBox list)
        {
            list.SelectedItem = playlist;
        }

        vm.PlaylistLibrary.SelectedPlaylist = playlist;

        var menu = new ContextMenu();
        OpenBelowPointer(menu);

        var playAll = new MenuItem { Header = vm.MenuPlayAllText };
        playAll.Click += (_, _) => vm.PlayPlaylist(playlist);
        menu.Items.Add(playAll);

        var load = new MenuItem { Header = vm.LibraryLoadToQueueText };
        load.Click += (_, _) => vm.LoadPlaylist(playlist);
        menu.Items.Add(load);

        var delete = new MenuItem { Header = vm.MenuDeletePlaylistText };
        delete.Click += (_, _) => vm.DeletePlaylist(playlist);
        menu.Items.Add(delete);

        OpenMenuLater(menu, source);
        e.Handled = true;
    }

    private void OnPlaylistLibraryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is ListBox list
            && list.SelectedItem is MusicPlaylist playlist
            && DataContext is MainWindowViewModel vm)
        {
            vm.PlayPlaylist(playlist);
        }
    }

    private void OnPlaylistPlayButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border button
            && button.DataContext is MusicPlaylist playlist
            && DataContext is MainWindowViewModel vm)
        {
            vm.PlayPlaylist(playlist);
            e.Handled = true;
        }
    }

    private void OnPlaylistDeleteButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border button
            && button.DataContext is MusicPlaylist playlist
            && DataContext is MainWindowViewModel vm)
        {
            vm.DeletePlaylist(playlist);
            e.Handled = true;
        }
    }

    private void OpenSongMenu(MainWindowViewModel vm, Control anchor, Song song)
    {
        var menu = new ContextMenu();
        OpenBelowPointer(menu);

        var playNow = new MenuItem { Header = vm.MenuPlayNowText };
        playNow.Click += (_, _) => vm.PlaySongNow(song);
        menu.Items.Add(playNow);

        var queue = new MenuItem { Header = vm.MenuAddToQueueText };
        queue.Click += (_, _) => vm.QueueSong(song);
        menu.Items.Add(queue);

        menu.Items.Add(BuildAddToPlaylistMenu(vm, ToPlaylistItem(song)));
        OpenMenuLater(menu, anchor);
    }

    /// <summary>
    /// Opens context menus slightly below the pointer. A popup exactly under the
    /// cursor takes the mouse-over away from the row (Avalonia clears
    /// :pointerover when a popup window appears), which made the hover
    /// highlight vanish on right-click.
    /// </summary>
    private static void OpenBelowPointer(ContextMenu menu)
    {
        menu.Placement = PlacementMode.Pointer;
        menu.VerticalOffset = 26;
        menu.HorizontalOffset = 6;
    }

    /// <summary>
    /// Opens the menu after the current input event has finished, so the same
    /// click cannot immediately dismiss the popup.
    /// </summary>
    private static void OpenMenuLater(ContextMenu menu, Control anchor)
    {
        Dispatcher.UIThread.Post(() => menu.Open(anchor), DispatcherPriority.Background);
    }

    private static PlaylistItem ToPlaylistItem(Song song) => new()
    {
        SourceId = string.IsNullOrEmpty(song.SourceId) ? MonsterSirenSource.SourceId : song.SourceId,
        Cid = song.Cid,
        Name = song.Name,
        Artist = song.ArtistDisplay
    };

    private static MenuItem BuildAddToPlaylistMenu(MainWindowViewModel vm, PlaylistItem item)
    {
        var parent = new MenuItem { Header = vm.MenuAddToPlaylistText };

        foreach (var playlist in vm.PlaylistLibrary.Playlists)
        {
            var entry = new MenuItem { Header = playlist.Name };
            entry.Click += (_, _) => vm.AddItemToPlaylist(item, playlist);
            parent.Items.Add(entry);
        }

        var create = new MenuItem { Header = vm.MenuNewPlaylistText };
        create.Click += (_, _) => vm.AddItemToNewPlaylist(item);
        parent.Items.Add(create);

        return parent;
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
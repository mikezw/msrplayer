using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MsrPlayer.Models;
using MsrPlayer.Services;

namespace MsrPlayer.ViewModels;

public enum MainWindowSection
{
    Songs,
    Queue,
    Playlist,
    NowPlaying,
    Settings
}

public partial class MainWindowViewModel
{
    [ObservableProperty]
    private MainWindowSection _selectedSection = MainWindowSection.Songs;

    [ObservableProperty]
    private bool _isNowPlayingPanelOpen = true;

    [ObservableProperty]
    private double _sidebarWidth = 224;

    [ObservableProperty]
    private double _nowPlayingPanelWidth = 320;

    private MusicPlaylist? _observedPlaylist;

    public event EventHandler? NowPlayingRequested;

    public string SongsPageTitle => _localizationService["Nav_Songs"];

    public string QueuePageTitle => _localizationService["Nav_Queue"];

    public string PlaylistsPageTitle => _localizationService["Nav_Playlists"];

    public string NowPlayingPageTitle => _localizationService["Common_NowPlaying"];

    public string SettingsPageTitle => _localizationService["Settings_Title"];

    public string SongCountText => _localizationService.Format("Songs_Count", Songs.Count);

    public string QueueCountText => _localizationService.Format("Queue_Count", Playlist.Count);

    public string PlaylistCountText => _localizationService.Format("Playlist_Count", PlaylistLibrary.SelectedPlaylist?.Items.Count ?? 0);

    public bool HasSelectedPlaylistItems => PlaylistLibrary.SelectedPlaylist?.Items.Count > 0;

    public bool IsSelectedPlaylistEmpty => PlaylistLibrary.HasSelection && !HasSelectedPlaylistItems;

    public string QueueEmptyText => _localizationService["Queue_Empty"];

    public string PlaylistEmptyTitle => _localizationService["Playlist_EmptyTitle"];

    public string PlaylistEmptyDescription => _localizationService["Playlist_EmptyDescription"];

    public string NoLyricsText => _localizationService["NowPlaying_NoLyrics"];

    public string SourceLabel => _localizationService["Songs_SourceLabel"];

    public string SongAddToQueueText => _localizationService["Song_AddToQueue"];

    public string SongActionsText => _localizationService["Song_Actions"];

    public string QueueUpdateCacheText => _localizationService["Queue_UpdateCache"];

    public string QueueRemoveText => _localizationService["Queue_Remove"];

    public string PlaylistRemoveItemText => _localizationService["Playlist_RemoveItem"];

    public string PlaylistPlayAllText => _localizationService["Playlist_PlayAll"];

    public string PlaylistRenameText => _localizationService["Playlist_Rename"];

    public string PlaylistActionsText => _localizationService["Playlist_Actions"];

    public string PlayerPreviousText => _localizationService["Player_Previous"];

    public string PlayerNextText => _localizationService["Player_Next"];

    public string PlayerPlayPauseText => _localizationService["Player_PlayPause"];

    public string PlayerProgressText => _localizationService["Player_Progress"];

    public string PlayerVolumeText => _localizationService["Player_Volume"];

    public string ToggleThemeText => _localizationService["Common_ToggleTheme"];

    public string CloseNowPlayingText => _localizationService["Common_CloseNowPlaying"];

    public string CachedText => _localizationService["Queue_Cached"];

    public string CurrentArtist => CurrentIndex >= 0 && CurrentIndex < Playlist.Count
        ? Playlist[CurrentIndex].Artist
        : string.Empty;

    public bool IsSongsSection => SelectedSection == MainWindowSection.Songs;

    public bool IsQueueSection => SelectedSection == MainWindowSection.Queue;

    public bool IsPlaylistSection => SelectedSection == MainWindowSection.Playlist;

    public bool IsNowPlayingSection => SelectedSection == MainWindowSection.NowPlaying;

    public bool IsSettingsSection => SelectedSection == MainWindowSection.Settings;

    internal void InitializeNavigation()
    {
        PropertyChanged += OnNavigationPropertyChanged;
        Playlist.CollectionChanged += OnPlaylistCollectionChanged;
        PlaylistLibrary.PropertyChanged += OnPlaylistLibraryPropertyChanged;
        ObserveSelectedPlaylist(PlaylistLibrary.SelectedPlaylist);
        RefreshNavigationTexts();
    }

    private void OnNavigationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelectedSection))
        {
            OnPropertyChanged(nameof(IsSongsSection));
            OnPropertyChanged(nameof(IsQueueSection));
            OnPropertyChanged(nameof(IsPlaylistSection));
            OnPropertyChanged(nameof(IsNowPlayingSection));
            OnPropertyChanged(nameof(IsSettingsSection));
        }
        else if (e.PropertyName == nameof(Songs))
        {
            OnPropertyChanged(nameof(SongCountText));
        }
        else if (e.PropertyName == nameof(CurrentIndex))
        {
            OnPropertyChanged(nameof(CurrentArtist));
        }
    }

    private void OnPlaylistCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(QueueCountText));
        OnPropertyChanged(nameof(CurrentArtist));
    }

    private void OnPlaylistLibraryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistLibraryViewModel.SelectedPlaylist))
        {
            ObserveSelectedPlaylist(PlaylistLibrary.SelectedPlaylist);
            OnPropertyChanged(nameof(PlaylistCountText));
            OnPropertyChanged(nameof(HasSelectedPlaylistItems));
            OnPropertyChanged(nameof(IsSelectedPlaylistEmpty));
            if (PlaylistLibrary.SelectedPlaylist != null)
            {
                SelectedSection = MainWindowSection.Playlist;
            }
        }
    }

    private void ObserveSelectedPlaylist(MusicPlaylist? playlist)
    {
        if (_observedPlaylist != null)
        {
            _observedPlaylist.Items.CollectionChanged -= OnPlaylistItemsChanged;
        }

        _observedPlaylist = playlist;
        if (_observedPlaylist != null)
        {
            _observedPlaylist.Items.CollectionChanged += OnPlaylistItemsChanged;
        }
    }

    private void OnPlaylistItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(HasSelectedPlaylistItems));
        OnPropertyChanged(nameof(IsSelectedPlaylistEmpty));
    }

    internal void RefreshNavigationTexts()
    {
        OnPropertyChanged(nameof(SongsPageTitle));
        OnPropertyChanged(nameof(QueuePageTitle));
        OnPropertyChanged(nameof(PlaylistsPageTitle));
        OnPropertyChanged(nameof(NowPlayingPageTitle));
        OnPropertyChanged(nameof(SettingsPageTitle));
        OnPropertyChanged(nameof(SongCountText));
        OnPropertyChanged(nameof(QueueCountText));
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(HasSelectedPlaylistItems));
        OnPropertyChanged(nameof(IsSelectedPlaylistEmpty));
        OnPropertyChanged(nameof(QueueEmptyText));
        OnPropertyChanged(nameof(PlaylistEmptyTitle));
        OnPropertyChanged(nameof(PlaylistEmptyDescription));
        OnPropertyChanged(nameof(NoLyricsText));
        OnPropertyChanged(nameof(SourceLabel));
        OnPropertyChanged(nameof(SongAddToQueueText));
        OnPropertyChanged(nameof(SongActionsText));
        OnPropertyChanged(nameof(QueueUpdateCacheText));
        OnPropertyChanged(nameof(QueueRemoveText));
        OnPropertyChanged(nameof(PlaylistRemoveItemText));
        OnPropertyChanged(nameof(PlaylistPlayAllText));
        OnPropertyChanged(nameof(PlaylistRenameText));
        OnPropertyChanged(nameof(PlaylistActionsText));
        OnPropertyChanged(nameof(PlayerPreviousText));
        OnPropertyChanged(nameof(PlayerNextText));
        OnPropertyChanged(nameof(PlayerPlayPauseText));
        OnPropertyChanged(nameof(PlayerProgressText));
        OnPropertyChanged(nameof(PlayerVolumeText));
        OnPropertyChanged(nameof(ToggleThemeText));
        OnPropertyChanged(nameof(CloseNowPlayingText));
        OnPropertyChanged(nameof(CachedText));
    }

    internal void ResizeSidebar(double delta)
    {
        SidebarWidth = Math.Clamp(SidebarWidth + delta, 180, 360);
    }

    internal void ResizeNowPlayingPanel(double delta)
    {
        NowPlayingPanelWidth = Math.Clamp(NowPlayingPanelWidth - delta, 260, 520);
    }

    [RelayCommand]
    private void ShowSongs()
    {
        SelectedSection = MainWindowSection.Songs;
    }

    [RelayCommand]
    private void ShowQueue()
    {
        SelectedSection = MainWindowSection.Queue;
    }

    [RelayCommand]
    private void ShowPlaylist()
    {
        SelectedSection = MainWindowSection.Playlist;
    }

    [RelayCommand]
    private void ShowNowPlaying()
    {
        SelectedSection = MainWindowSection.NowPlaying;
    }

    [RelayCommand]
    private void RequestNowPlaying()
    {
        NowPlayingRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void CloseNowPlayingPanel()
    {
        IsNowPlayingPanelOpen = false;
    }

    [RelayCommand]
    private void OpenSettings()
    {
        SelectedSection = MainWindowSection.Settings;
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        var next = _settings.Value.Theme switch
        {
            AppTheme.System => AppTheme.Light,
            AppTheme.Light => AppTheme.Dark,
            _ => AppTheme.System
        };

        _settings.Value.Theme = next;
        _settings.Save();
        AppearanceService.Apply(next);
        Settings.RefreshThemeSelection();
    }

    [RelayCommand]
    private void PlaySelectedPlaylist()
    {
        if (PlaylistLibrary.SelectedPlaylist is { } playlist)
        {
            PlayPlaylist(playlist);
        }
    }

    public void AddSongToPlaylist(Song song, MusicPlaylist playlist)
    {
        AddItemToPlaylist(ToQueueItem(song), playlist);
    }

    public void AddSongToNewPlaylist(Song song)
    {
        AddItemToNewPlaylist(ToQueueItem(song));
    }
}

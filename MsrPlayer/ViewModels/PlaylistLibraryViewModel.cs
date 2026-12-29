using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MsrPlayer.Models;
using MsrPlayer.Services;

namespace MsrPlayer.ViewModels;

/// <summary>
/// Owns the user's playlists (create / rename / delete / add / remove) and
/// raises requests when the main view model has to touch the playback queue.
/// </summary>
public partial class PlaylistLibraryViewModel : ViewModelBase
{
    private readonly IPlaylistLibraryStore _store;
    private readonly ILocalizationService _localizationService;

    public ObservableCollection<MusicPlaylist> Playlists { get; } = new ObservableCollection<MusicPlaylist>();

    [ObservableProperty]
    private MusicPlaylist? _selectedPlaylist;

    [ObservableProperty]
    private bool _hasPlaylists;

    [ObservableProperty]
    private bool _hasSelection;

    /// <summary>Raised when the user wants a playlist loaded into the queue.</summary>
    public event EventHandler<MusicPlaylist>? LoadToQueueRequested;

    /// <summary>Raised when the user double-clicks a song inside a playlist.</summary>
    public event EventHandler<PlaylistItem>? PlayRequested;

    public PlaylistLibraryViewModel(IPlaylistLibraryStore store, ILocalizationService localizationService)
    {
        _store = store;
        _localizationService = localizationService;

        Playlists.CollectionChanged += (_, _) => HasPlaylists = Playlists.Count > 0;

        foreach (var playlist in _store.Load())
        {
            Playlists.Add(playlist);
        }

        HasPlaylists = Playlists.Count > 0;
        SelectedPlaylist = Playlists.FirstOrDefault();
    }

    partial void OnSelectedPlaylistChanged(MusicPlaylist? oldValue, MusicPlaylist? newValue)
    {
        if (oldValue != null)
        {
            oldValue.PropertyChanged -= OnPlaylistPropertyChanged;
        }

        if (newValue != null)
        {
            newValue.PropertyChanged += OnPlaylistPropertyChanged;
        }

        HasSelection = newValue != null;
    }

    private void OnPlaylistPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicPlaylist.Name) && sender is MusicPlaylist playlist)
        {
            playlist.UpdatedAt = DateTime.Now;
            Save();
        }
    }

    [RelayCommand]
    private void CreatePlaylist()
    {
        CreateNewPlaylist();
    }

    /// <summary>Creates a playlist with a generated name and selects it.</summary>
    public MusicPlaylist CreateNewPlaylist()
    {
        var playlist = new MusicPlaylist
        {
            Name = string.Format(_localizationService["Library_DefaultName"], Playlists.Count + 1)
        };

        Playlists.Add(playlist);
        SelectedPlaylist = playlist;
        Save();
        return playlist;
    }

    [RelayCommand]
    private void DeleteSelectedPlaylist()
    {
        if (SelectedPlaylist != null)
        {
            DeletePlaylist(SelectedPlaylist);
        }
    }

    public void DeletePlaylist(MusicPlaylist playlist)
    {
        var index = Playlists.IndexOf(playlist);
        if (index < 0)
        {
            return;
        }

        Playlists.Remove(playlist);
        SelectedPlaylist = Playlists.Count > 0
            ? Playlists[Math.Clamp(index, 0, Playlists.Count - 1)]
            : null;
        Save();
    }

    [RelayCommand]
    private void LoadSelectedToQueue()
    {
        if (SelectedPlaylist != null)
        {
            LoadToQueueRequested?.Invoke(this, SelectedPlaylist);
        }
    }

    [RelayCommand]
    private void PlayItem(PlaylistItem? item)
    {
        if (item != null)
        {
            PlayRequested?.Invoke(this, item);
        }
    }

    [RelayCommand]
    public void RemoveItem(PlaylistItem? item)
    {
        if (item == null || SelectedPlaylist == null)
        {
            return;
        }

        if (SelectedPlaylist.Items.Remove(item))
        {
            SelectedPlaylist.UpdatedAt = DateTime.Now;
            Save();
        }
    }

    [RelayCommand]
    private void ClearSelectedPlaylist()
    {
        if (SelectedPlaylist is not { } playlist || playlist.Items.Count == 0)
        {
            return;
        }

        playlist.Items.Clear();
        playlist.UpdatedAt = DateTime.Now;
        Save();
    }

    /// <summary>
    /// Adds a queue item to the selected playlist. Returns false when the item
    /// is already there or no playlist is selected.
    /// </summary>
    public bool AddItem(PlaylistItem item)
    {
        return SelectedPlaylist != null && AddItemTo(SelectedPlaylist, item);
    }

    /// <summary>
    /// Adds an item to a specific playlist. Returns false when it is already there.
    /// </summary>
    public bool AddItemTo(MusicPlaylist playlist, PlaylistItem item)
    {
        var sourceId = string.IsNullOrEmpty(item.SourceId) ? MonsterSirenSource.SourceId : item.SourceId;
        if (playlist.Items.Any(i => i.Cid == item.Cid && i.SourceId == sourceId))
        {
            return false;
        }

        playlist.Items.Add(new PlaylistItem
        {
            SourceId = sourceId,
            Cid = item.Cid,
            Name = item.Name,
            Artist = item.Artist
        });
        playlist.UpdatedAt = DateTime.Now;
        Save();
        return true;
    }

    private void Save()
    {
        _store.Save(Playlists.ToList());
    }
}

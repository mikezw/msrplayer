using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MsrPlayer.Models;
using MsrPlayer.Services;
using Velopack;
using Velopack.Exceptions;

namespace MsrPlayer.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IReadOnlyList<IMusicSource> _sources;
    private readonly IAudioPlayer _audioService;
    private readonly IPlaylistStore _playlistService;
    private readonly IConfigStore _configService;
    private readonly ICacheStore _cacheService;
    private readonly IUpdateService _updateService;
    private readonly ILocalizationService _localizationService;
    private PlayerConfig _config;
    private SongDetail? _currentSongDetail;
    private List<Song> _allSongs = new List<Song>();
    private UpdateInfo? _updateInfo;

    /// <summary>Incremented on every source switch so a stale in-flight load
    /// cannot overwrite the list of the source the user selected afterwards.</summary>
    private int _sourceLoadGeneration;

    /// <summary>True while the user is dragging the seek slider; timer-driven
    /// position pushes are suppressed so the thumb does not fight the drag.</summary>
    private bool _isUserSeeking;

    /// <summary>Debounces config writes while the volume slider is dragged.</summary>
    private DispatcherTimer? _configSaveTimer;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private ObservableCollection<Song> _songs = new ObservableCollection<Song>();

    /// <summary>Row selected in the song list (ListBox selection).</summary>
    [ObservableProperty]
    private Song? _selectedSong;

    [ObservableProperty]
    private ObservableCollection<PlaylistItem> _playlist = new ObservableCollection<PlaylistItem>();

    /// <summary>Row selected in the playback queue (ListBox selection).</summary>
    [ObservableProperty]
    private PlaylistItem? _selectedQueueItem;

    [ObservableProperty]
    private int _currentIndex = -1;

    [ObservableProperty]
    private string _currentSongName = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private double _volume;

    [ObservableProperty]
    private PlayMode _currentMode;

    [ObservableProperty]
    private double _currentPosition;

    [ObservableProperty]
    private string _currentTimeText = "00:00";

    [ObservableProperty]
    private string _totalTimeText = "00:00";

    [ObservableProperty]
    private bool _enableCache;

    [ObservableProperty]
    private bool _isUpdateVisible;

    [ObservableProperty]
    private string _updateBannerText = string.Empty;

    [ObservableProperty]
    private string _updateButtonText = string.Empty;

    [ObservableProperty]
    private bool _isUpdating;

    [ObservableProperty]
    private double _updateProgress;

    /// <summary>All registered sources, in registration order.</summary>
    public IReadOnlyList<IMusicSource> Sources => _sources;

    /// <summary>The source whose song list is currently shown in the left panel.</summary>
    [ObservableProperty]
    private IMusicSource? _selectedSource;

    /// <summary>Lyrics panel state: rendered rows and the highlighted line.</summary>
    public LyricsViewModel Lyrics { get; }

    /// <summary>User playlists (separate from the playback queue).</summary>
    public PlaylistLibraryViewModel PlaylistLibrary { get; }

    /// <summary>True while the queue panel is shown in the right column.</summary>
    [ObservableProperty]
    private bool _isQueueTabActive = true;

    public bool IsLibraryTabActive => !IsQueueTabActive;

    #region Localized UI text properties

    public string SongListTitle => _localizationService["Common_SongList"];

    public string DoubleClickToAddHint => _localizationService["Common_DoubleClickToAdd"];

    public string SearchPlaceholder => _localizationService["Common_SearchPlaceholder"];

    public string NowPlayingTitle => _localizationService["Common_NowPlaying"];

    public string LyricsTitle => _localizationService["Common_Lyrics"];

    public string PlaylistTitle => _localizationService["Common_Playlist"];

    public string PlaylistHint => _localizationService["Common_PlaylistHint"];

    public string LanguageButtonText => _localizationService["Common_LanguageButton"];

    public string SelectCacheDirectoryTitle => _localizationService["Common_SelectCacheDirectory"];

    public string QueueTabTitle => _localizationService["Common_Queue"];

    public string LibraryTabTitle => _localizationService["Common_Library"];

    public string LibraryNewText => _localizationService["Library_New"];

    public string LibraryDeleteText => _localizationService["Library_Delete"];

    public string LibraryLoadToQueueText => _localizationService["Library_LoadToQueue"];

    public string LibraryAddCurrentText => _localizationService["Library_AddCurrent"];

    public string LibraryEmptyText => _localizationService["Library_Empty"];

    public string LibraryHintText => _localizationService["Library_Hint"];

    public string ThemeButtonText => _config.Theme switch
    {
        AppTheme.Light => _localizationService["Common_ThemeLight"],
        AppTheme.Dark => _localizationService["Common_ThemeDark"],
        _ => _localizationService["Common_ThemeSystem"]
    };

    public string MenuPlayNowText => _localizationService["Menu_PlayNow"];

    public string MenuAddToQueueText => _localizationService["Menu_AddToQueue"];

    public string MenuAddToPlaylistText => _localizationService["Menu_AddToPlaylist"];

    public string MenuPlayAllText => _localizationService["Menu_PlayAll"];

    public string MenuNewPlaylistText => _localizationService["Library_New"];

    public string MenuDeletePlaylistText => _localizationService["Menu_DeletePlaylist"];

    #endregion

    public string LoopModeText
    {
        get
        {
            return CurrentMode switch
            {
                PlayMode.Sequence => _localizationService["Player_LoopSequence"],
                PlayMode.LoopOne => _localizationService["Player_LoopOne"],
                PlayMode.LoopAll => _localizationService["Player_LoopAll"],
                _ => _localizationService["Player_LoopSequence"]
            };
        }
    }

    public string CacheModeText
    {
        get
        {
            return EnableCache
                ? _localizationService["Player_CacheEnabled"]
                : _localizationService["Player_CacheDisabled"];
        }
    }

    public MainWindowViewModel(
        IEnumerable<IMusicSource> sources,
        IAudioPlayer audioService,
        IPlaylistStore playlistService,
        IConfigStore configService,
        LyricService lyricService,
        ICacheStore cacheService,
        IPlaylistLibraryStore playlistLibraryStore,
        IUpdateService updateService,
        ILocalizationService localizationService)
    {
        _sources = sources.ToList();

        // Assigned directly on purpose: the generated property setter would
        // fire OnSelectedSourceChanged and start loading before the remaining
        // services are wired up.
#pragma warning disable MVVMTK0034
        _selectedSource = _sources.FirstOrDefault();
#pragma warning restore MVVMTK0034

        _audioService = audioService;
        _playlistService = playlistService;
        _configService = configService;
        _cacheService = cacheService;
        _updateService = updateService;
        _localizationService = localizationService;
        Lyrics = new LyricsViewModel(lyricService);

        PlaylistLibrary = new PlaylistLibraryViewModel(playlistLibraryStore, localizationService);
        PlaylistLibrary.LoadToQueueRequested += (_, playlist) => LoadPlaylist(playlist);
        PlaylistLibrary.PlayRequested += (_, item) => PlayPlaylistItem(item);

        _config = _configService.Load();
        _volume = _config.Volume;
        _currentMode = _config.PlayMode;
        _enableCache = _config.EnableCache;
        ApplyTheme();

        _localizationService.LanguageChanged += OnLanguageChanged;
        _localizationService.ChangeLanguage(_config.Language);
        RefreshLocalizedTexts();

        if (!string.IsNullOrEmpty(_config.CacheDirectory))
        {
            _cacheService.CacheDirectory = _config.CacheDirectory;
        }

        _audioService.PlaybackEnded += OnPlaybackEnded;
        _audioService.StateChanged += OnStateChanged;
        _audioService.PositionChanged += OnPositionChanged;
        _audioService.Volume = (float)(Volume / 100f);

        LoadDataAsync();
        _ = CheckForUpdateAsync(silent: true);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(RefreshLocalizedTexts);
    }

    private void RefreshLocalizedTexts()
    {
        OnPropertyChanged(nameof(LoopModeText));
        OnPropertyChanged(nameof(CacheModeText));
        OnPropertyChanged(nameof(SongListTitle));
        OnPropertyChanged(nameof(DoubleClickToAddHint));
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(NowPlayingTitle));
        OnPropertyChanged(nameof(LyricsTitle));
        OnPropertyChanged(nameof(PlaylistTitle));
        OnPropertyChanged(nameof(PlaylistHint));
        OnPropertyChanged(nameof(LanguageButtonText));
        OnPropertyChanged(nameof(SelectCacheDirectoryTitle));
        OnPropertyChanged(nameof(QueueTabTitle));
        OnPropertyChanged(nameof(LibraryTabTitle));
        OnPropertyChanged(nameof(LibraryNewText));
        OnPropertyChanged(nameof(LibraryDeleteText));
        OnPropertyChanged(nameof(LibraryLoadToQueueText));
        OnPropertyChanged(nameof(LibraryAddCurrentText));
        OnPropertyChanged(nameof(LibraryEmptyText));
        OnPropertyChanged(nameof(LibraryHintText));
        OnPropertyChanged(nameof(ThemeButtonText));
        OnPropertyChanged(nameof(MenuPlayNowText));
        OnPropertyChanged(nameof(MenuAddToQueueText));
        OnPropertyChanged(nameof(MenuAddToPlaylistText));
        OnPropertyChanged(nameof(MenuPlayAllText));
        OnPropertyChanged(nameof(MenuNewPlaylistText));
        OnPropertyChanged(nameof(MenuDeletePlaylistText));

        // Refresh the update banner too, but never while a download is running:
        // that view is owned by the download progress flow.
        if (_updateInfo != null && !IsUpdating)
        {
            var latestVersion = _updateInfo.TargetFullRelease.Version.ToString();
            UpdateBannerText = _localizationService.Format("Update_NewVersionFound", latestVersion);
            UpdateButtonText = _localizationService["Update_DownloadButton"];
        }

        // Re-render the status line: the previous message is a formatted runtime
        // string and cannot be retranslated after the fact, so show the summary
        // for the current list state instead.
        StatusText = string.IsNullOrWhiteSpace(SearchText)
            ? _localizationService.Format("Status_TotalSongsWithPlaylist", _allSongs.Count, Playlist.Count)
            : _localizationService.Format("Status_SearchResult", Songs.Count, _allSongs.Count);
    }

    partial void OnSelectedSourceChanged(IMusicSource? value)
    {
        if (value == null)
        {
            return;
        }

        // Clear the search so the user is not left in a "no results in this
        // source" state caused by a query typed for the previous source.
        SearchText = string.Empty;
        _ = LoadSourceAsync(value);
    }

    partial void OnIsQueueTabActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(IsLibraryTabActive));
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        var newLanguage = _config.Language == AppLanguage.English
            ? AppLanguage.ChineseSimplified
            : AppLanguage.English;

        _localizationService.ChangeLanguage(newLanguage);
        _config.Language = newLanguage;
        _configService.Save(_config);
    }

    /// <summary>
    /// Cycles the color theme: follow system → light → dark.
    /// </summary>
    [RelayCommand]
    private void ToggleTheme()
    {
        _config.Theme = _config.Theme switch
        {
            AppTheme.System => AppTheme.Light,
            AppTheme.Light => AppTheme.Dark,
            _ => AppTheme.System
        };

        _configService.Save(_config);
        ApplyTheme();
        OnPropertyChanged(nameof(ThemeButtonText));
    }

    private void ApplyTheme()
    {
        if (Application.Current == null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = _config.Theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    partial void OnVolumeChanged(double value)
    {
        _audioService.Volume = (float)(value / 100f);
        _config.Volume = value;

        // Dragging the slider fires many updates; persist after the user stops
        // moving instead of writing config.json on every tick.
        _configSaveTimer ??= CreateConfigSaveTimer();
        _configSaveTimer.Stop();
        _configSaveTimer.Start();
    }

    private DispatcherTimer CreateConfigSaveTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _configService.Save(_config);
        };
        return timer;
    }

    partial void OnCurrentModeChanged(PlayMode value)
    {
        _config.PlayMode = value;
        _configService.Save(_config);
        OnPropertyChanged(nameof(LoopModeText));
    }

    partial void OnEnableCacheChanged(bool value)
    {
        _config.EnableCache = value;
        _configService.Save(_config);
        OnPropertyChanged(nameof(CacheModeText));
        StatusText = value
            ? _localizationService["Status_CacheModeEnabled"]
            : _localizationService["Status_CacheModeDisabled"];
    }

    partial void OnSearchTextChanged(string value)
    {
        FilterSongs();
    }

    internal static bool SongMatches(Song song, string searchText)
    {
        return (!string.IsNullOrEmpty(song.Name) && song.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            || song.ArtistDisplay.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }

    private void FilterSongs()
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            Songs = new ObservableCollection<Song>(_allSongs);
        }
        else
        {
            var filtered = _allSongs.Where(s => SongMatches(s, SearchText)).ToList();
            Songs = new ObservableCollection<Song>(filtered);
        }

        StatusText = string.IsNullOrWhiteSpace(SearchText)
            ? _localizationService.Format("Status_TotalSongs", _allSongs.Count)
            : _localizationService.Format("Status_SearchResult", Songs.Count, _allSongs.Count);
    }

    [RelayCommand]
    private void ToggleCacheMode()
    {
        EnableCache = !EnableCache;
    }

    [RelayCommand]
    private void ShowQueueTab()
    {
        IsQueueTabActive = true;
    }

    [RelayCommand]
    private void ShowLibraryTab()
    {
        IsQueueTabActive = false;
    }

    public void SetCacheDirectory(string path)
    {
        _config.CacheDirectory = path;
        _configService.Save(_config);
        _cacheService.CacheDirectory = path;
        UpdateCacheStatus();
        StatusText = _localizationService.Format("Status_CacheDirectorySet", path);
    }

    private string FormatTime(TimeSpan time)
    {
        return $"{(int)time.TotalMinutes:D2}:{time.Seconds:D2}";
    }

    private void UpdateTimeText()
    {
        CurrentTimeText = FormatTime(_audioService.CurrentTime);
        TotalTimeText = FormatTime(_audioService.TotalTime);
    }

    private void OnPositionChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_isUserSeeking)
            {
                // Don't overwrite the slider while the user is dragging it.
                return;
            }

            if (_audioService.TotalTime > TimeSpan.Zero)
            {
                CurrentPosition = _audioService.CurrentTime.TotalMilliseconds / _audioService.TotalTime.TotalMilliseconds * 100;
            }
            UpdateTimeText();
            UpdateCurrentLyric();
        });
    }

    /// <summary>
    /// Marks the start of a user drag on the seek slider: position updates
    /// from the playback timer are suppressed until <see cref="EndUserSeek"/>.
    /// </summary>
    public void BeginUserSeek()
    {
        _isUserSeeking = true;
    }

    /// <summary>
    /// Seeks to the given progress percentage (0-100) and resumes
    /// timer-driven position updates.
    /// </summary>
    public void EndUserSeek(double percent)
    {
        _isUserSeeking = false;

        var total = _audioService.TotalTime;
        if (total <= TimeSpan.Zero)
        {
            return;
        }

        var clamped = Math.Clamp(percent, 0, 100);
        var position = TimeSpan.FromMilliseconds(total.TotalMilliseconds * clamped / 100);
        _audioService.Seek(position);
    }

    private void UpdateCurrentLyric()
    {
        Lyrics.UpdatePosition(_audioService.CurrentTime);
    }

    private void UpdatePlayingIndicator(int newIndex)
    {
        for (int i = 0; i < Playlist.Count; i++)
        {
            Playlist[i].IsPlaying = (i == newIndex);
        }
    }

    private async void LoadDataAsync()
    {
        try
        {
            // Load the saved playlist once; its items may belong to any source.
            var savedPlaylist = _playlistService.Load();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Playlist.Clear();
                foreach (var item in savedPlaylist)
                {
                    Playlist.Add(item);
                }
                UpdateCacheStatus();
            });

            if (SelectedSource != null)
            {
                await LoadSourceAsync(SelectedSource);
            }
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                StatusText = _localizationService.Format("Status_LoadFailed", ex.Message);
            });
        }
    }

    /// <summary>
    /// Loads one source's song list: cached copy first for fast startup, then a
    /// background refresh that annotates new/removed songs. Results from a
    /// source the user switched away from are discarded.
    /// </summary>
    private async Task LoadSourceAsync(IMusicSource source)
    {
        var generation = ++_sourceLoadGeneration;

        var cachedSongs = _cacheService.GetSongListCache(source.Id) ?? new List<Song>();
        StampSourceId(cachedSongs, source.Id);

        if (cachedSongs.Count > 0)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != _sourceLoadGeneration)
                {
                    return;
                }

                _allSongs = cachedSongs;
                FilterSongs();
                StatusText = _localizationService["Status_LoadingCachedList"];
            });
        }

        try
        {
            var latestSongs = await source.GetSongsAsync();
            if (latestSongs.Count == 0 || generation != _sourceLoadGeneration)
            {
                return;
            }

            StampSourceId(latestSongs, source.Id);

            var hasExistingList = cachedSongs.Count > 0;
            var latestCids = new HashSet<string>(latestSongs.Select(s => s.Cid));
            int newCount = 0;
            int removedCount = 0;

            if (hasExistingList)
            {
                var cachedCids = new HashSet<string>(cachedSongs.Select(s => s.Cid));

                // Mark songs that are not in the cached list as new
                foreach (var song in latestSongs)
                {
                    if (!cachedCids.Contains(song.Cid))
                    {
                        song.Status = SongStatus.New;
                        newCount++;
                    }
                }

                // Keep songs that disappeared from the latest list and mark them as removed.
                // Songs without playable cache are flagged as unavailable and cannot be added.
                var removedSongs = cachedSongs
                    .Where(s => !latestCids.Contains(s.Cid))
                    .Select(s =>
                    {
                        s.Status = SongStatus.Removed;
                        s.IsUnavailable = !HasPlayableCache(source.Id, s.Cid);
                        return s;
                    })
                    .ToList();
                removedCount = removedSongs.Count;

                latestSongs.AddRange(removedSongs);
            }

            // Cache only the clean latest list so removed songs do not reappear on next startup
            _cacheService.SaveSongListCache(
                source.Id,
                latestSongs.Where(s => s.Status != SongStatus.Removed).ToList());

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != _sourceLoadGeneration)
                {
                    return;
                }

                _allSongs = latestSongs;
                FilterSongs();

                StatusText = hasExistingList && (newCount > 0 || removedCount > 0)
                    ? _localizationService.Format("Status_ListUpdated", newCount, removedCount)
                    : _localizationService.Format("Status_TotalSongsWithPlaylist", _allSongs.Count, Playlist.Count);
            });
        }
        catch (Exception ex)
        {
            // A failed background refresh should not break the cached list already shown
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != _sourceLoadGeneration)
                {
                    return;
                }

                StatusText = _localizationService.Format("Status_RefreshFailed", ex.Message);
            });
        }
    }

    /// <summary>
    /// Backfills SourceId on songs that predate multi-source support (song list
    /// caches written by older versions contain no SourceId).
    /// </summary>
    private static void StampSourceId(IEnumerable<Song> songs, string sourceId)
    {
        foreach (var song in songs)
        {
            if (string.IsNullOrEmpty(song.SourceId))
            {
                song.SourceId = sourceId;
            }
        }
    }

    /// <summary>
    /// Resolves the source of a playlist item. Items saved before multi-source
    /// support carry no SourceId and belong to the first registered source.
    /// Returns null when the item names a source that is no longer registered.
    /// </summary>
    private IMusicSource? ResolveSource(string? sourceId)
    {
        if (string.IsNullOrEmpty(sourceId))
        {
            return _sources.FirstOrDefault();
        }

        return _sources.FirstOrDefault(s => s.Id == sourceId);
    }

    private void UpdateCacheStatus()
    {
        for (int i = 0; i < Playlist.Count; i++)
        {
            var item = Playlist[i];
            var sourceId = GetItemSourceId(item);
            if (_cacheService.HasSongDetailCache(sourceId, item.Cid))
            {
                var detail = _cacheService.GetSongDetailCache(sourceId, item.Cid);
                if (detail != null && !string.IsNullOrEmpty(detail.SourceUrl))
                {
                    item.IsCached = _cacheService.HasAudioCache(sourceId, item.Cid, detail.SourceUrl);
                }
            }
            else
            {
                item.IsCached = false;
            }
        }
    }

    /// <summary>
    /// Source id of a playlist item; legacy items predate multi-source support
    /// and belong to the default source.
    /// </summary>
    private static string GetItemSourceId(PlaylistItem item)
    {
        return string.IsNullOrEmpty(item.SourceId) ? MonsterSirenSource.SourceId : item.SourceId;
    }

    /// <summary>
    /// Source id of a song list entry; legacy entries predate multi-source
    /// support and belong to the default source.
    /// </summary>
    private static string GetSongSourceId(Song song)
    {
        return string.IsNullOrEmpty(song.SourceId) ? MonsterSirenSource.SourceId : song.SourceId;
    }

    /// <summary>
    /// Returns true when a song has both a cached detail (with playback URL)
    /// and cached audio, so it remains playable even if removed from the store.
    /// </summary>
    private bool HasPlayableCache(string sourceId, string cid)
    {
        if (!_cacheService.HasSongDetailCache(sourceId, cid))
        {
            return false;
        }

        var detail = _cacheService.GetSongDetailCache(sourceId, cid);
        return detail != null
            && !string.IsNullOrEmpty(detail.SourceUrl)
            && _cacheService.HasAudioCache(sourceId, cid, detail.SourceUrl);
    }

    [RelayCommand]
    private void AddToPlaylist(Song? song)
    {
        if (song == null)
        {
            return;
        }

        // Removed songs without playable cache cannot be added
        if (song.IsUnavailable)
        {
            StatusText = _localizationService["Status_SongUnavailable"];
            return;
        }

        if (Playlist.Any(p => p.Cid == song.Cid && GetItemSourceId(p) == GetSongSourceId(song)))
        {
            return;
        }

        var newItem = new PlaylistItem
        {
            SourceId = GetSongSourceId(song),
            Cid = song.Cid,
            Name = song.Name,
            Artist = string.IsNullOrEmpty(song.ArtistDisplay)
                ? _localizationService["Common_UnknownArtist"]
                : song.ArtistDisplay,
            IsPlaying = false,
            IsCached = false
        };

        Playlist.Add(newItem);
        SavePlaylist();
        StatusText = _localizationService.Format("Status_AddedToPlaylist", song.Name, Playlist.Count);
    }

    /// <summary>
    /// Adds the currently playing song to the selected library playlist.
    /// </summary>
    [RelayCommand]
    private void AddCurrentToPlaylist()
    {
        if (CurrentIndex < 0 || CurrentIndex >= Playlist.Count)
        {
            StatusText = _localizationService["Status_NoSongPlaying"];
            return;
        }

        if (PlaylistLibrary.SelectedPlaylist == null)
        {
            StatusText = _localizationService["Status_NoPlaylistSelected"];
            return;
        }

        var item = Playlist[CurrentIndex];
        StatusText = PlaylistLibrary.AddItem(item)
            ? _localizationService.Format("Status_AddedToLibrary", item.Name)
            : _localizationService.Format("Status_AlreadyInLibrary", item.Name);
    }

    /// <summary>Plays a song from a library playlist (added to the queue if missing).</summary>
    public void PlayLibraryItem(PlaylistItem item)
    {
        PlayPlaylistItem(item);
    }

    /// <summary>Removes a song from the selected library playlist.</summary>
    public void RemoveLibraryItem(PlaylistItem item)
    {
        PlaylistLibrary.RemoveItem(item);
    }

    /// <summary>Replaces the playback queue with the items of a playlist.</summary>
    public void LoadPlaylist(MusicPlaylist playlist)
    {
        Playlist.Clear();

        foreach (var item in playlist.Items)
        {
            Playlist.Add(new PlaylistItem
            {
                SourceId = string.IsNullOrEmpty(item.SourceId) ? MonsterSirenSource.SourceId : item.SourceId,
                Cid = item.Cid,
                Name = item.Name,
                Artist = item.Artist
            });
        }

        CurrentIndex = -1;
        CurrentSongName = string.Empty;
        UpdatePlayingIndicator(-1);
        UpdateCacheStatus();
        SavePlaylist();
        StatusText = _localizationService.Format("Status_LibraryLoaded", playlist.Name);
    }

    private void PlayPlaylistItem(PlaylistItem item)
    {
        var sourceId = string.IsNullOrEmpty(item.SourceId) ? MonsterSirenSource.SourceId : item.SourceId;
        var queueItem = Playlist.FirstOrDefault(p => p.Cid == item.Cid && GetItemSourceId(p) == sourceId);

        if (queueItem == null)
        {
            queueItem = new PlaylistItem
            {
                SourceId = sourceId,
                Cid = item.Cid,
                Name = item.Name,
                Artist = item.Artist
            };
            Playlist.Add(queueItem);
            SavePlaylist();
        }

        _ = PlaySongAtIndex(Playlist.IndexOf(queueItem));
    }

    /// <summary>Plays a song from the song list directly.</summary>
    public void PlaySongNow(Song song)
    {
        PlayPlaylistItem(ToQueueItem(song));
    }

    /// <summary>Queues a song from the song list.</summary>
    public void QueueSong(Song song)
    {
        AddToPlaylistCommand.Execute(song);
    }

    /// <summary>Adds a song or queue item to a specific playlist.</summary>
    public void AddItemToPlaylist(PlaylistItem item, MusicPlaylist playlist)
    {
        StatusText = PlaylistLibrary.AddItemTo(playlist, item)
            ? _localizationService.Format("Status_AddedToLibrary", item.Name)
            : _localizationService.Format("Status_AlreadyInLibrary", item.Name);
    }

    /// <summary>Creates a playlist and adds the item to it.</summary>
    public void AddItemToNewPlaylist(PlaylistItem item)
    {
        AddItemToPlaylist(item, PlaylistLibrary.CreateNewPlaylist());
    }

    /// <summary>Loads a playlist into the queue and starts playing it.</summary>
    public void PlayPlaylist(MusicPlaylist playlist)
    {
        LoadPlaylist(playlist);

        if (Playlist.Count > 0)
        {
            _ = PlaySongAtIndex(0);
        }
    }

    public void DeletePlaylist(MusicPlaylist playlist)
    {
        PlaylistLibrary.DeletePlaylist(playlist);
    }

    private static PlaylistItem ToQueueItem(Song song) => new()
    {
        SourceId = string.IsNullOrEmpty(song.SourceId) ? MonsterSirenSource.SourceId : song.SourceId,
        Cid = song.Cid,
        Name = song.Name,
        Artist = song.ArtistDisplay
    };

    private async Task<SongDetail?> GetSongDetailWithCache(IMusicSource source, string cid)
    {
        if (_cacheService.HasSongDetailCache(source.Id, cid))
        {
            var cachedDetail = _cacheService.GetSongDetailCache(source.Id, cid);
            if (cachedDetail != null)
            {
                if (string.IsNullOrEmpty(cachedDetail.SourceId))
                {
                    cachedDetail.SourceId = source.Id;
                }

                return cachedDetail;
            }
        }

        var detail = await source.GetSongDetailAsync(cid);
        if (detail != null)
        {
            detail.SourceId = source.Id;
            _cacheService.SaveSongDetailCache(source.Id, cid, detail);
        }

        return detail;
    }

    private async Task<string> GetLyricWithCache(IMusicSource source, SongDetail detail)
    {
        var cid = detail.Cid;

        if (_cacheService.HasLyricCache(source.Id, cid))
        {
            var cachedLyric = _cacheService.GetLyricCache(source.Id, cid);
            if (!string.IsNullOrEmpty(cachedLyric))
            {
                return cachedLyric;
            }
        }

        var lrcContent = await source.GetLyricAsync(cid, detail);
        if (!string.IsNullOrEmpty(lrcContent))
        {
            _cacheService.SaveLyricCache(source.Id, cid, lrcContent);
        }

        return lrcContent;
    }

    private async Task PlaySongAtIndex(int index)
    {
        if (index < 0 || index >= Playlist.Count)
        {
            return;
        }

        var item = Playlist[index];
        string songName = item.Name;
        var source = ResolveSource(item.SourceId);

        if (source == null)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                StatusText = _localizationService["Status_SourceUnavailable"];
            });
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            CurrentIndex = index;
            CurrentSongName = songName;
            StatusText = _localizationService.Format("Status_FetchingSong", songName);
            UpdatePlayingIndicator(index);
            CurrentPosition = 0;
            CurrentTimeText = "00:00";
            TotalTimeText = "00:00";
            Lyrics.Clear();
        });

        try
        {
            var detail = await GetSongDetailWithCache(source, item.Cid);

            if (detail == null || string.IsNullOrEmpty(detail.SourceUrl))
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    StatusText = _localizationService["Status_NoPlaybackUrl"];
                });
                return;
            }

            _currentSongDetail = detail;

            if (!string.IsNullOrEmpty(detail.LyricUrl))
            {
                try
                {
                    var lrcContent = await GetLyricWithCache(source, detail);

                    if (!string.IsNullOrEmpty(lrcContent))
                    {
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            Lyrics.SetLrc(lrcContent);
                        });
                    }
                }
                catch
                {
                }
            }

            string playUrl;
            if (_cacheService.HasAudioCache(source.Id, item.Cid, detail.SourceUrl))
            {
                playUrl = _cacheService.GetAudioCachePath(source.Id, item.Cid, detail.SourceUrl);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    item.IsCached = true;
                    StatusText = _localizationService.Format("Status_PlayingCached", songName);
                });
            }
            else
            {
                playUrl = detail.SourceUrl;
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    StatusText = EnableCache
                        ? _localizationService.Format("Status_PlayingStreamAndCache", songName)
                        : _localizationService.Format("Status_PlayingStreaming", songName);
                });

                if (EnableCache)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await _cacheService.DownloadAndCacheAudio(source.Id, item.Cid, detail.SourceUrl);
                            await Dispatcher.UIThread.InvokeAsync(() =>
                            {
                                item.IsCached = true;
                            });
                        }
                        catch
                        {
                        }
                    });
                }
            }

            await _audioService.PlayAsync(playUrl);
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                StatusText = _localizationService.Format("Status_PlayFailed", ex.Message);
            });
        }
    }

    [RelayCommand]
    private async Task PlayItem(PlaylistItem? item)
    {
        if (item == null)
        {
            return;
        }

        var index = Playlist.IndexOf(item);
        if (index >= 0)
        {
            await PlaySongAtIndex(index);
        }
    }

    [RelayCommand]
    private void RemoveItem(PlaylistItem? item)
    {
        if (item == null)
        {
            return;
        }

        var index = Playlist.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        bool wasPlaying = item.IsPlaying;
        Playlist.RemoveAt(index);

        if (wasPlaying)
        {
            _audioService.Stop();
            CurrentIndex = -1;
            CurrentSongName = string.Empty;
            UpdatePlayingIndicator(-1);
            CurrentPosition = 0;
            CurrentTimeText = "00:00";
            TotalTimeText = "00:00";
        }
        else if (index < CurrentIndex)
        {
            CurrentIndex--;
        }

        SavePlaylist();
        StatusText = _localizationService.Format("Status_PlaylistCount", Playlist.Count);
    }

    [RelayCommand]
    private async Task UpdateCache(PlaylistItem? item)
    {
        if (item == null)
        {
            return;
        }

        var source = ResolveSource(item.SourceId);
        if (source == null)
        {
            StatusText = _localizationService["Status_SourceUnavailable"];
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            StatusText = _localizationService.Format("Status_UpdatingCache", item.Name);
        });

        try
        {
            var detail = await source.GetSongDetailAsync(item.Cid);

            if (detail == null || string.IsNullOrEmpty(detail.SourceUrl))
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    StatusText = _localizationService["Status_NoPlaybackUrl"];
                });
                return;
            }

            detail.SourceId = source.Id;

            // Capture the previous URL before overwriting the cached detail,
            // otherwise the "old" value would already be the new one.
            var oldSourceUrl = _cacheService.GetSongDetailCache(source.Id, item.Cid)?.SourceUrl ?? string.Empty;

            _cacheService.SaveSongDetailCache(source.Id, item.Cid, detail);

            if (!string.IsNullOrEmpty(detail.LyricUrl))
            {
                var lrcContent = await source.GetLyricAsync(item.Cid, detail);
                if (!string.IsNullOrEmpty(lrcContent))
                {
                    _cacheService.SaveLyricCache(source.Id, item.Cid, lrcContent);
                }
            }

            if (!string.IsNullOrEmpty(oldSourceUrl) && oldSourceUrl != detail.SourceUrl)
            {
                _cacheService.DeleteAudioCache(source.Id, item.Cid, oldSourceUrl);
            }

            await _cacheService.DownloadAndCacheAudio(source.Id, item.Cid, detail.SourceUrl);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                item.IsCached = true;
                StatusText = _localizationService.Format("Status_CacheUpdated", item.Name);
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                StatusText = _localizationService.Format("Status_CacheUpdateFailed", ex.Message);
            });
        }
    }

    [RelayCommand]
    private async Task TogglePlay()
    {
        if (_audioService.State == PlaybackState.Playing)
        {
            _audioService.Pause();
        }
        else if (_audioService.State == PlaybackState.Paused)
        {
            _audioService.Resume();
        }
        else if (Playlist.Count > 0)
        {
            await PlaySongAtIndex(CurrentIndex < 0 ? 0 : CurrentIndex);
        }
    }

    [RelayCommand]
    private async Task Next()
    {
        if (Playlist.Count == 0)
        {
            return;
        }

        int nextIndex;
        if (CurrentIndex < Playlist.Count - 1)
        {
            nextIndex = CurrentIndex + 1;
        }
        else if (CurrentMode == PlayMode.LoopAll)
        {
            nextIndex = 0;
        }
        else
        {
            return;
        }

        await PlaySongAtIndex(nextIndex);
    }

    [RelayCommand]
    private async Task Prev()
    {
        if (Playlist.Count == 0)
        {
            return;
        }

        int prevIndex;
        if (CurrentIndex > 0)
        {
            prevIndex = CurrentIndex - 1;
        }
        else if (CurrentMode == PlayMode.LoopAll)
        {
            prevIndex = Playlist.Count - 1;
        }
        else
        {
            return;
        }

        await PlaySongAtIndex(prevIndex);
    }

    [RelayCommand]
    private void ToggleLoopMode()
    {
        CurrentMode = CurrentMode switch
        {
            PlayMode.Sequence => PlayMode.LoopOne,
            PlayMode.LoopOne => PlayMode.LoopAll,
            PlayMode.LoopAll => PlayMode.Sequence,
            _ => PlayMode.Sequence
        };
        StatusText = _localizationService.Format("Status_PlayMode", LoopModeText);
    }

    private void SavePlaylist()
    {
        var itemsToSave = Playlist.Select(p => new PlaylistItem
        {
            SourceId = p.SourceId,
            Cid = p.Cid,
            Name = p.Name,
            Artist = p.Artist
        }).ToList();
        _playlistService.Save(itemsToSave);
    }

    private async void OnPlaybackEnded(object? sender, EventArgs e)
    {
        if (CurrentMode == PlayMode.LoopOne && CurrentIndex >= 0)
        {
            await PlaySongAtIndex(CurrentIndex);
            return;
        }

        if (CurrentIndex < Playlist.Count - 1)
        {
            await PlaySongAtIndex(CurrentIndex + 1);
        }
        else if (CurrentMode == PlayMode.LoopAll)
        {
            await PlaySongAtIndex(0);
        }
        else
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                CurrentIndex = -1;
                CurrentSongName = string.Empty;
                UpdatePlayingIndicator(-1);
                CurrentPosition = 0;
                CurrentTimeText = "00:00";
                TotalTimeText = "00:00";
                StatusText = _localizationService["Status_PlaybackComplete"];
            });
        }
    }

    private void OnStateChanged(object? sender, PlaybackState state)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsPlaying = state == PlaybackState.Playing;
        });
    }

    private async Task CheckForUpdateAsync(bool silent)
    {
        if (!silent)
        {
            UpdateBannerText = _localizationService["Update_Checking"];
            IsUpdateVisible = true;
        }

        try
        {
            var info = await _updateService.CheckForUpdatesAsync();

            if (info == null)
            {
                IsUpdateVisible = false;
                if (!silent)
                {
                    StatusText = _localizationService["Update_UpToDate"];
                }
                return;
            }

            var currentVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString();
            var latestVersion = info.TargetFullRelease.Version.ToString();
            if (!UpdateService.IsNewerVersion(currentVersion, latestVersion))
            {
                IsUpdateVisible = false;
                if (!silent)
                {
                    StatusText = _localizationService["Update_UpToDate"];
                }
                return;
            }

            _updateInfo = info;
            UpdateBannerText = _localizationService.Format("Update_NewVersionFound", latestVersion);
            UpdateButtonText = _localizationService["Update_DownloadButton"];
            IsUpdateVisible = true;
            if (!silent)
            {
                StatusText = _localizationService.Format("Update_FoundClickToDownload", latestVersion);
            }
        }
        catch (NotInstalledException)
        {
            // Non-installed build (running from bin/publish directory without Velopack install records): cannot check for updates
            IsUpdateVisible = false;
            if (!silent)
            {
                StatusText = _localizationService["Update_NotInstalled"];
            }
        }
        catch (Exception ex)
        {
            IsUpdateVisible = false;
            if (!silent)
            {
                StatusText = _localizationService.Format("Update_CheckFailed", ex.Message);
            }
        }
    }

    [RelayCommand]
    private async Task CheckForUpdate()
    {
        await CheckForUpdateAsync(silent: false);
    }

    [RelayCommand]
    private async Task DownloadUpdate()
    {
        if (_updateInfo == null || IsUpdating)
        {
            return;
        }

        IsUpdating = true;
        UpdateProgress = 0;
        UpdateBannerText = _localizationService["Update_Downloading"];
        UpdateButtonText = _localizationService["Update_DownloadingShort"];

        try
        {
            await _updateService.DownloadUpdatesAsync(_updateInfo, progress =>
            {
                Dispatcher.UIThread.Post(() => UpdateProgress = progress);
            });

            UpdateBannerText = _localizationService["Update_DownloadComplete"];
            await Task.Delay(500);
            _updateService.ApplyUpdatesAndRestart(_updateInfo);
        }
        catch (Exception ex)
        {
            IsUpdating = false;
            UpdateButtonText = _localizationService["Update_Retry"];
            UpdateBannerText = _localizationService.Format("Update_Failed", ex.Message);
        }
    }
}

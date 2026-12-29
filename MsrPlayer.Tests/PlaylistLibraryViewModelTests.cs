using MsrPlayer.Models;
using MsrPlayer.Services;
using MsrPlayer.ViewModels;
using Xunit;

namespace MsrPlayer.Tests;

public class PlaylistLibraryViewModelTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "msrplayer-vm-" + Guid.NewGuid().ToString("N"));

    private readonly PlaylistLibraryViewModel _viewModel;

    public PlaylistLibraryViewModelTests()
    {
        Directory.CreateDirectory(_directory);

        var store = new PlaylistLibraryService(
            new PlaylistService(Path.Combine(_directory, "playlist.json")),
            new LocalizationService(),
            Path.Combine(_directory, "playlists.json"));

        _viewModel = new PlaylistLibraryViewModel(store, new LocalizationService());
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }
        catch
        {
            // Best effort cleanup of the temp directory.
        }
    }

    [Fact]
    public void AddItemTo_SameSongTwice_SecondTimeReturnsFalse()
    {
        var playlist = _viewModel.CreateNewPlaylist();
        var item = new PlaylistItem
        {
            SourceId = MonsterSirenSource.SourceId,
            Cid = "1",
            Name = "Song",
            Artist = "Artist"
        };

        Assert.True(_viewModel.AddItemTo(playlist, item));
        Assert.False(_viewModel.AddItemTo(playlist, item));
        Assert.Single(playlist.Items);
    }

    [Fact]
    public void DeletePlaylist_RemovesItFromTheLibrary()
    {
        var playlist = _viewModel.CreateNewPlaylist();

        _viewModel.DeletePlaylist(playlist);

        Assert.DoesNotContain(playlist, _viewModel.Playlists);
        Assert.Null(_viewModel.SelectedPlaylist);
    }

    [Fact]
    public void ClearSelectedPlaylist_RemovesAllItemsButKeepsPlaylist()
    {
        var playlist = _viewModel.CreateNewPlaylist();
        _viewModel.AddItemTo(playlist, new PlaylistItem
        {
            SourceId = MonsterSirenSource.SourceId,
            Cid = "1",
            Name = "Song",
            Artist = "Artist"
        });

        _viewModel.ClearSelectedPlaylistCommand.Execute(null);

        Assert.Empty(playlist.Items);
        Assert.Same(playlist, _viewModel.SelectedPlaylist);
        Assert.Contains(playlist, _viewModel.Playlists);
    }
}

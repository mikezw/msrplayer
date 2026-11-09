using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MsrPlayer.Models;

/// <summary>
/// A user-curated playlist. Items may come from any registered source
/// (each item keeps its own SourceId + Cid identity).
/// </summary>
public partial class MusicPlaylist : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _name = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public ObservableCollection<PlaylistItem> Items { get; set; } = new ObservableCollection<PlaylistItem>();
}

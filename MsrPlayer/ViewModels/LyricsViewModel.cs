using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MsrPlayer.Models;
using MsrPlayer.Services;

namespace MsrPlayer.ViewModels;

/// <summary>One rendered lyric line with its highlight state.</summary>
public partial class LyricRow : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private bool _isCurrent;
}

/// <summary>
/// Owns the lyric rows shown in the center panel and keeps the highlight in
/// sync with the playback position. Pure view-model logic, no UI dependencies.
/// </summary>
public partial class LyricsViewModel : ViewModelBase
{
    private readonly LyricService _lyricService;
    private List<LyricLine> _lines = new List<LyricLine>();

    public ObservableCollection<LyricRow> Rows { get; } = new ObservableCollection<LyricRow>();

    /// <summary>Index of the highlighted row, -1 when there is no highlight.</summary>
    [ObservableProperty]
    private int _currentIndex = -1;

    [ObservableProperty]
    private bool _hasLyrics;

    public LyricsViewModel(LyricService lyricService)
    {
        _lyricService = lyricService;
    }

    /// <summary>Replaces the displayed lines and highlights the first one.</summary>
    public void SetLyrics(List<LyricLine> lines)
    {        _lines = lines ?? new List<LyricLine>();
        Rows.Clear();

        foreach (var line in _lines)
        {
            Rows.Add(new LyricRow { Text = line.Text });
        }

        CurrentIndex = -1;
        HasLyrics = _lines.Count > 0;
        UpdatePosition(TimeSpan.Zero);
    }

    /// <summary>Parses raw LRC content and replaces the displayed lines.</summary>
    public void SetLrc(string lrcContent)
    {
        SetLyrics(_lyricService.ParseLrc(lrcContent));
    }

    public void Clear()
    {
        _lines = new List<LyricLine>();
        Rows.Clear();
        CurrentIndex = -1;
        HasLyrics = false;
    }

    /// <summary>Moves the highlight to the line matching the playback position.</summary>
    public void UpdatePosition(TimeSpan position)
    {
        if (_lines.Count == 0)
        {
            return;
        }

        var index = _lyricService.GetCurrentLyricIndex(_lines, position);
        if (index == CurrentIndex)
        {
            return;
        }

        SetCurrentIndex(index);
    }

    private void SetCurrentIndex(int index)
    {
        if (CurrentIndex >= 0 && CurrentIndex < Rows.Count)
        {
            Rows[CurrentIndex].IsCurrent = false;
        }

        CurrentIndex = index;

        if (CurrentIndex >= 0 && CurrentIndex < Rows.Count)
        {
            Rows[CurrentIndex].IsCurrent = true;
        }
    }
}

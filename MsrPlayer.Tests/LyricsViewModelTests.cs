using MsrPlayer.Models;
using MsrPlayer.Services;
using MsrPlayer.ViewModels;
using Xunit;

namespace MsrPlayer.Tests;

public class LyricsViewModelTests
{
    private readonly LyricsViewModel _viewModel = new(new LyricService());

    private static List<LyricLine> TwoLines() => new()
    {
        new LyricLine { Time = TimeSpan.Zero, Text = "第一行" },
        new LyricLine { Time = TimeSpan.FromSeconds(5), Text = "第二行" }
    };

    [Fact]
    public void SetLyrics_BuildsRowsAndHighlightsFirstLine()
    {
        _viewModel.SetLyrics(TwoLines());

        Assert.True(_viewModel.HasLyrics);
        Assert.Equal(2, _viewModel.Rows.Count);
        Assert.Equal(0, _viewModel.CurrentIndex);
        Assert.True(_viewModel.Rows[0].IsCurrent);
        Assert.False(_viewModel.Rows[1].IsCurrent);
    }

    [Fact]
    public void UpdatePosition_MovesHighlightAndClearsPrevious()
    {
        _viewModel.SetLyrics(TwoLines());

        _viewModel.UpdatePosition(TimeSpan.FromSeconds(6));

        Assert.Equal(1, _viewModel.CurrentIndex);
        Assert.False(_viewModel.Rows[0].IsCurrent);
        Assert.True(_viewModel.Rows[1].IsCurrent);
    }

    [Fact]
    public void UpdatePosition_BeforeFirstTimestamp_KeepsFirstLineHighlighted()
    {
        _viewModel.SetLyrics(new List<LyricLine>
        {
            new() { Time = TimeSpan.FromSeconds(10), Text = "晚点才唱" }
        });

        _viewModel.UpdatePosition(TimeSpan.FromSeconds(1));

        Assert.Equal(0, _viewModel.CurrentIndex);
        Assert.True(_viewModel.Rows[0].IsCurrent);
    }

    [Fact]
    public void Clear_ResetsRowsAndState()
    {
        _viewModel.SetLyrics(TwoLines());

        _viewModel.Clear();

        Assert.Empty(_viewModel.Rows);
        Assert.False(_viewModel.HasLyrics);
        Assert.Equal(-1, _viewModel.CurrentIndex);
    }
}

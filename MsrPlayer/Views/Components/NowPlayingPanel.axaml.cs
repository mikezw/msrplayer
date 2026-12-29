using System;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MsrPlayer.ViewModels;

namespace MsrPlayer.Views.Components;

public partial class NowPlayingPanel : UserControl
{
    private readonly DispatcherTimer _lyricsScrollResumeTimer;
    private LyricsViewModel? _lyricsViewModel;
    private bool _lyricsAutoScrollPaused;

    public NowPlayingPanel()
    {
        InitializeComponent();
        _lyricsScrollResumeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _lyricsScrollResumeTimer.Tick += OnLyricsScrollResumeTick;
        LyricsScroller.AddHandler(PointerWheelChangedEvent, OnLyricsPointerWheel, RoutingStrategies.Bubble, handledEventsToo: true);
        DataContextChanged += (_, _) => AttachLyricsWatcher();
        Loaded += (_, _) =>
        {
            AttachLyricsWatcher();
            Dispatcher.UIThread.Post(ScrollToCurrentLyric, DispatcherPriority.Loaded);
        };
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(ScrollToCurrentLyric, DispatcherPriority.Background);
    }

    private void AttachLyricsWatcher()
    {
        if (_lyricsViewModel != null)
        {
            _lyricsViewModel.PropertyChanged -= OnLyricsPropertyChanged;
            _lyricsViewModel.Rows.CollectionChanged -= OnLyricsRowsChanged;
        }

        _lyricsViewModel = (DataContext as MainWindowViewModel)?.Lyrics;
        if (_lyricsViewModel == null)
        {
            return;
        }

        _lyricsViewModel.PropertyChanged += OnLyricsPropertyChanged;
        _lyricsViewModel.Rows.CollectionChanged += OnLyricsRowsChanged;
    }

    private void OnLyricsRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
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
        if (_lyricsAutoScrollPaused || _lyricsViewModel == null || !IsVisible)
        {
            return;
        }

        var index = _lyricsViewModel.CurrentIndex;
        if (index < 0)
        {
            return;
        }

        if (LyricsList.ContainerFromIndex(index) is not Control control)
        {
            return;
        }

        var viewportHeight = LyricsScroller.Viewport.Height;
        if (viewportHeight <= 0 || control.Bounds.Height <= 0)
        {
            control.BringIntoView();
            return;
        }

        var centered = control.Bounds.Y - (viewportHeight - control.Bounds.Height) / 2;
        var maxOffset = Math.Max(0, LyricsScroller.Extent.Height - viewportHeight);
        LyricsScroller.Offset = new Vector(0, Math.Clamp(centered, 0, maxOffset));
    }

    private void OnLyricsPointerWheel(object? sender, PointerWheelEventArgs e)
    {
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
}

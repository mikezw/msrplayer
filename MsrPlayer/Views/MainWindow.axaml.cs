using System;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using MsrPlayer.ViewModels;
using TKCode.Arc;

namespace MsrPlayer.Views;

public partial class MainWindow : ArcWindow
{
    private MainWindowViewModel? _observedViewModel;

    public MainWindow()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        if (version is not null)
        {
            Title = $"Monster Siren Player v{version.Major}.{version.Minor}.{version.Build}";
        }

        DataContextChanged += OnDataContextChanged;
        SizeChanged += OnWindowSizeChanged;
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_observedViewModel != null)
        {
            _observedViewModel.NowPlayingRequested -= OnNowPlayingRequested;
        }

        _observedViewModel = ViewModel;
        if (_observedViewModel is { } viewModel)
        {
            viewModel.NowPlayingRequested += OnNowPlayingRequested;
            UpdatePanelLayout();
        }
    }

    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e) => UpdatePanelLayout();

    private void OnSidebarResized(object? sender, double delta)
    {
        ViewModel?.ResizeSidebar(delta);
    }

    private void OnNowPlayingPanelResized(object? sender, double delta)
    {
        ViewModel?.ResizeNowPlayingPanel(delta);
    }

    private void UpdatePanelLayout()
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.IsNowPlayingPanelOpen = Width >= 1180;
        }
    }

    private void OnNowPlayingRequested(object? sender, EventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (Width >= 1180)
        {
            viewModel.IsNowPlayingPanelOpen = true;
        }
        else
        {
            viewModel.SelectedSection = MainWindowSection.NowPlaying;
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using MsrPlayer.Styles;
using MsrPlayer.Views;
using MsrPlayer.Views.Components;
using MsrPlayer.Views.Controls;
using MsrPlayer.Views.Pages;
using TKCode.Arc;
using ArcTreeView = TKCode.Arc.TreeView;

namespace MsrPlayer.Tests;

/// <summary>
/// Loads the real XAML. Guards against the "No precompiled XAML found" class of
/// regressions (XAML compile errors swallowed by incremental builds) that unit
/// tests cannot catch because they never touch XAML.
/// </summary>
public class MainWindowSmokeTests
{
    [AvaloniaFact]
    public void MainWindow_LoadsWithoutXamlErrors()
    {
        var window = new MainWindow();

        Assert.NotNull(window.Content);
        Assert.NotNull(window.FindControl<PlayerBar>("PlayerBar"));
        Assert.NotNull(window.FindControl<ResizeHandle>("SidebarResizeHandle"));
        Assert.NotNull(window.FindControl<ResizeHandle>("NowPlayingResizeHandle"));
    }

    [AvaloniaFact]
    public void SettingsPage_LoadsWithoutXamlErrors()
    {
        var page = new SettingsPage();

        Assert.IsType<ScrollArea>(page.Content);
    }

    [AvaloniaFact]
    public void AppSidebar_UsesArcTreeViewForPlaylists()
    {
        var sidebar = new AppSidebar();

        var playlistTree = sidebar.FindControl<ArcTreeView>("PlaylistList");

        Assert.NotNull(playlistTree);
        Assert.DoesNotContain(playlistTree.GetVisualDescendants(), node => node is ListBox);
    }

    [AvaloniaFact]
    public void NowPlayingPanel_UsesArcScrollAreaForLyrics()
    {
        var panel = new NowPlayingPanel();

        Assert.NotNull(panel.FindControl<ScrollArea>("LyricsScroller"));
    }

    [Fact]
    public void TrayMenuTheme_DefinesPresenterAndItemTemplates()
    {
        var theme = new TrayMenuTheme();

        Assert.True(theme.TryGetResource(typeof(MenuFlyoutPresenter), null, out var presenterTheme));
        Assert.True(theme.TryGetResource(typeof(MenuItem), null, out var itemTheme));
        Assert.IsType<Avalonia.Styling.ControlTheme>(presenterTheme);
        Assert.IsType<Avalonia.Styling.ControlTheme>(itemTheme);
    }

    [Fact]
    public void ToolTipTheme_DefinesTemplate()
    {
        var theme = new ToolTipTheme();

        Assert.True(theme.TryGetResource(typeof(ToolTip), null, out var toolTipTheme));
        Assert.IsType<Avalonia.Styling.ControlTheme>(toolTipTheme);
    }

    [AvaloniaFact]
    public void ToolTipTheme_AppliesVisibleTemplate()
    {
        var theme = new ToolTipTheme();
        var toolTip = new ToolTip
        {
            Content = "Tooltip text",
            Theme = (Avalonia.Styling.ControlTheme)theme[typeof(ToolTip)]!
        };

        toolTip.Measure(new Size(220, 60));
        toolTip.Arrange(new Rect(0, 0, 220, 60));

        Assert.Contains(toolTip.GetVisualDescendants(), node => node is Border);
    }

    [AvaloniaFact]
    public void TrayMenuTheme_AppliesVisibleTemplates()
    {
        var theme = new TrayMenuTheme();
        var presenter = new MenuFlyoutPresenter
        {
            Theme = (Avalonia.Styling.ControlTheme)theme[typeof(MenuFlyoutPresenter)]!
        };
        var menuItem = new MenuItem
        {
            Header = "Show Window",
            Theme = (Avalonia.Styling.ControlTheme)theme[typeof(MenuItem)]!
        };

        presenter.Measure(new Size(220, 120));
        presenter.Arrange(new Rect(0, 0, 220, 120));
        menuItem.Measure(new Size(180, 40));
        menuItem.Arrange(new Rect(0, 0, 180, 40));

        Assert.Contains(presenter.GetVisualDescendants(), node => node is Control control && control.Name == "PART_ItemsPresenter");
        Assert.Contains(menuItem.GetVisualDescendants(), node => node is Control control && control.Name == "PART_HeaderPresenter");
    }
}

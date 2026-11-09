using Avalonia.Headless.XUnit;
using MsrPlayer.Views;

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
    }
}

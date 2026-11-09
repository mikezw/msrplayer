using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(MsrPlayer.Tests.TestAppBuilder))]

namespace MsrPlayer.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>Minimal Application used by headless UI tests (no styles needed).</summary>
public class TestApplication : Application
{
}

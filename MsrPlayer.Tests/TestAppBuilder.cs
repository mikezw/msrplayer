using Avalonia;
using Avalonia.Headless;
using TKCode.Arc;
using TKCode.Arc.Fonts;
using TKCode.Arc.Localization;

[assembly: AvaloniaTestApplication(typeof(MsrPlayer.Tests.TestAppBuilder))]

namespace MsrPlayer.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .WithInterFont()
            .WithArcFonts()
            .UseArc(arc => arc
                .UseLanguages(LanguageTags.EnUS, [LanguageTags.EnUS, LanguageTags.ZhCN])
                .UseArcControls()
                .WithTheme(t => t.Appearance(ArcAppearance.System)
                    .Accent(Avalonia.Media.Color.Parse("#1DB954"))));
}

/// <summary>Minimal Application used by headless UI tests, with the same Arc setup as the app.</summary>
public class TestApplication : Application
{
}

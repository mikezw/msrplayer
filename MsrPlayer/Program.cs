using Avalonia;
using Avalonia.Media;
using System;
using TKCode.Arc;
using TKCode.Arc.Fonts;
using TKCode.Arc.Localization;
using Velopack;
#if DEBUG
using Spyglass.Agent;
#endif

namespace MsrPlayer;

sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack 必须在 Main 最前面初始化，用于处理安装/更新/卸载钩子
        VelopackApp.Build().Run();

        // Single instance guard: a second launch notifies the running
        // instance to show its window, then exits without starting a new one.
        if (!SingleInstanceManager.TryAcquireMutex(out var mutex))
        {
            SingleInstanceManager.ActivateExistingInstanceAsync().GetAwaiter().GetResult();
            return;
        }

        using (mutex)
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
            .UseSpyglass()
#endif
            .WithInterFont()
            .WithArcFonts()
            .UseArc(arc => arc
                .UseLanguages(LanguageTags.EnUS, [LanguageTags.EnUS, LanguageTags.ZhCN])
                .UseArcControls()
                .WithTheme(t => t.Appearance(ArcAppearance.System)
                    .Accent(Color.Parse("#1DB954"))))
            // Inter has no CJK glyphs, so Chinese text fell back to whatever the
            // platform picked and mixed badly with the Latin text. Use the
            // platform-native UI fonts instead: Segoe UI for Latin, Microsoft
            // YaHei for CJK. Inter stays as the bundled cross-platform fallback.
            .With(new FontManagerOptions
            {
                DefaultFamilyName = OperatingSystem.IsWindows() ? "Segoe UI" : "Inter",
                FontFallbacks = new[]
                {
                    new FontFallback { FontFamily = new FontFamily("Microsoft YaHei UI") },
                    new FontFallback { FontFamily = new FontFamily("Microsoft YaHei") },
                    new FontFallback { FontFamily = new FontFamily("Segoe UI Emoji") }
                }
            })
            .LogToTrace();
    }
}

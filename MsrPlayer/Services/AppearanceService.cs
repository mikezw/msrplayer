using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using MsrPlayer.Models;
using TKCode.Arc;

namespace MsrPlayer.Services;

/// <summary>
/// Maps the persisted app theme to Arc and keeps Avalonia's requested variant in
/// sync for any built-in control that remains during the migration.
/// </summary>
public static class AppearanceService
{
    public static ArcAppearance ToArcAppearance(AppTheme theme) => theme switch
    {
        AppTheme.Light => ArcAppearance.Light,
        AppTheme.Dark => ArcAppearance.Dark,
        _ => ArcAppearance.System
    };

    public static void Apply(AppTheme theme)
    {
        ArcTheme.Apply(state => state
            .Appearance(ToArcAppearance(theme))
            .Accent(Color.Parse("#1DB954")));

        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = theme switch
            {
                AppTheme.Light => ThemeVariant.Light,
                AppTheme.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
        }
    }
}

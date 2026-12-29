using MsrPlayer.Models;
using MsrPlayer.Services;
using TKCode.Arc;

namespace MsrPlayer.Tests;

public class AppearanceServiceTests
{
    [Theory]
    [InlineData(AppTheme.System, ArcAppearance.System)]
    [InlineData(AppTheme.Light, ArcAppearance.Light)]
    [InlineData(AppTheme.Dark, ArcAppearance.Dark)]
    public void ToArcAppearance_MapsEveryPersistedTheme(AppTheme theme, ArcAppearance expected)
    {
        Assert.Equal(expected, AppearanceService.ToArcAppearance(theme));
    }
}

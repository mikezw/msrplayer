namespace MsrPlayer.Services;

/// <summary>
/// Persists user settings.
/// </summary>
public interface IConfigStore
{
    PlayerConfig Load();

    void Save(PlayerConfig config);
}

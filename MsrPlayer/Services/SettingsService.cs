using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Single in-memory copy of the player settings, shared by the main window and
/// the settings window so concurrent edits cannot overwrite each other.
/// All changes are persisted through <see cref="IConfigStore"/>.
/// </summary>
public class SettingsService
{
    private readonly IConfigStore _store;

    public SettingsService(IConfigStore store)
    {
        _store = store;
        Value = _store.Load();
    }

    /// <summary>The single live settings instance.</summary>
    public PlayerConfig Value { get; }

    public void Save()
    {
        _store.Save(Value);
    }
}

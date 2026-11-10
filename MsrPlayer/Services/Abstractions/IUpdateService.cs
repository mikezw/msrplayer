using System;
using System.Threading.Tasks;
using Velopack;

namespace MsrPlayer.Services;

/// <summary>
/// Update checks and installation (Velopack).
/// </summary>
public interface IUpdateService
{
    Task<UpdateInfo?> CheckForUpdatesAsync();

    Task DownloadUpdatesAsync(UpdateInfo updateInfo, Action<int>? onProgress = null);

    void ApplyUpdatesAndRestart(UpdateInfo updateInfo);
}

using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MsrPlayer.Models;
using MsrPlayer.Services;
using Velopack;
using Velopack.Exceptions;

namespace MsrPlayer.ViewModels;

/// <summary>One selectable theme in the settings window.</summary>
public sealed record ThemeOption(AppTheme Value, string Text);

/// <summary>One selectable UI language in the settings window.</summary>
public sealed record LanguageOption(AppLanguage Value, string Text);

/// <summary>
/// Settings window state: language, theme, cache directory and update checks.
/// All changes persist immediately through <see cref="SettingsService"/>.
/// </summary>
public partial class SettingsViewModel : ViewModelBase
{
    private readonly SettingsService _settings;
    private readonly ICacheStore _cacheService;
    private readonly ILocalizationService _localizationService;
    private readonly IUpdateService _updateService;
    private bool _suppressOptionChange;
    private UpdateInfo? _updateInfo;

    /// <summary>Raised when the window should close (Close button).</summary>
    public event EventHandler? RequestClose;

    /// <summary>Raised after the cache directory changed.</summary>
    public event EventHandler? CacheDirectoryChanged;

    public ObservableCollection<ThemeOption> ThemeOptions { get; } = new ObservableCollection<ThemeOption>();

    public ObservableCollection<LanguageOption> LanguageOptions { get; } = new ObservableCollection<LanguageOption>
    {
        new LanguageOption(AppLanguage.English, "English"),
        new LanguageOption(AppLanguage.ChineseSimplified, "中文")
    };

    [ObservableProperty]
    private ThemeOption? _selectedThemeOption;

    [ObservableProperty]
    private LanguageOption? _selectedLanguageOption;

    [ObservableProperty]
    private string _cacheDirectory = string.Empty;

    [ObservableProperty]
    private string _updateStatusText = string.Empty;

    [ObservableProperty]
    private string _updateActionText = string.Empty;

    [ObservableProperty]
    private bool _isUpdateActionVisible;

    [ObservableProperty]
    private bool _isUpdateBusy;

    [ObservableProperty]
    private double _updateProgress;

    public string Title => _localizationService["Settings_Title"];

    public string LanguageLabel => _localizationService["Settings_Language"];

    public string ThemeLabel => _localizationService["Settings_Theme"];

    public string CacheDirectoryLabel => _localizationService["Settings_CacheDirectory"];

    public string BrowseText => _localizationService["Settings_Browse"];

    public string UpdatesLabel => _localizationService["Settings_Updates"];

    public string CheckForUpdatesText => _localizationService["Settings_CheckForUpdates"];

    public string CloseText => _localizationService["Settings_Close"];

    public SettingsViewModel(
        SettingsService settings,
        ICacheStore cacheService,
        ILocalizationService localizationService,
        IUpdateService updateService)
    {
        _settings = settings;
        _cacheService = cacheService;
        _localizationService = localizationService;
        _updateService = updateService;

        _cacheDirectory = cacheService.CacheDirectory;
        BuildOptions();
        ApplyThemeVariant(settings.Value.Theme);
        UpdateStatusText = _localizationService["Settings_UpdateIdle"];

        _localizationService.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(LanguageLabel));
            OnPropertyChanged(nameof(ThemeLabel));
            OnPropertyChanged(nameof(CacheDirectoryLabel));
            OnPropertyChanged(nameof(BrowseText));
            OnPropertyChanged(nameof(UpdatesLabel));
            OnPropertyChanged(nameof(CheckForUpdatesText));
            OnPropertyChanged(nameof(CloseText));
            BuildOptions();
        };
    }

    private void BuildOptions()
    {
        var selectedTheme = _settings.Value.Theme;
        var selectedLanguage = _settings.Value.Language;

        _suppressOptionChange = true;

        ThemeOptions.Clear();
        ThemeOptions.Add(new ThemeOption(AppTheme.System, _localizationService["Common_ThemeSystem"]));
        ThemeOptions.Add(new ThemeOption(AppTheme.Light, _localizationService["Common_ThemeLight"]));
        ThemeOptions.Add(new ThemeOption(AppTheme.Dark, _localizationService["Common_ThemeDark"]));
        SelectedThemeOption = ThemeOptions.FirstOrDefault(o => o.Value == selectedTheme) ?? ThemeOptions[0];

        SelectedLanguageOption = LanguageOptions.FirstOrDefault(o => o.Value == selectedLanguage) ?? LanguageOptions[0];

        _suppressOptionChange = false;
    }

    partial void OnSelectedThemeOptionChanged(ThemeOption? value)
    {
        if (_suppressOptionChange || value == null)
        {
            return;
        }

        _settings.Value.Theme = value.Value;
        _settings.Save();
        ApplyThemeVariant(value.Value);
    }

    partial void OnSelectedLanguageOptionChanged(LanguageOption? value)
    {
        if (_suppressOptionChange || value == null)
        {
            return;
        }

        _settings.Value.Language = value.Value;
        _settings.Save();
        _localizationService.ChangeLanguage(value.Value);
    }

    /// <summary>Called by the view after the folder picker returns a path.</summary>
    public void SetCacheDirectory(string path)
    {
        _settings.Value.CacheDirectory = path;
        _settings.Save();
        _cacheService.CacheDirectory = path;
        CacheDirectory = path;
        CacheDirectoryChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        if (IsUpdateBusy)
        {
            return;
        }

        UpdateStatusText = _localizationService["Update_Checking"];
        IsUpdateActionVisible = false;

        try
        {
            var info = await _updateService.CheckForUpdatesAsync();
            if (info == null)
            {
                UpdateStatusText = _localizationService["Update_UpToDate"];
                return;
            }

            var currentVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString();
            var latestVersion = info.TargetFullRelease.Version.ToString();
            if (!UpdateService.IsNewerVersion(currentVersion, latestVersion))
            {
                UpdateStatusText = _localizationService["Update_UpToDate"];
                return;
            }

            _updateInfo = info;
            UpdateStatusText = _localizationService.Format("Update_NewVersionFound", latestVersion);
            UpdateActionText = _localizationService["Update_DownloadButton"];
            IsUpdateActionVisible = true;
        }
        catch (NotInstalledException)
        {
            UpdateStatusText = _localizationService["Update_NotInstalled"];
        }
        catch (Exception ex)
        {
            UpdateStatusText = _localizationService.Format("Update_CheckFailed", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DownloadAndInstallAsync()
    {
        if (_updateInfo == null || IsUpdateBusy)
        {
            return;
        }

        IsUpdateBusy = true;
        UpdateProgress = 0;
        UpdateStatusText = _localizationService["Update_Downloading"];
        UpdateActionText = _localizationService["Update_DownloadingShort"];

        try
        {
            await _updateService.DownloadUpdatesAsync(_updateInfo, progress =>
            {
                Dispatcher.UIThread.Post(() => UpdateProgress = progress);
            });

            UpdateStatusText = _localizationService["Update_DownloadComplete"];
            await Task.Delay(500);
            _updateService.ApplyUpdatesAndRestart(_updateInfo);
        }
        catch (Exception ex)
        {
            IsUpdateBusy = false;
            UpdateActionText = _localizationService["Update_Retry"];
            UpdateStatusText = _localizationService.Format("Update_Failed", ex.Message);
        }
    }

    [RelayCommand]
    private void Close()
    {
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private static void ApplyThemeVariant(AppTheme theme)
    {
        if (Application.Current == null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}

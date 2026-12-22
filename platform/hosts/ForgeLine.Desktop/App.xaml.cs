using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ForgeLine.Desktop.Navigation;
using ForgeLine.Desktop.Services;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Desktop.Views;
using ForgeLine.Infrastructure.Configuration;
using ForgeLine.Infrastructure.Logging;
using ForgeLine.Infrastructure.Preferences;
using ForgeLine.Infrastructure.Storage;
using ForgeLine.Infrastructure.Timing;
using ForgeLine.UI.Theming;
using Prism.DryIoc;
using Prism.Ioc;
using ForgeLineThemeMode = ForgeLine.UI.Theming.ThemeMode;

namespace ForgeLine.Desktop;

public partial class App : PrismApplication
{
    private readonly StartupTimer _startupTimer = new();
    private readonly AppLogging _logging;
    private readonly GlobalExceptionBoundary _exceptionBoundary;
    private readonly UserPreferencesStore? _preferencesStore;
    private readonly UserPreferencesCoordinator _preferences;
    private ThemeService? _themeService;
    private bool _isHandlingDispatcherException;

    public App()
    {
        var configurationPath = AppPaths.GetBaseConfigurationPath(AppContext.BaseDirectory);
        var configuration = BaseConfigurationLoader.Load(configurationPath);
        _startupTimer.Mark(StartupStage.ConfigurationCompleted);

        _logging = AppLoggingFactory.Create(
            AppPaths.TryGetLogDirectory(),
            configuration.Value.Logging.MinimumLevel);
        _startupTimer.Mark(StartupStage.LoggingStarted);
        _exceptionBoundary = new GlobalExceptionBoundary(_logging.Logger, _logging.Dispose);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        LogStartupConfiguration(configurationPath, configuration);

        var preferencesPath = AppPaths.TryGetPreferencesPath();
        if (preferencesPath is null)
        {
            _preferencesStore = null;
            _preferences = new UserPreferencesCoordinator(null, UserPreferences.Default, _logging.Logger);
            _logging.Logger.Warning(
                "PreferencesUnavailableUsingDefaults {Reason}",
                "The per-user data directory is unavailable.");
        }
        else
        {
            _preferencesStore = new UserPreferencesStore(preferencesPath);
            var preferencesLoad = _preferencesStore.Load();
            _preferences = new UserPreferencesCoordinator(
                _preferencesStore,
                preferencesLoad.Value,
                _logging.Logger);
            LogPreferences(preferencesLoad);
        }

        _startupTimer.Mark(StartupStage.PreferencesCompleted);
        _startupTimer.Mark(StartupStage.AppInitialized);
    }

    protected override Window CreateShell()
    {
        ApplyStoredTheme();
        _startupTimer.Mark(StartupStage.ThemeApplied);
        return Container.Resolve<MainWindow>();
    }

    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        _themeService = new ThemeService(Resources);
        containerRegistry.RegisterInstance(_themeService);
        containerRegistry.RegisterInstance(_preferences);
        containerRegistry.RegisterInstance(_startupTimer);
        containerRegistry.RegisterInstance(_logging.Logger);
        containerRegistry.RegisterSingleton<MainWindowViewModel>();
        containerRegistry.RegisterSingleton<MainWindow>();
        containerRegistry.RegisterForNavigation<OverviewView>(NavigationRoutes.Overview);
        containerRegistry.RegisterForNavigation<DeviceCenterView>(NavigationRoutes.DeviceCenter);
        _startupTimer.Mark(StartupStage.ContainerRegistered);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _logging.Logger.Information("ApplicationExiting {ExitCode}", e.ApplicationExitCode);
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"Application exit logging failed: {exception}");
        }

        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        _exceptionBoundary.Dispose();
        _logging.Dispose();
        base.OnExit(e);
    }

    private void ApplyStoredTheme()
    {
        var themeService = _themeService
            ?? throw new InvalidOperationException("ThemeService must be registered before creating the shell.");
        var desiredTheme = _preferences.Current.Theme == ThemePreference.Light
            ? ForgeLineThemeMode.Light
            : ForgeLineThemeMode.Dark;

        if (themeService.CurrentTheme == desiredTheme)
            return;

        try
        {
            themeService.Apply(desiredTheme);
            _logging.Logger.Information("ThemePreferenceApplied {Theme}", desiredTheme);
        }
        catch (Exception exception)
        {
            _logging.Logger.Warning(exception, "ThemePreferenceApplyFailed {Theme}", desiredTheme);
        }
    }

    private void LogStartupConfiguration(
        string configurationPath,
        BaseConfigurationLoadResult configuration)
    {
        var logger = _logging.Logger;

        logger.Information(
            "ApplicationStarting {ApplicationName} {ApplicationVersion}",
            "ForgeLine.Desktop",
            typeof(App).Assembly.GetName().Version?.ToString() ?? "unknown");

        if (_logging.FileLoggingEnabled)
            logger.Information("FileLoggingInitialized {LogDirectory}", _logging.LogDirectory);
        else
            logger.Warning("FileLoggingUnavailable {Reason}", _logging.InitializationFailure ?? "unknown");

        if (configuration.Status == ConfigurationFileStatus.Loaded)
        {
            logger.Information(
                "ConfigurationLoaded {ConfigurationPath} {MinimumLevel}",
                configurationPath,
                configuration.Value.Logging.MinimumLevel);
            return;
        }

        if (configuration.Status == ConfigurationFileStatus.Missing)
        {
            logger.Information(
                "ConfigurationMissingUsingDefaults {ConfigurationPath} {MinimumLevel}",
                configurationPath,
                configuration.Value.Logging.MinimumLevel);
            return;
        }

        foreach (var error in configuration.Errors)
        {
            logger.Warning(
                "ConfigurationValidationError {ConfigurationStatus} {ErrorCode} {JsonPath} {ConfigurationPath} {Detail}",
                configuration.Status,
                error.Code,
                error.JsonPath,
                error.FilePath,
                error.Message);
        }
    }

    private void LogPreferences(UserPreferencesLoadResult preferencesLoad)
    {
        var logger = _logging.Logger;

        if (preferencesLoad.Status == PreferencesLoadStatus.Loaded)
        {
            logger.Information(
                "PreferencesLoaded {Theme} {WindowState}",
                preferencesLoad.Value.Theme,
                preferencesLoad.Value.Window.State);
            return;
        }

        if (preferencesLoad.Status == PreferencesLoadStatus.Missing)
        {
            logger.Information(
                "PreferencesMissingUsingDefaults {Theme} {WindowState}",
                preferencesLoad.Value.Theme,
                preferencesLoad.Value.Window.State);
            return;
        }

        foreach (var error in preferencesLoad.Errors)
        {
            logger.Warning(
                "PreferencesLoadError {LoadStatus} {ErrorCode} {JsonPath} {PreferencesPath} {Detail}",
                preferencesLoad.Status,
                error.Code,
                error.JsonPath,
                error.FilePath,
                error.Message);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;

        if (_isHandlingDispatcherException)
        {
            Shutdown(1);
            return;
        }

        _isHandlingDispatcherException = true;

        try
        {
            _logging.Logger.Fatal(e.Exception, "Unhandled UI exception; application will shut down");
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"Dispatcher exception logging failed: {exception}");
        }

        try
        {
            MessageBox.Show(
                "ForgeLine 遇到未处理的错误，应用将关闭。请重新启动；如果问题持续，请联系维护人员。",
                "ForgeLine",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"Dispatcher exception dialog failed: {exception}");
        }

        Shutdown(1);
    }
}

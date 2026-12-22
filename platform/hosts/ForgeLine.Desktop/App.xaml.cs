using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ForgeLine.Desktop.Navigation;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Desktop.Views;
using ForgeLine.Infrastructure.Configuration;
using ForgeLine.Infrastructure.Logging;
using ForgeLine.Infrastructure.Storage;
using ForgeLine.UI.Theming;
using Prism.DryIoc;
using Prism.Ioc;

namespace ForgeLine.Desktop;

public partial class App : PrismApplication
{
    private readonly AppLogging _logging;
    private readonly GlobalExceptionBoundary _exceptionBoundary;
    private bool _isHandlingDispatcherException;

    public App()
    {
        var configurationPath = AppPaths.GetBaseConfigurationPath(AppContext.BaseDirectory);
        var configuration = BaseConfigurationLoader.Load(configurationPath);

        _logging = AppLoggingFactory.Create(
            AppPaths.TryGetLogDirectory(),
            configuration.Value.Logging.MinimumLevel);
        _exceptionBoundary = new GlobalExceptionBoundary(_logging.Logger, _logging.Dispose);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        LogStartupConfiguration(configurationPath, configuration);
    }

    protected override Window CreateShell()
    {
        return Container.Resolve<MainWindow>();
    }

    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterInstance(new ThemeService(Resources));
        containerRegistry.RegisterSingleton<MainWindowViewModel>();
        containerRegistry.RegisterSingleton<MainWindow>();
        containerRegistry.RegisterForNavigation<OverviewView>(NavigationRoutes.Overview);
        containerRegistry.RegisterForNavigation<DeviceCenterView>(NavigationRoutes.DeviceCenter);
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

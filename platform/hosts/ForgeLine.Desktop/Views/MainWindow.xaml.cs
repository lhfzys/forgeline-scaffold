using System.ComponentModel;
using System.Windows;
using ForgeLine.Desktop.Services;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Infrastructure.Preferences;
using ForgeLine.Infrastructure.Timing;
using Serilog;
using Wpf.Ui.Controls;

namespace ForgeLine.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;
    private readonly UserPreferencesCoordinator _preferences;
    private readonly StartupTimer _startupTimer;
    private readonly ILogger _logger;
    private bool _firstFrameVisible;
    private bool _initialNavigationCompleted;
    private bool _interfaceReadyScheduled;
    private bool _startupSummaryWritten;

    public MainWindow(
        MainWindowViewModel viewModel,
        UserPreferencesCoordinator preferences,
        StartupTimer startupTimer,
        ILogger logger)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _preferences = preferences;
        _startupTimer = startupTimer;
        _logger = logger;
        DataContext = viewModel;

        ApplyInitialWindowPlacement(preferences.Current.Window);
        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
        Closing += OnClosing;
        _viewModel.InitialNavigationCompleted += OnInitialNavigationCompleted;
        _startupTimer.Mark(StartupStage.ShellConstructed);
    }

    private void ApplyInitialWindowPlacement(WindowPreferences preferences)
    {
        var workArea = SystemParameters.WorkArea;
        var placement = WindowPlacementResolver.Resolve(
            preferences,
            new ScreenBounds(workArea.Left, workArea.Top, workArea.Width, workArea.Height));

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;

        if (placement.IsMaximized)
            WindowState = WindowState.Maximized;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        // Let Prism finish creating the ContentRegion before requesting the first page.
        Dispatcher.BeginInvoke(
            new Action(_viewModel.InitializeNavigation),
            System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    private void OnContentRendered(object? sender, EventArgs e)
    {
        if (_firstFrameVisible)
            return;

        _firstFrameVisible = true;
        _startupTimer.Mark(StartupStage.FirstFrameVisible);
        ScheduleInterfaceReadyIfPossible();
    }

    private void OnInitialNavigationCompleted()
    {
        _initialNavigationCompleted = true;
        ScheduleInterfaceReadyIfPossible();
    }

    private void ScheduleInterfaceReadyIfPossible()
    {
        if (!_firstFrameVisible || !_initialNavigationCompleted || _interfaceReadyScheduled)
            return;

        _interfaceReadyScheduled = true;
        Dispatcher.BeginInvoke(
            new Action(WriteStartupSummary),
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private void WriteStartupSummary()
    {
        if (_startupSummaryWritten)
            return;

        _startupSummaryWritten = true;
        _startupTimer.Mark(StartupStage.InterfaceReady);
        _startupTimer.Mark(StartupStage.BackgroundCompleted);

        var summary = _startupTimer.Snapshot();
        _logger.Information(
            "StartupSummary {@StartupSummary} BackgroundWorkCount={BackgroundWorkCount}",
            summary,
            0);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        var bounds = WindowState is WindowState.Maximized or WindowState.Minimized
            ? RestoreBounds
            : new Rect(Left, Top, Width, Height);

        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        _preferences.UpdateWindow(new WindowPreferences
        {
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            State = WindowState == WindowState.Maximized
                ? WindowStatePreference.Maximized
                : WindowStatePreference.Normal,
        });
    }
}

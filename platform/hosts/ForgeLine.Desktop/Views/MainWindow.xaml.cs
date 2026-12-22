using System.ComponentModel;
using System.Windows;
using ForgeLine.Desktop.Services;
using ForgeLine.Desktop.ViewModels;
using ForgeLine.Infrastructure.Preferences;
using Wpf.Ui.Controls;

namespace ForgeLine.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;
    private readonly UserPreferencesCoordinator _preferences;

    public MainWindow(MainWindowViewModel viewModel, UserPreferencesCoordinator preferences)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _preferences = preferences;
        DataContext = viewModel;

        ApplyInitialWindowPlacement(preferences.Current.Window);
        Loaded += OnLoaded;
        Closing += OnClosing;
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

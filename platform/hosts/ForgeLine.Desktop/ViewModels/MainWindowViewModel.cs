using ForgeLine.Desktop.Services;
using ForgeLine.Desktop.Navigation;
using ForgeLine.Infrastructure.Preferences;
using ForgeLine.UI.Theming;
using Prism.Commands;
using Prism.Mvvm;
using Prism.Regions;

namespace ForgeLine.Desktop.ViewModels;

public sealed class MainWindowViewModel : BindableBase
{
    private readonly ThemeService _themeService;
    private readonly IRegionManager _regionManager;
    private readonly UserPreferencesCoordinator _preferences;
    private string? _currentRoute;
    private bool _isContentPlaceholderVisible = true;
    private bool _initialNavigationCompleted;

    public MainWindowViewModel(
        ThemeService themeService,
        IRegionManager regionManager,
        UserPreferencesCoordinator preferences)
    {
        _themeService = themeService;
        _regionManager = regionManager;
        _preferences = preferences;
        ToggleThemeCommand = new DelegateCommand(ToggleTheme);
        NavigateCommand = new DelegateCommand<string>(Navigate);
    }

    public string Title => "ForgeLine";

    public string PageTitle => _currentRoute == NavigationRoutes.DeviceCenter
        ? "Device center"
        : "Operations overview";

    public string PageSubtitle => _currentRoute == NavigationRoutes.DeviceCenter
        ? "Device center placeholder, hosted in ContentRegion by Prism."
        : "Overview placeholder, hosted in ContentRegion by Prism.";

    public string StageLabel => "M0-05b · Prism navigation";

    public string PlaceholderTitle => "Preparing content region";

    public string PlaceholderBody =>
        "The initial page is opening through Prism navigation.";

    public string RegionMarker => "prism:RegionManager.RegionName=\"ContentRegion\"";

    public bool IsOverviewActive => _currentRoute == NavigationRoutes.Overview;

    public bool IsDeviceCenterActive => _currentRoute == NavigationRoutes.DeviceCenter;

    public bool IsContentPlaceholderVisible
    {
        get => _isContentPlaceholderVisible;
        private set => SetProperty(ref _isContentPlaceholderVisible, value);
    }

    public string CurrentThemeText => $"Current theme: {_themeService.CurrentTheme}";

    public string ThemeToggleText => _themeService.CurrentTheme == ThemeMode.Dark
        ? "Switch to light theme"
        : "Switch to dark theme";

    public DelegateCommand ToggleThemeCommand { get; }

    public DelegateCommand<string> NavigateCommand { get; }

    public event Action? InitialNavigationCompleted;

    public void InitializeNavigation()
    {
        Navigate(NavigationRoutes.Overview);
    }

    private void Navigate(string route)
    {
        if (string.IsNullOrWhiteSpace(route) || route == _currentRoute)
            return;

        _regionManager.RequestNavigate(
            NavigationRoutes.ContentRegion,
            route,
            result => OnNavigationCompleted(route, result));
    }

    private void OnNavigationCompleted(string route, NavigationResult result)
    {
        if (result.Result != true)
            return;

        _currentRoute = route;
        IsContentPlaceholderVisible = false;

        RaisePropertyChanged(nameof(PageTitle));
        RaisePropertyChanged(nameof(PageSubtitle));
        RaisePropertyChanged(nameof(IsOverviewActive));
        RaisePropertyChanged(nameof(IsDeviceCenterActive));

        if (route == NavigationRoutes.Overview && !_initialNavigationCompleted)
        {
            _initialNavigationCompleted = true;
            InitialNavigationCompleted?.Invoke();
        }
    }

    private void ToggleTheme()
    {
        var nextTheme = _themeService.CurrentTheme == ThemeMode.Dark
            ? ThemeMode.Light
            : ThemeMode.Dark;

        _themeService.Apply(nextTheme);
        _preferences.UpdateTheme(nextTheme == ThemeMode.Dark
            ? ThemePreference.Dark
            : ThemePreference.Light);
        RaisePropertyChanged(nameof(CurrentThemeText));
        RaisePropertyChanged(nameof(ThemeToggleText));
    }
}

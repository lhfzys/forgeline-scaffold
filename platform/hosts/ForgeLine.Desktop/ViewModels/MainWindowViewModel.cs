using ForgeLine.UI.Theming;
using Prism.Commands;
using Prism.Mvvm;

namespace ForgeLine.Desktop.ViewModels;

public sealed class MainWindowViewModel : BindableBase
{
    private readonly ThemeService _themeService;

    public MainWindowViewModel(ThemeService themeService)
    {
        _themeService = themeService;
        ToggleThemeCommand = new DelegateCommand(ToggleTheme);
    }

    public string Title => "ForgeLine";

    public string PageTitle => "Operations overview";

    public string PageSubtitle => "Window chrome and shell layout are ready. Prism page navigation arrives in M0-05b.";

    public string StageLabel => "M0-05a · static layout";

    public string PlaceholderTitle => "Content region ready";

    public string PlaceholderBody =>
        "This is the ForgeLine shell skeleton. Overview and Device center will be hosted in this region through Prism navigation in the next step.";

    public string RegionMarker => "prism:RegionManager.RegionName=\"ContentRegion\"";

    public string CurrentThemeText => $"Current theme: {_themeService.CurrentTheme}";

    public string ThemeToggleText => _themeService.CurrentTheme == ThemeMode.Dark
        ? "Switch to light theme"
        : "Switch to dark theme";

    public DelegateCommand ToggleThemeCommand { get; }

    private void ToggleTheme()
    {
        var nextTheme = _themeService.CurrentTheme == ThemeMode.Dark
            ? ThemeMode.Light
            : ThemeMode.Dark;

        _themeService.Apply(nextTheme);
        RaisePropertyChanged(nameof(CurrentThemeText));
        RaisePropertyChanged(nameof(ThemeToggleText));
    }
}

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

    public string Subtitle => "Desktop host skeleton · M0-04b theme integration";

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

using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ForgeLine.UI.Theming;

public enum ThemeMode
{
    Dark,
    Light
}

public sealed class ThemeService
{
    private readonly ResourceDictionary _resources;
    private ResourceDictionary _palette;

    public ThemeService(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        _resources = resources;
        _palette = FindPalette(resources)
            ?? throw new InvalidOperationException(
                "Merge a ForgeLine palette dictionary into Application.Resources before creating ThemeService.");
        CurrentTheme = GetTheme(_palette.Source);
    }

    public ThemeMode CurrentTheme { get; private set; }

    public void Apply(ThemeMode mode)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || !dispatcher.CheckAccess())
            throw new InvalidOperationException("ThemeService.Apply must be called on the UI thread.");

        var nextPalette = new ResourceDictionary { Source = CreatePaletteUri(mode) };
        var wpfUiTheme = mode == ThemeMode.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light;

        ApplicationThemeManager.Apply(wpfUiTheme, WindowBackdropType.None, true);

        var index = _resources.MergedDictionaries.IndexOf(_palette);
        if (index < 0)
        {
            var palette = FindPalette(_resources);
            index = palette is null ? -1 : _resources.MergedDictionaries.IndexOf(palette);
        }

        if (index < 0)
            throw new InvalidOperationException("The ForgeLine palette dictionary is no longer in Application.Resources.");

        _resources.MergedDictionaries[index] = nextPalette;
        _palette = nextPalette;
        CurrentTheme = mode;
    }

    private static Uri CreatePaletteUri(ThemeMode mode)
    {
        var fileName = mode == ThemeMode.Dark ? "Palette.Dark.xaml" : "Palette.Light.xaml";
        return new Uri($"pack://application:,,,/ForgeLine.UI;component/Themes/{fileName}", UriKind.Absolute);
    }

    private static ThemeMode GetTheme(Uri? source)
    {
        var sourceText = source?.OriginalString ?? string.Empty;
        if (sourceText.EndsWith("Palette.Dark.xaml", StringComparison.OrdinalIgnoreCase))
            return ThemeMode.Dark;
        if (sourceText.EndsWith("Palette.Light.xaml", StringComparison.OrdinalIgnoreCase))
            return ThemeMode.Light;

        throw new InvalidOperationException("The merged ForgeLine palette dictionary has an unknown source.");
    }

    private static ResourceDictionary? FindPalette(ResourceDictionary resources)
    {
        return resources.MergedDictionaries.FirstOrDefault(dictionary =>
        {
            var sourceText = dictionary.Source?.OriginalString;
            return sourceText is not null
                && (sourceText.EndsWith("Palette.Dark.xaml", StringComparison.OrdinalIgnoreCase)
                    || sourceText.EndsWith("Palette.Light.xaml", StringComparison.OrdinalIgnoreCase));
        });
    }
}

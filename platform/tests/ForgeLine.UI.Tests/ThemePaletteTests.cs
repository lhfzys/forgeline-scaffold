using System.Globalization;
using System.Xml.Linq;

namespace ForgeLine.UI.Tests;

public sealed class ThemePaletteTests
{
    private const double BodyTextContrast = 4.5;
    private const double NonTextContrast = 3.0;
    private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string[] ExpectedKeys =
    [
        "ForgeLine.Brush.Accent.Hover",
        "ForgeLine.Brush.Accent.Pressed",
        "ForgeLine.Brush.Accent.Primary",
        "ForgeLine.Brush.Accent.Subtle",
        "ForgeLine.Brush.Border.Default",
        "ForgeLine.Brush.Border.Focus",
        "ForgeLine.Brush.Border.Strong",
        "ForgeLine.Brush.Border.Subtle",
        "ForgeLine.Brush.DataSeries.1",
        "ForgeLine.Brush.DataSeries.2",
        "ForgeLine.Brush.DataSeries.3",
        "ForgeLine.Brush.DataSeries.4",
        "ForgeLine.Brush.DataSeries.5",
        "ForgeLine.Brush.DataSeries.6",
        "ForgeLine.Brush.Status.Danger",
        "ForgeLine.Brush.Status.Info",
        "ForgeLine.Brush.Status.Neutral",
        "ForgeLine.Brush.Status.Success",
        "ForgeLine.Brush.Status.Warning",
        "ForgeLine.Brush.Surface.Canvas",
        "ForgeLine.Brush.Surface.Card",
        "ForgeLine.Brush.Surface.Hover",
        "ForgeLine.Brush.Surface.Inset",
        "ForgeLine.Brush.Surface.Selected",
        "ForgeLine.Brush.Surface.Sidebar",
        "ForgeLine.Brush.Text.Disabled",
        "ForgeLine.Brush.Text.Muted",
        "ForgeLine.Brush.Text.OnAccent",
        "ForgeLine.Brush.Text.Primary",
        "ForgeLine.Brush.Text.Secondary",
    ];

    private static readonly string[] SurfaceKeys =
    [
        "ForgeLine.Brush.Surface.Canvas",
        "ForgeLine.Brush.Surface.Card",
        "ForgeLine.Brush.Surface.Hover",
        "ForgeLine.Brush.Surface.Inset",
        "ForgeLine.Brush.Surface.Selected",
        "ForgeLine.Brush.Surface.Sidebar",
    ];

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Palette_defines_the_expected_semantic_keys(string relativePath)
    {
        var palette = LoadPalette(relativePath);

        Assert.Equal(
            ExpectedKeys.OrderBy(key => key, StringComparer.Ordinal),
            palette.Keys.OrderBy(key => key, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Every_palette_entry_is_an_opaque_solid_color_brush(string relativePath)
    {
        var document = LoadDocument(relativePath);
        var brushElements = document.Root!
            .Elements()
            .Where(element => element.Attribute(XamlNamespace + "Key") is not null)
            .ToArray();

        Assert.NotEmpty(brushElements);
        Assert.All(brushElements, element =>
        {
            Assert.Equal("SolidColorBrush", element.Name.LocalName);
            var value = element.Attribute("Color")?.Value;
            Assert.Matches("^#[0-9A-Fa-f]{6}$", value);
        });
    }

    [Fact]
    public void Dark_and_light_palettes_have_identical_key_sets()
    {
        var darkKeys = LoadPalette("Themes/Palette.Dark.xaml").Keys.OrderBy(key => key, StringComparer.Ordinal);
        var lightKeys = LoadPalette("Themes/Palette.Light.xaml").Keys.OrderBy(key => key, StringComparer.Ordinal);

        Assert.Equal(darkKeys, lightKeys);
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Primary_and_secondary_text_meet_contrast_on_every_surface(string relativePath)
    {
        var palette = LoadPalette(relativePath);
        var textColors = new[]
        {
            "ForgeLine.Brush.Text.Primary",
            "ForgeLine.Brush.Text.Secondary",
        };

        foreach (var textColor in textColors)
        {
            foreach (var surfaceKey in SurfaceKeys)
                AssertContrast(palette, textColor, surfaceKey, BodyTextContrast);
        }
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Muted_text_meets_contrast_on_base_surfaces(string relativePath)
    {
        var palette = LoadPalette(relativePath);
        var baseSurfaces = new[]
        {
            "ForgeLine.Brush.Surface.Canvas",
            "ForgeLine.Brush.Surface.Sidebar",
            "ForgeLine.Brush.Surface.Card",
            "ForgeLine.Brush.Surface.Inset",
        };

        foreach (var surfaceKey in baseSurfaces)
            AssertContrast(palette, "ForgeLine.Brush.Text.Muted", surfaceKey, BodyTextContrast);
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Accent_text_meets_contrast_in_every_interaction_state(string relativePath)
    {
        var palette = LoadPalette(relativePath);
        var accentStates = new[]
        {
            "ForgeLine.Brush.Accent.Primary",
            "ForgeLine.Brush.Accent.Hover",
            "ForgeLine.Brush.Accent.Pressed",
        };

        foreach (var accentState in accentStates)
            AssertContrast(palette, "ForgeLine.Brush.Text.OnAccent", accentState, BodyTextContrast);
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Status_and_data_series_colors_meet_contrast_on_canvas_and_card(string relativePath)
    {
        var palette = LoadPalette(relativePath);
        var dataColors = palette.Keys
            .Where(key => key.StartsWith("ForgeLine.Brush.Status.", StringComparison.Ordinal)
                || key.StartsWith("ForgeLine.Brush.DataSeries.", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(dataColors);
        foreach (var dataColor in dataColors)
        {
            AssertContrast(palette, dataColor, "ForgeLine.Brush.Surface.Canvas", BodyTextContrast);
            AssertContrast(palette, dataColor, "ForgeLine.Brush.Surface.Card", BodyTextContrast);
        }
    }

    [Theory]
    [InlineData("Themes/Palette.Dark.xaml")]
    [InlineData("Themes/Palette.Light.xaml")]
    public void Focus_ring_meets_non_text_contrast_on_canvas_and_card(string relativePath)
    {
        var palette = LoadPalette(relativePath);

        AssertContrast(palette, "ForgeLine.Brush.Border.Focus", "ForgeLine.Brush.Surface.Canvas", NonTextContrast);
        AssertContrast(palette, "ForgeLine.Brush.Border.Focus", "ForgeLine.Brush.Surface.Card", NonTextContrast);
    }

    private static XDocument LoadDocument(string relativePath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, relativePath);
        Assert.True(File.Exists(path), $"Palette file was not copied to test output: {path}");
        return XDocument.Load(path, LoadOptions.PreserveWhitespace);
    }

    private static Dictionary<string, RgbColor> LoadPalette(string relativePath)
    {
        var document = LoadDocument(relativePath);
        var palette = new Dictionary<string, RgbColor>(StringComparer.Ordinal);

        foreach (var element in document.Root!.Elements())
        {
            var key = element.Attribute(XamlNamespace + "Key")?.Value;
            if (key is null)
                continue;

            Assert.Equal("SolidColorBrush", element.Name.LocalName);
            var hex = element.Attribute("Color")?.Value;
            Assert.NotNull(hex);
            palette.Add(key, RgbColor.Parse(hex));
        }

        return palette;
    }

    private static void AssertContrast(
        IReadOnlyDictionary<string, RgbColor> palette,
        string foregroundKey,
        string backgroundKey,
        double minimumRatio)
    {
        var ratio = ContrastRatio(palette[foregroundKey], palette[backgroundKey]);
        Assert.True(
            ratio >= minimumRatio,
            $"{foregroundKey} on {backgroundKey} has contrast {ratio:F2}:1; expected at least {minimumRatio:F1}:1.");
    }

    private static double ContrastRatio(RgbColor foreground, RgbColor background)
    {
        var lighter = Math.Max(RelativeLuminance(foreground), RelativeLuminance(background));
        var darker = Math.Min(RelativeLuminance(foreground), RelativeLuminance(background));
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(RgbColor color)
    {
        return (0.2126 * Linearize(color.R))
            + (0.7152 * Linearize(color.G))
            + (0.0722 * Linearize(color.B));
    }

    private static double Linearize(byte channel)
    {
        var srgb = channel / 255.0;
        return srgb <= 0.04045
            ? srgb / 12.92
            : Math.Pow((srgb + 0.055) / 1.055, 2.4);
    }

    private readonly record struct RgbColor(byte R, byte G, byte B)
    {
        public static RgbColor Parse(string hex)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(hex);
            Assert.Equal(7, hex.Length);
            Assert.Equal('#', hex[0]);

            return new RgbColor(
                byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }
    }
}

namespace ForgeLine.Infrastructure.Preferences;

public readonly record struct ScreenBounds(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;

    public double Bottom => Top + Height;
}

public sealed record WindowPlacement(
    double Left,
    double Top,
    double Width,
    double Height,
    bool IsMaximized);

public static class WindowPlacementResolver
{
    public const double MinimumVisibleWidth = 160;
    public const double MinimumVisibleHeight = 96;

    public static WindowPlacement Resolve(
        WindowPreferences preferences,
        ScreenBounds workArea)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        if (!IsUsableScreen(workArea))
            return CenteredDefault(workArea);

        var width = Math.Min(preferences.Width, workArea.Width);
        var height = Math.Min(preferences.Height, workArea.Height);

        if (preferences.Left is not { } left
            || preferences.Top is not { } top
            || !double.IsFinite(left)
            || !double.IsFinite(top))
        {
            return Centered(width, height, workArea, preferences.State);
        }

        var visibleWidth = Math.Min(left + width, workArea.Right) - Math.Max(left, workArea.Left);
        var visibleHeight = Math.Min(top + height, workArea.Bottom) - Math.Max(top, workArea.Top);
        if (visibleWidth < MinimumVisibleWidth || visibleHeight < MinimumVisibleHeight)
            return CenteredDefault(workArea, preferences.State);

        var maximumLeft = Math.Max(workArea.Left, workArea.Right - width);
        var maximumTop = Math.Max(workArea.Top, workArea.Bottom - height);

        return new WindowPlacement(
            Math.Clamp(left, workArea.Left, maximumLeft),
            Math.Clamp(top, workArea.Top, maximumTop),
            width,
            height,
            preferences.State == WindowStatePreference.Maximized);
    }

    private static WindowPlacement CenteredDefault(ScreenBounds workArea, WindowStatePreference state = WindowStatePreference.Normal)
    {
        var width = Math.Min(WindowPreferences.DefaultWidth, IsUsableScreen(workArea) ? workArea.Width : WindowPreferences.DefaultWidth);
        var height = Math.Min(WindowPreferences.DefaultHeight, IsUsableScreen(workArea) ? workArea.Height : WindowPreferences.DefaultHeight);
        return Centered(width, height, workArea, state);
    }

    private static WindowPlacement Centered(
        double width,
        double height,
        ScreenBounds workArea,
        WindowStatePreference state)
    {
        var left = IsUsableScreen(workArea) ? workArea.Left + Math.Max(0, (workArea.Width - width) / 2) : 0;
        var top = IsUsableScreen(workArea) ? workArea.Top + Math.Max(0, (workArea.Height - height) / 2) : 0;
        return new WindowPlacement(left, top, width, height, state == WindowStatePreference.Maximized);
    }

    private static bool IsUsableScreen(ScreenBounds screen)
    {
        return double.IsFinite(screen.Left)
            && double.IsFinite(screen.Top)
            && double.IsFinite(screen.Width)
            && double.IsFinite(screen.Height)
            && screen.Width > 0
            && screen.Height > 0;
    }
}

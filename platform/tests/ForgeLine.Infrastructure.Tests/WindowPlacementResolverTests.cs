using ForgeLine.Infrastructure.Preferences;

namespace ForgeLine.Infrastructure.Tests;

public sealed class WindowPlacementResolverTests
{
    private static readonly ScreenBounds WorkArea = new(0, 0, 1920, 1040);

    [Fact]
    public void No_saved_position_centers_the_saved_size_in_the_work_area()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences { Width = 1600, Height = 900 },
            WorkArea);

        Assert.Equal(160, placement.Left);
        Assert.Equal(70, placement.Top);
        Assert.Equal(1600, placement.Width);
        Assert.Equal(900, placement.Height);
        Assert.False(placement.IsMaximized);
    }

    [Fact]
    public void Valid_saved_position_and_maximized_state_are_preserved()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences
            {
                Left = 200,
                Top = 120,
                Width = 1400,
                Height = 900,
                State = WindowStatePreference.Maximized,
            },
            WorkArea);

        Assert.Equal(200, placement.Left);
        Assert.Equal(120, placement.Top);
        Assert.Equal(1400, placement.Width);
        Assert.Equal(900, placement.Height);
        Assert.True(placement.IsMaximized);
    }

    [Fact]
    public void Offscreen_position_falls_back_to_the_centered_default_bounds()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences
            {
                Left = 5000,
                Top = 5000,
                Width = 1400,
                Height = 900,
                State = WindowStatePreference.Maximized,
            },
            WorkArea);

        Assert.Equal(320, placement.Left);
        Assert.Equal(120, placement.Top);
        Assert.Equal(1280, placement.Width);
        Assert.Equal(800, placement.Height);
        Assert.True(placement.IsMaximized);
    }

    [Fact]
    public void Partially_visible_window_is_clamped_fully_into_the_work_area()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences { Left = 1500, Top = 500, Width = 1280, Height = 800 },
            WorkArea);

        Assert.Equal(640, placement.Left);
        Assert.Equal(240, placement.Top);
        Assert.Equal(1280, placement.Width);
        Assert.Equal(800, placement.Height);
    }

    [Fact]
    public void Window_with_too_little_visible_area_falls_back_to_the_centered_default()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences { Left = 1800, Top = 1000, Width = 1280, Height = 800 },
            WorkArea);

        Assert.Equal(320, placement.Left);
        Assert.Equal(120, placement.Top);
        Assert.Equal(1280, placement.Width);
        Assert.Equal(800, placement.Height);
    }

    [Fact]
    public void Oversized_window_is_clamped_to_the_work_area()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences { Width = 3000, Height = 2000 },
            WorkArea);

        Assert.Equal(0, placement.Left);
        Assert.Equal(0, placement.Top);
        Assert.Equal(1920, placement.Width);
        Assert.Equal(1040, placement.Height);
    }

    [Fact]
    public void Saved_position_on_another_monitor_is_treated_as_offscreen_for_the_primary_work_area()
    {
        var placement = WindowPlacementResolver.Resolve(
            new WindowPreferences { Left = -1500, Top = 100, Width = 1280, Height = 800 },
            WorkArea);

        Assert.Equal(320, placement.Left);
        Assert.Equal(120, placement.Top);
        Assert.Equal(1280, placement.Width);
        Assert.Equal(800, placement.Height);
    }
}

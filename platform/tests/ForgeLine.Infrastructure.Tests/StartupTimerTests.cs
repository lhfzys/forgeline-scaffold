using ForgeLine.Infrastructure.Timing;

namespace ForgeLine.Infrastructure.Tests;

public sealed class StartupTimerTests
{
    [Fact]
    public void Marks_report_milliseconds_from_t0_and_the_first_mark_wins()
    {
        var startedAtUtc = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        long timestamp = 10_000;
        var timer = new StartupTimer(
            () => timestamp,
            1_000,
            () => startedAtUtc);

        var empty = timer.Snapshot();
        Assert.Equal(startedAtUtc, empty.T0StartedAtUtc);
        Assert.Null(empty.ConfigurationCompletedMs);
        Assert.Null(empty.FirstFrameVisibleMs);
        Assert.Null(empty.InterfaceReadyMs);
        Assert.Null(empty.T0ToT1Ms);
        Assert.Null(empty.T0ToT2Ms);

        timestamp += 12;
        timer.Mark(StartupStage.ConfigurationCompleted);
        timestamp += 8;
        timer.Mark(StartupStage.LoggingStarted);
        timestamp += 5;
        timer.Mark(StartupStage.PreferencesCompleted);
        timestamp += 10;
        timer.Mark(StartupStage.AppInitialized);
        timestamp += 15;
        timer.Mark(StartupStage.ContainerRegistered);
        timestamp += 5;
        timer.Mark(StartupStage.ThemeApplied);
        timestamp += 20;
        timer.Mark(StartupStage.ShellConstructed);
        timestamp += 15;
        timer.Mark(StartupStage.FirstFrameVisible);
        timestamp += 7;
        timer.Mark(StartupStage.InterfaceReady);
        timer.Mark(StartupStage.BackgroundCompleted);

        timestamp += 1_000;
        timer.Mark(StartupStage.FirstFrameVisible);

        var summary = timer.Snapshot();
        Assert.Equal(12d, summary.ConfigurationCompletedMs!.Value);
        Assert.Equal(20d, summary.LoggingStartedMs!.Value);
        Assert.Equal(25d, summary.PreferencesCompletedMs!.Value);
        Assert.Equal(35d, summary.AppInitializedMs!.Value);
        Assert.Equal(50d, summary.ContainerRegisteredMs!.Value);
        Assert.Equal(55d, summary.ThemeAppliedMs!.Value);
        Assert.Equal(75d, summary.ShellConstructedMs!.Value);
        Assert.Equal(90d, summary.FirstFrameVisibleMs!.Value);
        Assert.Equal(97d, summary.InterfaceReadyMs!.Value);
        Assert.Equal(97d, summary.BackgroundCompletedMs!.Value);
        Assert.Equal(90d, summary.T0ToT1Ms!.Value);
        Assert.Equal(97d, summary.T0ToT2Ms!.Value);
        Assert.Equal(startedAtUtc, summary.T0StartedAtUtc);
    }

    [Fact]
    public void Elapsed_time_uses_the_timestamp_frequency()
    {
        long timestamp = 5_000;
        var timer = new StartupTimer(
            () => timestamp,
            4_000,
            () => DateTimeOffset.UnixEpoch);

        timestamp += 500;
        timer.Mark(StartupStage.FirstFrameVisible);
        timestamp += 500;
        timer.Mark(StartupStage.InterfaceReady);

        var summary = timer.Snapshot();
        Assert.Equal(125d, summary.T0ToT1Ms!.Value);
        Assert.Equal(250d, summary.T0ToT2Ms!.Value);
    }

    [Fact]
    public void Invalid_timestamp_frequency_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StartupTimer(
                () => 0,
                0,
                () => DateTimeOffset.UnixEpoch));
    }
}

using System.Diagnostics;

namespace ForgeLine.Infrastructure.Timing;

public enum StartupStage
{
    AppStarted,
    ConfigurationCompleted,
    LoggingStarted,
    PreferencesCompleted,
    AppInitialized,
    ContainerRegistered,
    ThemeApplied,
    ShellConstructed,
    FirstFrameVisible,
    InterfaceReady,
    BackgroundCompleted,
}

public sealed record StartupSummary
{
    public required DateTimeOffset T0StartedAtUtc { get; init; }

    public double? ConfigurationCompletedMs { get; init; }

    public double? LoggingStartedMs { get; init; }

    public double? PreferencesCompletedMs { get; init; }

    public double? AppInitializedMs { get; init; }

    public double? ContainerRegisteredMs { get; init; }

    public double? ThemeAppliedMs { get; init; }

    public double? ShellConstructedMs { get; init; }

    public double? FirstFrameVisibleMs { get; init; }

    public double? InterfaceReadyMs { get; init; }

    public double? BackgroundCompletedMs { get; init; }

    public double? T0ToT1Ms => FirstFrameVisibleMs;

    public double? T0ToT2Ms => InterfaceReadyMs;
}

public sealed class StartupTimer
{
    private readonly Func<long> _getTimestamp;
    private readonly long _timestampFrequency;
    private readonly long _startTimestamp;
    private readonly object _gate = new();
    private readonly Dictionary<StartupStage, long> _marks = [];

    public StartupTimer()
        : this(Stopwatch.GetTimestamp, Stopwatch.Frequency, static () => DateTimeOffset.UtcNow)
    {
    }

    internal StartupTimer(
        Func<long> getTimestamp,
        long timestampFrequency,
        Func<DateTimeOffset> getUtcNow)
    {
        ArgumentNullException.ThrowIfNull(getTimestamp);
        ArgumentNullException.ThrowIfNull(getUtcNow);
        if (timestampFrequency <= 0)
            throw new ArgumentOutOfRangeException(nameof(timestampFrequency));

        _getTimestamp = getTimestamp;
        _timestampFrequency = timestampFrequency;
        _startTimestamp = getTimestamp();
        T0StartedAtUtc = getUtcNow();
        _marks.Add(StartupStage.AppStarted, _startTimestamp);
    }

    public DateTimeOffset T0StartedAtUtc { get; }

    public void Mark(StartupStage stage)
    {
        lock (_gate)
        {
            _ = _marks.TryAdd(stage, _getTimestamp());
        }
    }

    public StartupSummary Snapshot()
    {
        lock (_gate)
        {
            return new StartupSummary
            {
                T0StartedAtUtc = T0StartedAtUtc,
                ConfigurationCompletedMs = ElapsedMilliseconds(StartupStage.ConfigurationCompleted),
                LoggingStartedMs = ElapsedMilliseconds(StartupStage.LoggingStarted),
                PreferencesCompletedMs = ElapsedMilliseconds(StartupStage.PreferencesCompleted),
                AppInitializedMs = ElapsedMilliseconds(StartupStage.AppInitialized),
                ContainerRegisteredMs = ElapsedMilliseconds(StartupStage.ContainerRegistered),
                ThemeAppliedMs = ElapsedMilliseconds(StartupStage.ThemeApplied),
                ShellConstructedMs = ElapsedMilliseconds(StartupStage.ShellConstructed),
                FirstFrameVisibleMs = ElapsedMilliseconds(StartupStage.FirstFrameVisible),
                InterfaceReadyMs = ElapsedMilliseconds(StartupStage.InterfaceReady),
                BackgroundCompletedMs = ElapsedMilliseconds(StartupStage.BackgroundCompleted),
            };
        }
    }

    private double? ElapsedMilliseconds(StartupStage stage)
    {
        return _marks.TryGetValue(stage, out var timestamp)
            ? (timestamp - _startTimestamp) * 1000.0 / _timestampFrequency
            : null;
    }
}

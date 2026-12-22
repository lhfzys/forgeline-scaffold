namespace ForgeLine.Infrastructure.Configuration;

public enum ConfigurationFileStatus
{
    Loaded,
    Missing,
    Invalid,
    Unreadable,
}

public sealed record BaseConfigurationLoadResult
{
    public required BaseConfiguration Value { get; init; }

    public required ConfigurationFileStatus Status { get; init; }

    public required IReadOnlyList<ConfigurationError> Errors { get; init; }

    public bool HasErrors => Errors.Count > 0;

    public bool UsedDefaults => Status != ConfigurationFileStatus.Loaded;
}

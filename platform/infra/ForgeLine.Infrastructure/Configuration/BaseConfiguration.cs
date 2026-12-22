namespace ForgeLine.Infrastructure.Configuration;

public sealed record BaseConfiguration
{
    public const int CurrentSchemaVersion = 1;

    public static BaseConfiguration Default { get; } = new();

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public LoggingConfiguration Logging { get; init; } = new();
}

public sealed record LoggingConfiguration
{
    public AppLogLevel MinimumLevel { get; init; } = AppLogLevel.Information;
}

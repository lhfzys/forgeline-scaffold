using System.Text.Json.Serialization;

namespace ForgeLine.Infrastructure.Preferences;

public sealed record UserPreferences
{
    public const int CurrentSchemaVersion = 1;

    public static UserPreferences Default { get; } = new();

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public ThemePreference Theme { get; init; } = ThemePreference.Dark;

    public WindowPreferences Window { get; init; } = new();
}

public sealed record WindowPreferences
{
    public const double DefaultWidth = 1280;
    public const double DefaultHeight = 800;
    public const double MinWidth = 1040;
    public const double MinHeight = 680;
    public const double MaxSize = 16384;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Left { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Top { get; init; }

    public double Width { get; init; } = DefaultWidth;

    public double Height { get; init; } = DefaultHeight;

    public WindowStatePreference State { get; init; } = WindowStatePreference.Normal;
}

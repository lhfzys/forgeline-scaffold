using ForgeLine.Infrastructure.Configuration;

namespace ForgeLine.Infrastructure.Preferences;

public enum PreferencesLoadStatus
{
    Loaded,
    Missing,
    Invalid,
    UnsupportedVersion,
    Unreadable,
}

public sealed record UserPreferencesLoadResult
{
    public required UserPreferences Value { get; init; }

    public required PreferencesLoadStatus Status { get; init; }

    public required IReadOnlyList<ConfigurationError> Errors { get; init; }

    public bool HasErrors => Errors.Count > 0;

    public bool UsedDefaults => Status != PreferencesLoadStatus.Loaded;
}

public static class PreferencesErrorCodes
{
    public const string BackupFailed = nameof(BackupFailed);
    public const string WriteFailed = nameof(WriteFailed);
    public const string InvalidPreferences = nameof(InvalidPreferences);
}

public sealed record PreferencesSaveResult
{
    public required bool Succeeded { get; init; }

    public string? ErrorCode { get; init; }

    public string? Message { get; init; }

    public string? BackupPath { get; init; }

    public static PreferencesSaveResult Success(string? backupPath = null)
    {
        return new PreferencesSaveResult { Succeeded = true, BackupPath = backupPath };
    }

    public static PreferencesSaveResult Failure(string errorCode, string message)
    {
        return new PreferencesSaveResult { Succeeded = false, ErrorCode = errorCode, Message = message };
    }
}

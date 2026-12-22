namespace ForgeLine.Infrastructure.Storage;

public static class AppPaths
{
    public const string ProductDirectoryName = "ForgeLine";
    public const string LogFileName = "forgeline-.log";
    public const string PreferencesFileName = "preferences.json";

    public static string GetBaseConfigurationPath(string applicationBaseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationBaseDirectory);
        return Path.Combine(applicationBaseDirectory, "config", "forgeline.json");
    }

    public static string? TryGetUserDataDirectory()
    {
        var localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrWhiteSpace(localApplicationData)
            ? null
            : Path.Combine(localApplicationData, ProductDirectoryName);
    }

    public static string? TryGetLogDirectory()
    {
        var userDataDirectory = TryGetUserDataDirectory();
        return userDataDirectory is null ? null : Path.Combine(userDataDirectory, "Logs");
    }

    public static string? TryGetPreferencesPath()
    {
        var userDataDirectory = TryGetUserDataDirectory();
        return userDataDirectory is null ? null : Path.Combine(userDataDirectory, PreferencesFileName);
    }

    public static string GetLogFilePath(string logDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);
        return Path.Combine(logDirectory, LogFileName);
    }
}

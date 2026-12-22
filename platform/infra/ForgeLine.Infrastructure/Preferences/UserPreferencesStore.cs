using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ForgeLine.Infrastructure.Configuration;

namespace ForgeLine.Infrastructure.Preferences;

public sealed class UserPreferencesStore
{
    private const string SchemaVersionProperty = "schemaVersion";
    private const string ThemeProperty = "theme";
    private const string WindowProperty = "window";
    private const string LeftProperty = "left";
    private const string TopProperty = "top";
    private const string WidthProperty = "width";
    private const string HeightProperty = "height";
    private const string StateProperty = "state";
    private const string RootPath = "$";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _gate = new();
    private bool _hasLoaded;
    private PreferencesLoadStatus _loadStatus = PreferencesLoadStatus.Missing;
    private bool _backupPending;
    private string? _blockingMessage;

    public UserPreferencesStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    public string FilePath { get; }

    public UserPreferencesLoadResult Load()
    {
        lock (_gate)
        {
            return LoadCore();
        }
    }

    public PreferencesSaveResult Save(UserPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        lock (_gate)
        {
            if (!_hasLoaded)
                _ = LoadCore();

            if (_loadStatus is PreferencesLoadStatus.UnsupportedVersion or PreferencesLoadStatus.Unreadable)
            {
                var errorCode = _loadStatus == PreferencesLoadStatus.UnsupportedVersion
                    ? ConfigurationErrorCodes.UnsupportedSchemaVersion
                    : ConfigurationErrorCodes.ReadFailed;
                return PreferencesSaveResult.Failure(
                    errorCode,
                    _blockingMessage ?? "The existing preferences file is protected from being overwritten.");
            }

            var snapshot = preferences with { SchemaVersion = UserPreferences.CurrentSchemaVersion };
            var invalid = ValidateForSave(snapshot);
            if (invalid is not null)
                return invalid;

            string? backupPath = null;
            if (_backupPending)
            {
                try
                {
                    backupPath = BackupInvalidFile();
                    _backupPending = false;
                }
                catch (Exception exception)
                {
                    return PreferencesSaveResult.Failure(
                        PreferencesErrorCodes.BackupFailed,
                        $"The invalid preferences file could not be backed up; it was not overwritten. {exception.Message}");
                }
            }

            string? temporaryPath = null;
            try
            {
                var fullPath = Path.GetFullPath(FilePath);
                var directory = Path.GetDirectoryName(fullPath)
                    ?? throw new IOException("The preferences path has no parent directory.");
                Directory.CreateDirectory(directory);

                temporaryPath = Path.Combine(
                    directory,
                    $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

                var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, WriteOptions);
                WriteAllBytesDurable(temporaryPath, bytes);

                if (File.Exists(fullPath))
                    File.Replace(temporaryPath, fullPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                else
                    File.Move(temporaryPath, fullPath);

                temporaryPath = null;
                _loadStatus = PreferencesLoadStatus.Loaded;
                _blockingMessage = null;
                return PreferencesSaveResult.Success(backupPath);
            }
            catch (Exception exception)
            {
                return PreferencesSaveResult.Failure(
                    PreferencesErrorCodes.WriteFailed,
                    $"The preferences file could not be saved. {exception.Message}");
            }
            finally
            {
                if (temporaryPath is not null)
                    TryDeleteTemporaryFile(temporaryPath);
            }
        }
    }

    private UserPreferencesLoadResult LoadCore()
    {
        _hasLoaded = true;
        _backupPending = false;
        _blockingMessage = null;

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(FilePath);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return StoreResult(UserPreferences.Default, PreferencesLoadStatus.Missing, []);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return StoreFailure(
                PreferencesLoadStatus.Unreadable,
                [
                    new ConfigurationError(
                        FilePath,
                        ConfigurationErrorCodes.ReadFailed,
                        $"Could not read the preferences file: {exception.Message}"),
                ]);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return StoreFailure(
                PreferencesLoadStatus.Invalid,
                [
                    new ConfigurationError(
                        FilePath,
                        ConfigurationErrorCodes.Utf8BomNotAllowed,
                        "UTF-8 BOM is not allowed. Save this file as UTF-8 without BOM.",
                        RootPath),
                ],
                allowRecovery: true);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(
                bytes,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                });
        }
        catch (JsonException exception)
        {
            return StoreFailure(
                PreferencesLoadStatus.Invalid,
                [
                    new ConfigurationError(
                        FilePath,
                        ConfigurationErrorCodes.InvalidJson,
                        $"Invalid JSON: {exception.Message}",
                        LineNumber: exception.LineNumber,
                        BytePositionInLine: exception.BytePositionInLine),
                ],
                allowRecovery: true);
        }

        using (document)
        {
            return ParsePreferences(document.RootElement);
        }
    }

    private UserPreferencesLoadResult ParsePreferences(JsonElement root)
    {
        var errors = new List<ConfigurationError>();
        if (root.ValueKind != JsonValueKind.Object)
        {
            errors.Add(
                new ConfigurationError(
                    FilePath,
                    ConfigurationErrorCodes.InvalidRootType,
                    $"The preferences root must be a JSON object. Actual: {DescribeValue(root)}.",
                    RootPath));
            return StoreFailure(PreferencesLoadStatus.Invalid, errors, allowRecovery: true);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasSchemaVersion = false;
        var hasUnsupportedVersion = false;
        var theme = ThemePreference.Dark;
        var window = new WindowPreferences();

        foreach (var property in root.EnumerateObject())
        {
            var path = PropertyPath(RootPath, property.Name);
            if (!seen.Add(property.Name))
            {
                errors.Add(DuplicatePropertyError(path, property.Name));
                continue;
            }

            switch (property.Name)
            {
                case SchemaVersionProperty:
                    hasSchemaVersion = true;
                    if (property.Value.ValueKind != JsonValueKind.Number
                        || !property.Value.TryGetInt32(out var version))
                    {
                        errors.Add(
                            InvalidValueError(
                                path,
                                $"Expected the integer {UserPreferences.CurrentSchemaVersion}. Actual: {DescribeValue(property.Value)}."));
                    }
                    else if (version != UserPreferences.CurrentSchemaVersion)
                    {
                        hasUnsupportedVersion = true;
                        errors.Add(
                            new ConfigurationError(
                                FilePath,
                                ConfigurationErrorCodes.UnsupportedSchemaVersion,
                                $"Unsupported schemaVersion {version}. This build supports {UserPreferences.CurrentSchemaVersion}.",
                                path));
                    }

                    break;

                case ThemeProperty:
                    if (property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { } themeText
                        || !TryParseTheme(themeText, out theme))
                    {
                        errors.Add(
                            InvalidValueError(
                                path,
                                $"Expected one of Dark, Light. Actual: {DescribeValue(property.Value)}."));
                    }

                    break;

                case WindowProperty:
                    if (property.Value.ValueKind != JsonValueKind.Object)
                    {
                        errors.Add(
                            InvalidValueError(path, $"Expected a JSON object. Actual: {DescribeValue(property.Value)}."));
                        break;
                    }

                    window = ReadWindow(property.Value, path, errors);
                    break;

                default:
                    errors.Add(
                        new ConfigurationError(
                            FilePath,
                            ConfigurationErrorCodes.UnknownProperty,
                            $"Unknown property '{property.Name}'. Allowed properties: {SchemaVersionProperty}, {ThemeProperty}, {WindowProperty}.",
                            path));
                    break;
            }
        }

        if (!hasSchemaVersion)
        {
            errors.Add(
                new ConfigurationError(
                    FilePath,
                    ConfigurationErrorCodes.RequiredPropertyMissing,
                    $"Property '{SchemaVersionProperty}' is required.",
                    PropertyPath(RootPath, SchemaVersionProperty)));
        }

        if (hasUnsupportedVersion)
            return StoreFailure(PreferencesLoadStatus.UnsupportedVersion, errors);

        if (errors.Count > 0)
            return StoreFailure(PreferencesLoadStatus.Invalid, errors, allowRecovery: true);

        return StoreResult(
            new UserPreferences { Theme = theme, Window = window },
            PreferencesLoadStatus.Loaded,
            []);
    }

    private WindowPreferences ReadWindow(JsonElement window, string windowPath, List<ConfigurationError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasLeft = false;
        var hasTop = false;
        double? left = null;
        double? top = null;
        var width = WindowPreferences.DefaultWidth;
        var height = WindowPreferences.DefaultHeight;
        var state = WindowStatePreference.Normal;

        foreach (var property in window.EnumerateObject())
        {
            var path = PropertyPath(windowPath, property.Name);
            if (!seen.Add(property.Name))
            {
                errors.Add(DuplicatePropertyError(path, property.Name));
                continue;
            }

            switch (property.Name)
            {
                case LeftProperty:
                    hasLeft = true;
                    if (TryReadFiniteNumber(property.Value, out var leftValue))
                        left = leftValue;
                    else
                        errors.Add(InvalidValueError(path, $"Expected a finite number. Actual: {DescribeValue(property.Value)}."));
                    break;

                case TopProperty:
                    hasTop = true;
                    if (TryReadFiniteNumber(property.Value, out var topValue))
                        top = topValue;
                    else
                        errors.Add(InvalidValueError(path, $"Expected a finite number. Actual: {DescribeValue(property.Value)}."));
                    break;

                case WidthProperty:
                    if (!TryReadFiniteNumber(property.Value, out var widthValue)
                        || widthValue < WindowPreferences.MinWidth
                        || widthValue > WindowPreferences.MaxSize)
                    {
                        errors.Add(
                            InvalidValueError(
                                path,
                                $"Expected a number between {WindowPreferences.MinWidth} and {WindowPreferences.MaxSize}. Actual: {DescribeValue(property.Value)}."));
                    }
                    else
                    {
                        width = widthValue;
                    }

                    break;

                case HeightProperty:
                    if (!TryReadFiniteNumber(property.Value, out var heightValue)
                        || heightValue < WindowPreferences.MinHeight
                        || heightValue > WindowPreferences.MaxSize)
                    {
                        errors.Add(
                            InvalidValueError(
                                path,
                                $"Expected a number between {WindowPreferences.MinHeight} and {WindowPreferences.MaxSize}. Actual: {DescribeValue(property.Value)}."));
                    }
                    else
                    {
                        height = heightValue;
                    }

                    break;

                case StateProperty:
                    if (property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { } stateText
                        || !TryParseWindowState(stateText, out state))
                    {
                        errors.Add(
                            InvalidValueError(path, $"Expected one of Normal, Maximized. Actual: {DescribeValue(property.Value)}."));
                    }

                    break;

                default:
                    errors.Add(
                        new ConfigurationError(
                            FilePath,
                            ConfigurationErrorCodes.UnknownProperty,
                            $"Unknown property '{property.Name}'. Allowed properties: {LeftProperty}, {TopProperty}, {WidthProperty}, {HeightProperty}, {StateProperty}.",
                            path));
                    break;
            }
        }

        if (hasLeft != hasTop)
        {
            var missing = hasLeft ? TopProperty : LeftProperty;
            errors.Add(
                new ConfigurationError(
                    FilePath,
                    ConfigurationErrorCodes.RequiredPropertyMissing,
                    "left and top must be provided together.",
                    PropertyPath(windowPath, missing)));
        }

        return new WindowPreferences
        {
            Left = left,
            Top = top,
            Width = width,
            Height = height,
            State = state,
        };
    }

    private string? BackupInvalidFile()
    {
        var fullPath = Path.GetFullPath(FilePath);
        if (!File.Exists(fullPath))
            return null;

        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new IOException("The preferences path has no parent directory.");
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(directory, $"preferences.invalid-{timestamp}.json");

        var suffix = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(directory, $"preferences.invalid-{timestamp}-{suffix++}.json");
        }

        File.Copy(fullPath, backupPath, overwrite: false);
        return backupPath;
    }

    private static PreferencesSaveResult? ValidateForSave(UserPreferences preferences)
    {
        if (!Enum.IsDefined(preferences.Theme) || !Enum.IsDefined(preferences.Window.State))
        {
            return PreferencesSaveResult.Failure(
                PreferencesErrorCodes.InvalidPreferences,
                "Preferences contain an undefined theme or window state; nothing was written.");
        }

        var window = preferences.Window;
        if ((window.Left is null) != (window.Top is null)
            || window.Left is { } left && !double.IsFinite(left)
            || window.Top is { } top && !double.IsFinite(top)
            || !double.IsFinite(window.Width)
            || !double.IsFinite(window.Height)
            || window.Width < WindowPreferences.MinWidth
            || window.Width > WindowPreferences.MaxSize
            || window.Height < WindowPreferences.MinHeight
            || window.Height > WindowPreferences.MaxSize)
        {
            return PreferencesSaveResult.Failure(
                PreferencesErrorCodes.InvalidPreferences,
                "Preferences contain invalid window bounds; nothing was written.");
        }

        return null;
    }

    private static void WriteAllBytesDurable(string path, byte[] bytes)
    {
        using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            FileOptions.WriteThrough);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private UserPreferencesLoadResult StoreFailure(
        PreferencesLoadStatus status,
        IReadOnlyList<ConfigurationError> errors,
        bool allowRecovery = false)
    {
        _loadStatus = status;
        _backupPending = allowRecovery;
        _blockingMessage = errors.FirstOrDefault()?.Message;
        return new UserPreferencesLoadResult
        {
            Value = UserPreferences.Default,
            Status = status,
            Errors = errors,
        };
    }

    private UserPreferencesLoadResult StoreResult(
        UserPreferences value,
        PreferencesLoadStatus status,
        IReadOnlyList<ConfigurationError> errors)
    {
        _loadStatus = status;
        _backupPending = false;
        _blockingMessage = null;
        return new UserPreferencesLoadResult
        {
            Value = value,
            Status = status,
            Errors = errors,
        };
    }

    private static bool TryReadFiniteNumber(JsonElement value, out double number)
    {
        number = default;
        return value.ValueKind == JsonValueKind.Number
            && value.TryGetDouble(out number)
            && double.IsFinite(number);
    }

    private static bool TryParseTheme(string value, out ThemePreference theme)
    {
        switch (value)
        {
            case "Dark":
                theme = ThemePreference.Dark;
                return true;
            case "Light":
                theme = ThemePreference.Light;
                return true;
            default:
                theme = default;
                return false;
        }
    }

    private static bool TryParseWindowState(string value, out WindowStatePreference state)
    {
        switch (value)
        {
            case "Normal":
                state = WindowStatePreference.Normal;
                return true;
            case "Maximized":
                state = WindowStatePreference.Maximized;
                return true;
            default:
                state = default;
                return false;
        }
    }

    private ConfigurationError InvalidValueError(string path, string message)
    {
        return new ConfigurationError(FilePath, ConfigurationErrorCodes.InvalidValue, message, path);
    }

    private ConfigurationError DuplicatePropertyError(string path, string propertyName)
    {
        return new ConfigurationError(
            FilePath,
            ConfigurationErrorCodes.DuplicateProperty,
            $"Property '{propertyName}' appears more than once.",
            path);
    }

    private static string PropertyPath(string parent, string propertyName)
    {
        return IsSimpleIdentifier(propertyName)
            ? $"{parent}.{propertyName}"
            : $"{parent}['{propertyName.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal)}']";
    }

    private static bool IsSimpleIdentifier(string value)
    {
        if (value.Length == 0 || !(char.IsAsciiLetter(value[0]) || value[0] == '_'))
            return false;

        foreach (var character in value.AsSpan(1))
        {
            if (!(char.IsAsciiLetterOrDigit(character) || character == '_'))
                return false;
        }

        return true;
    }

    private static string DescribeValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => $"string \"{Truncate(value.GetString() ?? string.Empty)}\"",
            JsonValueKind.Number => $"number {Truncate(value.GetRawText())}",
            JsonValueKind.True or JsonValueKind.False => $"boolean {value.GetRawText()}",
            JsonValueKind.Null => "null",
            JsonValueKind.Array => "array",
            JsonValueKind.Object => "object",
            _ => value.ValueKind.ToString(),
        };
    }

    private static string Truncate(string value)
    {
        return value.Length <= 64 ? value : $"{value[..64]}...";
    }
}

using System.Text.Json;

namespace ForgeLine.Infrastructure.Configuration;

public static class BaseConfigurationLoader
{
    private const string SchemaVersionProperty = "schemaVersion";
    private const string LoggingProperty = "logging";
    private const string MinimumLevelProperty = "minimumLevel";
    private const string RootPath = "$";

    private static readonly IReadOnlyDictionary<string, AppLogLevel> AllowedLogLevels =
        new Dictionary<string, AppLogLevel>(StringComparer.Ordinal)
        {
            ["Verbose"] = AppLogLevel.Verbose,
            ["Debug"] = AppLogLevel.Debug,
            ["Information"] = AppLogLevel.Information,
            ["Warning"] = AppLogLevel.Warning,
            ["Error"] = AppLogLevel.Error,
            ["Fatal"] = AppLogLevel.Fatal,
        };

    public static BaseConfigurationLoadResult Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(filePath);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new BaseConfigurationLoadResult
            {
                Value = BaseConfiguration.Default,
                Status = ConfigurationFileStatus.Missing,
                Errors = [],
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new BaseConfigurationLoadResult
            {
                Value = BaseConfiguration.Default,
                Status = ConfigurationFileStatus.Unreadable,
                Errors =
                [
                    new ConfigurationError(
                        filePath,
                        ConfigurationErrorCodes.ReadFailed,
                        $"Could not read the configuration file: {exception.Message}"),
                ],
            };
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Invalid(
                filePath,
                [
                    new ConfigurationError(
                        filePath,
                        ConfigurationErrorCodes.Utf8BomNotAllowed,
                        "UTF-8 BOM is not allowed. Save this file as UTF-8 without BOM.",
                        RootPath),
                ]);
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
            return Invalid(
                filePath,
                [
                    new ConfigurationError(
                        filePath,
                        ConfigurationErrorCodes.InvalidJson,
                        $"Invalid JSON: {exception.Message}",
                        LineNumber: exception.LineNumber,
                        BytePositionInLine: exception.BytePositionInLine),
                ]);
        }

        using (document)
        {
            return Validate(filePath, document.RootElement);
        }
    }

    private static BaseConfigurationLoadResult Validate(string filePath, JsonElement root)
    {
        var errors = new List<ConfigurationError>();

        if (root.ValueKind != JsonValueKind.Object)
        {
            errors.Add(
                new ConfigurationError(
                    filePath,
                    ConfigurationErrorCodes.InvalidRootType,
                    $"The configuration root must be a JSON object. Actual: {DescribeValue(root)}.",
                    RootPath));

            return Invalid(filePath, errors);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasSchemaVersion = false;
        var minimumLevel = AppLogLevel.Information;

        foreach (var property in root.EnumerateObject())
        {
            var path = PropertyPath(RootPath, property.Name);

            if (!seen.Add(property.Name))
            {
                errors.Add(DuplicatePropertyError(filePath, path, property.Name));
                continue;
            }

            switch (property.Name)
            {
                case SchemaVersionProperty:
                    hasSchemaVersion = true;
                    ValidateSchemaVersion(filePath, property.Value, path, errors);
                    break;

                case LoggingProperty:
                    if (property.Value.ValueKind != JsonValueKind.Object)
                    {
                        errors.Add(
                            InvalidValueError(
                                filePath,
                                path,
                                $"Expected a JSON object. Actual: {DescribeValue(property.Value)}."));
                        break;
                    }

                    minimumLevel = ReadLoggingConfiguration(filePath, property.Value, path, errors);
                    break;

                default:
                    errors.Add(
                        new ConfigurationError(
                            filePath,
                            ConfigurationErrorCodes.UnknownProperty,
                            $"Unknown property '{property.Name}'. Allowed properties: {SchemaVersionProperty}, {LoggingProperty}.",
                            path));
                    break;
            }
        }

        if (!hasSchemaVersion)
        {
            errors.Add(
                new ConfigurationError(
                    filePath,
                    ConfigurationErrorCodes.RequiredPropertyMissing,
                    $"Property '{SchemaVersionProperty}' is required.",
                    PropertyPath(RootPath, SchemaVersionProperty)));
        }

        if (errors.Count > 0)
            return Invalid(filePath, errors);

        return new BaseConfigurationLoadResult
        {
            Value = new BaseConfiguration
            {
                Logging = new LoggingConfiguration { MinimumLevel = minimumLevel },
            },
            Status = ConfigurationFileStatus.Loaded,
            Errors = [],
        };
    }

    private static void ValidateSchemaVersion(
        string filePath,
        JsonElement value,
        string path,
        List<ConfigurationError> errors)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var version))
        {
            errors.Add(
                InvalidValueError(
                    filePath,
                    path,
                    $"Expected the integer {BaseConfiguration.CurrentSchemaVersion}. Actual: {DescribeValue(value)}."));
            return;
        }

        if (version != BaseConfiguration.CurrentSchemaVersion)
        {
            errors.Add(
                new ConfigurationError(
                    filePath,
                    ConfigurationErrorCodes.UnsupportedSchemaVersion,
                    $"Unsupported schemaVersion {version}. This build supports {BaseConfiguration.CurrentSchemaVersion}.",
                    path));
        }
    }

    private static AppLogLevel ReadLoggingConfiguration(
        string filePath,
        JsonElement logging,
        string loggingPath,
        List<ConfigurationError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var minimumLevel = AppLogLevel.Information;

        foreach (var property in logging.EnumerateObject())
        {
            var path = PropertyPath(loggingPath, property.Name);

            if (!seen.Add(property.Name))
            {
                errors.Add(DuplicatePropertyError(filePath, path, property.Name));
                continue;
            }

            if (property.Name != MinimumLevelProperty)
            {
                errors.Add(
                    new ConfigurationError(
                        filePath,
                        ConfigurationErrorCodes.UnknownProperty,
                        $"Unknown property '{property.Name}'. Allowed properties: {MinimumLevelProperty}.",
                        path));
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.String
                || !AllowedLogLevels.TryGetValue(property.Value.GetString() ?? string.Empty, out var parsedLevel))
            {
                errors.Add(
                    InvalidValueError(
                        filePath,
                        path,
                        $"Expected one of {string.Join(", ", AllowedLogLevels.Keys)}. Actual: {DescribeValue(property.Value)}."));
                continue;
            }

            minimumLevel = parsedLevel;
        }

        return minimumLevel;
    }

    private static ConfigurationError InvalidValueError(string filePath, string path, string message)
    {
        return new ConfigurationError(filePath, ConfigurationErrorCodes.InvalidValue, message, path);
    }

    private static ConfigurationError DuplicatePropertyError(string filePath, string path, string propertyName)
    {
        return new ConfigurationError(
            filePath,
            ConfigurationErrorCodes.DuplicateProperty,
            $"Property '{propertyName}' appears more than once.",
            path);
    }

    private static BaseConfigurationLoadResult Invalid(string filePath, IReadOnlyList<ConfigurationError> errors)
    {
        return new BaseConfigurationLoadResult
        {
            Value = BaseConfiguration.Default,
            Status = ConfigurationFileStatus.Invalid,
            Errors = errors,
        };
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

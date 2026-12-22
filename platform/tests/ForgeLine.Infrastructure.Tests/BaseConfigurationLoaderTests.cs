using System.Text;
using ForgeLine.Infrastructure.Configuration;

namespace ForgeLine.Infrastructure.Tests;

public sealed class BaseConfigurationLoaderTests : IDisposable
{
    private readonly string _tempDirectory;
    private int _fileCounter;

    public BaseConfigurationLoaderTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "forgeline-infrastructure-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A failed test may still hold a handle; the temp folder is safe to leave for OS cleanup.
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above: do not hide the actual test failure with cleanup noise.
        }
    }

    [Fact]
    public void Defaults_are_schema_v1_and_information_level()
    {
        var configuration = BaseConfiguration.Default;

        Assert.Equal(BaseConfiguration.CurrentSchemaVersion, configuration.SchemaVersion);
        Assert.Equal(1, configuration.SchemaVersion);
        Assert.Equal(AppLogLevel.Information, configuration.Logging.MinimumLevel);
    }

    [Fact]
    public void Missing_file_returns_defaults_without_errors_or_creating_the_file()
    {
        var path = Path.Combine(_tempDirectory, "missing.json");

        var result = BaseConfigurationLoader.Load(path);

        Assert.Equal(ConfigurationFileStatus.Missing, result.Status);
        Assert.False(result.HasErrors);
        Assert.Empty(result.Errors);
        Assert.True(result.UsedDefaults);
        Assert.Equal(BaseConfiguration.Default, result.Value);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Valid_schema_version_alone_uses_the_default_logging_level()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        Assert.Equal(ConfigurationFileStatus.Loaded, result.Status);
        Assert.False(result.HasErrors);
        Assert.Empty(result.Errors);
        Assert.False(result.UsedDefaults);
        Assert.Equal(1, result.Value.SchemaVersion);
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Fact]
    public void Empty_logging_object_is_valid_and_uses_the_default_level()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {}
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        Assert.Equal(ConfigurationFileStatus.Loaded, result.Status);
        Assert.Empty(result.Errors);
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Theory]
    [InlineData("Verbose", AppLogLevel.Verbose)]
    [InlineData("Debug", AppLogLevel.Debug)]
    [InlineData("Information", AppLogLevel.Information)]
    [InlineData("Warning", AppLogLevel.Warning)]
    [InlineData("Error", AppLogLevel.Error)]
    [InlineData("Fatal", AppLogLevel.Fatal)]
    public void Supported_minimum_levels_are_loaded(string text, AppLogLevel expected)
    {
        var path = WriteJson($$"""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "{{text}}"
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        Assert.Equal(ConfigurationFileStatus.Loaded, result.Status);
        Assert.Empty(result.Errors);
        Assert.False(result.UsedDefaults);
        Assert.Equal(expected, result.Value.Logging.MinimumLevel);
    }

    [Fact]
    public void Unsupported_schema_version_is_reported_and_defaults_are_used()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 2,
              "logging": {
                "minimumLevel": "Warning"
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        var error = AssertSingleError(result, ConfigurationErrorCodes.UnsupportedSchemaVersion, "$.schemaVersion");
        Assert.Equal(path, error.FilePath);
        Assert.Contains("2", error.Message, StringComparison.Ordinal);
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Fact]
    public void Missing_schema_version_is_a_required_property_error()
    {
        var path = WriteJson("""
            {
              "logging": {
                "minimumLevel": "Debug"
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.RequiredPropertyMissing, "$.schemaVersion");
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Theory]
    [InlineData("\"1\"")]
    [InlineData("1.5")]
    [InlineData("null")]
    [InlineData("true")]
    public void Schema_version_must_be_an_integer(string value)
    {
        var path = WriteJson($$"""
            {
              "schemaVersion": {{value}}
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.InvalidValue, "$.schemaVersion");
    }

    [Fact]
    public void Unknown_top_level_property_is_reported_and_no_partial_value_is_used()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "Warning"
              },
              "typo": true
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        var error = AssertSingleError(result, ConfigurationErrorCodes.UnknownProperty, "$.typo");
        Assert.Contains("schemaVersion", error.Message, StringComparison.Ordinal);
        Assert.Contains("logging", error.Message, StringComparison.Ordinal);
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Fact]
    public void Unknown_logging_property_is_reported()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "Warning",
                "console": true
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.UnknownProperty, "$.logging.console");
        Assert.Equal(AppLogLevel.Information, result.Value.Logging.MinimumLevel);
    }

    [Theory]
    [InlineData("information")]
    [InlineData("Trace")]
    [InlineData("")]
    public void Unknown_or_wrong_case_minimum_level_is_invalid(string value)
    {
        var path = WriteJson($$"""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "{{value}}"
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        var error = AssertSingleError(result, ConfigurationErrorCodes.InvalidValue, "$.logging.minimumLevel");
        Assert.Contains("Verbose", error.Message, StringComparison.Ordinal);
        Assert.Contains("Fatal", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Logging_must_be_an_object()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": []
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.InvalidValue, "$.logging");
    }

    [Fact]
    public void Root_must_be_an_object()
    {
        var path = WriteJson("""
            []
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.InvalidRootType, "$");
    }

    [Fact]
    public void Invalid_json_reports_a_parse_location()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "Debug"
            """);

        var result = BaseConfigurationLoader.Load(path);

        var error = AssertSingleError(result, ConfigurationErrorCodes.InvalidJson, null);
        Assert.Equal(path, error.FilePath);
        Assert.NotNull(error.LineNumber);
        Assert.NotNull(error.BytePositionInLine);
        Assert.Contains("Invalid JSON", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Utf8_bom_is_rejected_with_a_clear_error()
    {
        var payload = Encoding.UTF8.GetBytes("""
            { "schemaVersion": 1 }
            """);
        var bytes = new byte[payload.Length + 3];
        bytes[0] = 0xEF;
        bytes[1] = 0xBB;
        bytes[2] = 0xBF;
        payload.CopyTo(bytes, 3);
        var path = WriteBytes(bytes);

        var result = BaseConfigurationLoader.Load(path);

        var error = AssertSingleError(result, ConfigurationErrorCodes.Utf8BomNotAllowed, "$");
        Assert.Contains("without BOM", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Duplicate_top_level_property_is_reported()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "schemaVersion": 1
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.DuplicateProperty, "$.schemaVersion");
    }

    [Fact]
    public void Duplicate_logging_property_is_reported()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "Warning",
                "minimumLevel": "Error"
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.DuplicateProperty, "$.logging.minimumLevel");
    }

    [Fact]
    public void Multiple_errors_are_collected_with_distinct_json_paths()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 2,
              "logging": {
                "minimumLevel": "trace",
                "console": true
              },
              "theme": "Dark"
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        Assert.Equal(ConfigurationFileStatus.Invalid, result.Status);
        Assert.Equal(BaseConfiguration.Default, result.Value);
        Assert.Equal(4, result.Errors.Count);
        Assert.Contains(result.Errors, error =>
            error.Code == ConfigurationErrorCodes.UnsupportedSchemaVersion && error.JsonPath == "$.schemaVersion");
        Assert.Contains(result.Errors, error =>
            error.Code == ConfigurationErrorCodes.InvalidValue && error.JsonPath == "$.logging.minimumLevel");
        Assert.Contains(result.Errors, error =>
            error.Code == ConfigurationErrorCodes.UnknownProperty && error.JsonPath == "$.logging.console");
        Assert.Contains(result.Errors, error =>
            error.Code == ConfigurationErrorCodes.UnknownProperty && error.JsonPath == "$.theme");
        Assert.All(result.Errors, error => Assert.Equal(path, error.FilePath));
    }

    [Fact]
    public void Unknown_property_names_with_special_characters_use_bracket_json_paths()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "bad-name": true
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.UnknownProperty, "$['bad-name']");
    }

    [Fact]
    public void Unreadable_path_is_reported_without_throwing()
    {
        var result = BaseConfigurationLoader.Load(_tempDirectory);

        Assert.Equal(ConfigurationFileStatus.Unreadable, result.Status);
        Assert.Equal(BaseConfiguration.Default, result.Value);
        Assert.True(result.HasErrors);
        var error = Assert.Single(result.Errors);
        Assert.Equal(ConfigurationErrorCodes.ReadFailed, error.Code);
        Assert.Equal(_tempDirectory, error.FilePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_path_is_rejected_as_an_argument_error(string path)
    {
        Assert.Throws<ArgumentException>(() => BaseConfigurationLoader.Load(path));
    }

    [Fact]
    public void Trailing_comma_is_rejected_by_strict_json_parsing()
    {
        var path = WriteJson("""
            {
              "schemaVersion": 1,
              "logging": {
                "minimumLevel": "Debug",
              }
            }
            """);

        var result = BaseConfigurationLoader.Load(path);

        AssertSingleError(result, ConfigurationErrorCodes.InvalidJson, null);
    }

    private string WriteJson(string json)
    {
        return WriteBytes(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json));
    }

    private string WriteBytes(byte[] bytes)
    {
        var path = Path.Combine(_tempDirectory, $"config-{++_fileCounter}.json");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static ConfigurationError AssertSingleError(
        BaseConfigurationLoadResult result,
        string expectedCode,
        string? expectedJsonPath)
    {
        Assert.Equal(ConfigurationFileStatus.Invalid, result.Status);
        Assert.True(result.HasErrors);
        Assert.True(result.UsedDefaults);
        Assert.Equal(BaseConfiguration.Default, result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(expectedJsonPath, error.JsonPath);
        Assert.NotEmpty(error.Message);
        return error;
    }
}

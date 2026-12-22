using System.Globalization;
using System.Text;
using System.Text.Json;
using ForgeLine.Infrastructure.Configuration;
using ForgeLine.Infrastructure.Logging;
using ForgeLine.Infrastructure.Storage;
using Serilog.Events;

namespace ForgeLine.Infrastructure.Tests;

public sealed class AppLoggingTests : IDisposable
{
    private readonly string _tempDirectory;

    public AppLoggingTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "forgeline-logging-tests",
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
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void File_logging_writes_json_lines_with_properties_and_a_utc_timestamp()
    {
        using (var logging = AppLoggingFactory.Create(_tempDirectory, AppLogLevel.Information))
        {
            Assert.True(logging.FileLoggingEnabled);
            Assert.Null(logging.InitializationFailure);
            Assert.Equal(_tempDirectory, logging.LogDirectory);

            logging.Logger.Information(
                "ApplicationStarting {ApplicationName}",
                "ForgeLine.Desktop");
            logging.Logger.Warning(
                new InvalidOperationException("boom"),
                "Unhandled example exception");
        }

        var path = Assert.Single(Directory.GetFiles(_tempDirectory, "forgeline-*.log"));
        var bytes = File.ReadAllBytes(path);
        Assert.False(
            bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
            "Log files must be UTF-8 without BOM.");

        var lines = File.ReadAllLines(path).Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
        Assert.Equal(2, lines.Length);

        using var first = JsonDocument.Parse(lines[0]);
        Assert.Equal("Information", first.RootElement.GetProperty("Level").GetString());
        var properties = first.RootElement.GetProperty("Properties");
        Assert.Equal(
            "ForgeLine.Desktop",
            properties.GetProperty("ApplicationName").GetString());

        Assert.True(properties.TryGetProperty("UtcTimestamp", out var utcProperty));
        var utcText = utcProperty.GetString();
        Assert.NotNull(utcText);
        Assert.True(
            DateTimeOffset.TryParse(
                utcText,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var utcTimestamp));
        Assert.Equal(TimeSpan.Zero, utcTimestamp.Offset);

        using var second = JsonDocument.Parse(lines[1]);
        Assert.Equal("Warning", second.RootElement.GetProperty("Level").GetString());
        Assert.Contains(
            "boom",
            second.RootElement.GetProperty("Exception").GetString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Configured_minimum_level_filters_lower_level_events()
    {
        using (var logging = AppLoggingFactory.Create(_tempDirectory, AppLogLevel.Warning))
        {
            logging.Logger.Information("Filtered {Value}", 1);
            logging.Logger.Warning("Shown {Value}", 2);
        }

        var path = Assert.Single(Directory.GetFiles(_tempDirectory, "forgeline-*.log"));
        var lines = File.ReadAllLines(path).Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
        var line = Assert.Single(lines);

        using var document = JsonDocument.Parse(line);
        Assert.Equal("Warning", document.RootElement.GetProperty("Level").GetString());
        Assert.Contains("Shown", document.RootElement.GetProperty("RenderedMessage").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AppLogLevel.Verbose, LogEventLevel.Verbose)]
    [InlineData(AppLogLevel.Debug, LogEventLevel.Debug)]
    [InlineData(AppLogLevel.Information, LogEventLevel.Information)]
    [InlineData(AppLogLevel.Warning, LogEventLevel.Warning)]
    [InlineData(AppLogLevel.Error, LogEventLevel.Error)]
    [InlineData(AppLogLevel.Fatal, LogEventLevel.Fatal)]
    public void Configuration_levels_map_to_serilog_levels(AppLogLevel input, LogEventLevel expected)
    {
        Assert.Equal(expected, AppLoggingFactory.MapLevel(input));
    }

    [Fact]
    public void Log_directory_failure_falls_back_without_throwing()
    {
        var blocker = Path.Combine(_tempDirectory, "blocker");
        File.WriteAllText(blocker, "not a directory");
        var invalidLogDirectory = Path.Combine(blocker, "logs");

        using var logging = AppLoggingFactory.Create(invalidLogDirectory, AppLogLevel.Information);

        Assert.False(logging.FileLoggingEnabled);
        Assert.Null(logging.LogDirectory);
        Assert.NotNull(logging.InitializationFailure);
        Assert.NotEmpty(logging.InitializationFailure);
        Assert.Equal(
            _tempDirectory,
            Directory.GetParent(invalidLogDirectory)!.Parent!.FullName);

        var exception = Record.Exception(() => logging.Logger.Warning("Trace fallback {Value}", 1));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_log_directory_uses_the_trace_fallback(string? logDirectory)
    {
        using var logging = AppLoggingFactory.Create(logDirectory, AppLogLevel.Information);

        Assert.False(logging.FileLoggingEnabled);
        Assert.NotNull(logging.InitializationFailure);
        Assert.Null(Record.Exception(() => logging.Logger.Information("Fallback works")));
    }

    [Fact]
    public void Disposing_twice_is_safe()
    {
        var logging = AppLoggingFactory.Create(_tempDirectory, AppLogLevel.Information);

        logging.Dispose();
        var exception = Record.Exception(logging.Dispose);

        Assert.Null(exception);
    }

    [Fact]
    public void App_paths_produce_the_documented_configuration_and_log_names()
    {
        Assert.Equal(
            Path.Combine("C:\\app", "config", "forgeline.json"),
            AppPaths.GetBaseConfigurationPath("C:\\app"));
        Assert.Equal(
            Path.Combine("C:\\logs", "forgeline-.log"),
            AppPaths.GetLogFilePath("C:\\logs"));
        Assert.EndsWith(Path.DirectorySeparatorChar + AppPaths.ProductDirectoryName, AppPaths.TryGetUserDataDirectory(), StringComparison.Ordinal);
    }
}

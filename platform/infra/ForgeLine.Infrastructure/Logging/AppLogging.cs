using System.Diagnostics;
using System.Text;
using ForgeLine.Infrastructure.Configuration;
using ForgeLine.Infrastructure.Storage;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Json;
using ILogger = Serilog.ILogger;

namespace ForgeLine.Infrastructure.Logging;

public sealed class AppLogging : IDisposable
{
    private readonly Logger _logger;
    private int _disposed;

    internal AppLogging(Logger logger, bool fileLoggingEnabled, string? logDirectory, string? initializationFailure)
    {
        _logger = logger;
        FileLoggingEnabled = fileLoggingEnabled;
        LogDirectory = logDirectory;
        InitializationFailure = initializationFailure;
    }

    public ILogger Logger => _logger;

    public bool FileLoggingEnabled { get; }

    public string? LogDirectory { get; }

    public string? InitializationFailure { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _logger.Dispose();
    }
}

public static class AppLoggingFactory
{
    public const long FileSizeLimitBytes = 10L * 1024 * 1024;
    public const int RetainedFileCountLimit = 14;

    public static AppLogging Create(string? logDirectory, AppLogLevel minimumLevel)
    {
        var serilogLevel = MapLevel(minimumLevel);

        if (string.IsNullOrWhiteSpace(logDirectory))
            return CreateFallback(serilogLevel, "The per-user log directory is unavailable.");

        try
        {
            Directory.CreateDirectory(logDirectory);

            var logger = new LoggerConfiguration()
                .MinimumLevel.Is(serilogLevel)
                .Enrich.With(new UtcTimestampEnricher())
                .WriteTo.File(
                    formatter: new JsonFormatter(renderMessage: true),
                    path: AppPaths.GetLogFilePath(logDirectory),
                    fileSizeLimitBytes: FileSizeLimitBytes,
                    buffered: false,
                    shared: false,
                    flushToDiskInterval: TimeSpan.FromSeconds(1),
                    rollingInterval: RollingInterval.Day,
                    rollOnFileSizeLimit: true,
                    retainedFileCountLimit: RetainedFileCountLimit,
                    encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
                .CreateLogger();

            return new AppLogging(logger, fileLoggingEnabled: true, logDirectory, initializationFailure: null);
        }
        catch (Exception exception)
        {
            return CreateFallback(serilogLevel, $"{exception.GetType().Name}: {exception.Message}");
        }
    }

    internal static LogEventLevel MapLevel(AppLogLevel level)
    {
        return level switch
        {
            AppLogLevel.Verbose => LogEventLevel.Verbose,
            AppLogLevel.Debug => LogEventLevel.Debug,
            AppLogLevel.Information => LogEventLevel.Information,
            AppLogLevel.Warning => LogEventLevel.Warning,
            AppLogLevel.Error => LogEventLevel.Error,
            AppLogLevel.Fatal => LogEventLevel.Fatal,
            _ => LogEventLevel.Information,
        };
    }

    private static AppLogging CreateFallback(LogEventLevel level, string reason)
    {
        var logger = new LoggerConfiguration()
            .MinimumLevel.Is(level)
            .Enrich.With(new UtcTimestampEnricher())
            .WriteTo.Sink(new TraceLogSink())
            .CreateLogger();

        return new AppLogging(logger, fileLoggingEnabled: false, logDirectory: null, initializationFailure: reason);
    }
}

internal sealed class UtcTimestampEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("UtcTimestamp", logEvent.Timestamp.UtcDateTime));
    }
}

internal sealed class TraceLogSink : ILogEventSink
{
    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        Trace.WriteLine($"[{logEvent.Level}] {logEvent.RenderMessage()}");
        if (logEvent.Exception is not null)
            Trace.WriteLine(logEvent.Exception);
    }
}

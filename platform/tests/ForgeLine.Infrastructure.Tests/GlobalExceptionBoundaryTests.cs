using ForgeLine.Infrastructure.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace ForgeLine.Infrastructure.Tests;

public sealed class GlobalExceptionBoundaryTests
{
    [Fact]
    public void Terminating_appdomain_exception_is_fatal_and_flushes()
    {
        var sink = new CollectingSink();
        var flushCount = 0;
        using var logger = CreateLogger(sink);
        using var boundary = new GlobalExceptionBoundary(logger, () => flushCount++);
        var exception = new InvalidOperationException("boom");

        boundary.OnUnhandledException(null, new UnhandledExceptionEventArgs(exception, isTerminating: true));

        var logEvent = Assert.Single(sink.Events);
        Assert.Equal(LogEventLevel.Fatal, logEvent.Level);
        Assert.Same(exception, logEvent.Exception);
        Assert.Equal("True", logEvent.Properties["IsTerminating"].ToString());
        Assert.Equal(1, flushCount);
    }

    [Fact]
    public void Non_terminating_appdomain_exception_is_logged_without_flushing()
    {
        var sink = new CollectingSink();
        var flushCount = 0;
        using var logger = CreateLogger(sink);
        using var boundary = new GlobalExceptionBoundary(logger, () => flushCount++);

        boundary.OnUnhandledException(
            null,
            new UnhandledExceptionEventArgs(new InvalidOperationException("non-fatal"), isTerminating: false));

        var logEvent = Assert.Single(sink.Events);
        Assert.Equal(LogEventLevel.Fatal, logEvent.Level);
        Assert.Equal("False", logEvent.Properties["IsTerminating"].ToString());
        Assert.Equal(0, flushCount);
    }

    [Fact]
    public void Unobserved_task_exception_is_logged_and_marked_observed()
    {
        var sink = new CollectingSink();
        using var logger = CreateLogger(sink);
        using var boundary = new GlobalExceptionBoundary(logger);
        var aggregate = new AggregateException(
            new InvalidOperationException("first"),
            new InvalidOperationException("second"));
        var args = new UnobservedTaskExceptionEventArgs(aggregate);

        boundary.OnUnobservedTaskException(null, args);

        Assert.True(args.Observed);
        var logEvent = Assert.Single(sink.Events);
        Assert.Equal(LogEventLevel.Error, logEvent.Level);
        Assert.Same(aggregate, logEvent.Exception);
        Assert.Equal("2", logEvent.Properties["ExceptionCount"].ToString());
    }

    [Fact]
    public void Disposing_twice_is_safe()
    {
        using var logger = CreateLogger(new CollectingSink());
        var boundary = new GlobalExceptionBoundary(logger);

        boundary.Dispose();
        var exception = Record.Exception(boundary.Dispose);

        Assert.Null(exception);
    }

    private static Logger CreateLogger(CollectingSink sink)
    {
        return new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .WriteTo.Sink(sink)
            .CreateLogger();
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent)
        {
            Events.Add(logEvent);
        }
    }
}

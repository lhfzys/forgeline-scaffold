using System.Diagnostics;
using Serilog;

namespace ForgeLine.Infrastructure.Logging;

public sealed class GlobalExceptionBoundary : IDisposable
{
    private readonly ILogger _logger;
    private readonly Action? _flushOnFatal;
    private bool _disposed;

    public GlobalExceptionBoundary(ILogger logger, Action? flushOnFatal = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _flushOnFatal = flushOnFatal;

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    internal void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        TryWrite(() =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                _logger.Fatal(
                    exception,
                    "Unhandled exception. IsTerminating={IsTerminating}",
                    e.IsTerminating);
            }
            else
            {
                _logger.Fatal(
                    "Unhandled non-Exception object of type {ExceptionType}. IsTerminating={IsTerminating}",
                    e.ExceptionObject?.GetType().FullName ?? "null",
                    e.IsTerminating);
            }
        });

        if (e.IsTerminating)
        {
            TryFlush();
        }
    }

    internal void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        TryWrite(() =>
            _logger.Error(
                e.Exception,
                "Unobserved task exception with {ExceptionCount} inner exception(s)",
                e.Exception.InnerExceptions.Count));

        e.SetObserved();
    }

    private void TryWrite(Action write)
    {
        try
        {
            write();
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"GlobalExceptionBoundary logging failed: {exception}");
        }
    }

    private void TryFlush()
    {
        try
        {
            _flushOnFatal?.Invoke();
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"GlobalExceptionBoundary flush failed: {exception}");
        }
    }
}

using ForgeLine.Infrastructure.Preferences;
using Serilog;

namespace ForgeLine.Desktop.Services;

public sealed class UserPreferencesCoordinator
{
    private readonly UserPreferencesStore? _store;
    private readonly ILogger _logger;

    public UserPreferencesCoordinator(
        UserPreferencesStore? store,
        UserPreferences initialPreferences,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(initialPreferences);
        _store = store;
        Current = initialPreferences;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public UserPreferences Current { get; private set; }

    public void UpdateTheme(ThemePreference theme)
    {
        if (theme == Current.Theme)
            return;

        Persist(Current with { Theme = theme });
    }

    public void UpdateWindow(WindowPreferences window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window == Current.Window)
            return;

        Persist(Current with { Window = window });
    }

    private void Persist(UserPreferences next)
    {
        Current = next;

        if (_store is null)
        {
            _logger.Warning("PreferencesSaveUnavailable {Reason}", "The per-user preferences path is unavailable.");
            return;
        }

        PreferencesSaveResult result;
        try
        {
            result = _store.Save(next);
        }
        catch (Exception exception)
        {
            result = PreferencesSaveResult.Failure(
                "UnexpectedSaveFailure",
                $"{exception.GetType().Name}: {exception.Message}");
        }

        if (result.Succeeded)
        {
            _logger.Information(
                "PreferencesSaved {Theme} {WindowState}",
                next.Theme,
                next.Window.State);

            if (result.BackupPath is not null)
            {
                _logger.Information(
                    "PreferencesRecoveredFromInvalid {BackupPath}",
                    result.BackupPath);
            }
        }
        else
        {
            _logger.Warning(
                "PreferencesSaveFailed {ErrorCode} {Detail}",
                result.ErrorCode,
                result.Message);
        }
    }
}

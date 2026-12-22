using System.Text;
using System.Text.Json;
using ForgeLine.Infrastructure.Configuration;
using ForgeLine.Infrastructure.Preferences;

namespace ForgeLine.Infrastructure.Tests;

public sealed class UserPreferencesStoreTests : IDisposable
{
    private readonly string _tempDirectory;

    public UserPreferencesStoreTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "forgeline-preferences-tests",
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

    private string PreferencesPath => Path.Combine(_tempDirectory, "preferences.json");

    [Fact]
    public void Defaults_are_dark_and_use_the_default_window()
    {
        var preferences = UserPreferences.Default;

        Assert.Equal(UserPreferences.CurrentSchemaVersion, preferences.SchemaVersion);
        Assert.Equal(ThemePreference.Dark, preferences.Theme);
        Assert.Null(preferences.Window.Left);
        Assert.Null(preferences.Window.Top);
        Assert.Equal(1280, preferences.Window.Width);
        Assert.Equal(800, preferences.Window.Height);
        Assert.Equal(WindowStatePreference.Normal, preferences.Window.State);
    }

    [Fact]
    public void Missing_file_returns_defaults_without_creating_a_file()
    {
        var store = new UserPreferencesStore(PreferencesPath);

        var result = store.Load();

        Assert.Equal(PreferencesLoadStatus.Missing, result.Status);
        Assert.False(result.HasErrors);
        Assert.Empty(result.Errors);
        Assert.True(result.UsedDefaults);
        Assert.Equal(UserPreferences.Default, result.Value);
        Assert.False(File.Exists(PreferencesPath));
    }

    [Fact]
    public void Valid_file_loads_theme_and_normal_window_bounds_and_maximized_state()
    {
        WriteJson("""
            {
              "schemaVersion": 1,
              "theme": "Light",
              "window": {
                "left": 300.5,
                "top": 150.25,
                "width": 1400,
                "height": 900,
                "state": "Maximized"
              }
            }
            """);
        var store = new UserPreferencesStore(PreferencesPath);

        var result = store.Load();

        Assert.Equal(PreferencesLoadStatus.Loaded, result.Status);
        Assert.Empty(result.Errors);
        Assert.False(result.UsedDefaults);
        Assert.Equal(ThemePreference.Light, result.Value.Theme);
        Assert.Equal(300.5, result.Value.Window.Left);
        Assert.Equal(150.25, result.Value.Window.Top);
        Assert.Equal(1400, result.Value.Window.Width);
        Assert.Equal(900, result.Value.Window.Height);
        Assert.Equal(WindowStatePreference.Maximized, result.Value.Window.State);
    }

    [Fact]
    public void Missing_optional_fields_use_defaults()
    {
        WriteJson("""
            {
              "schemaVersion": 1
            }
            """);
        var store = new UserPreferencesStore(PreferencesPath);

        var result = store.Load();

        Assert.Equal(PreferencesLoadStatus.Loaded, result.Status);
        Assert.Empty(result.Errors);
        Assert.Equal(UserPreferences.Default, result.Value);
    }

    [Fact]
    public void Invalid_fields_are_reported_with_field_paths_and_defaults_are_used()
    {
        WriteJson("""
            {
              "schemaVersion": 1,
              "theme": "Blue",
              "window": {
                "left": 100,
                "width": 500,
                "height": 99999,
                "state": "Minimized",
                "extra": true
              }
            }
            """);
        var store = new UserPreferencesStore(PreferencesPath);

        var result = store.Load();

        Assert.Equal(PreferencesLoadStatus.Invalid, result.Status);
        Assert.Equal(UserPreferences.Default, result.Value);
        Assert.Equal(6, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.InvalidValue && e.JsonPath == "$.theme");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.RequiredPropertyMissing && e.JsonPath == "$.window.top");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.InvalidValue && e.JsonPath == "$.window.width");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.InvalidValue && e.JsonPath == "$.window.height");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.InvalidValue && e.JsonPath == "$.window.state");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.UnknownProperty && e.JsonPath == "$.window.extra");
    }

    [Fact]
    public void Missing_schema_version_duplicate_fields_and_unknown_top_level_fields_are_reported()
    {
        WriteJson("""
            {
              "theme": "Light",
              "theme": "Dark",
              "extra": true
            }
            """);
        var store = new UserPreferencesStore(PreferencesPath);

        var result = store.Load();

        Assert.Equal(PreferencesLoadStatus.Invalid, result.Status);
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.RequiredPropertyMissing && e.JsonPath == "$.schemaVersion");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.DuplicateProperty && e.JsonPath == "$.theme");
        Assert.Contains(result.Errors, e => e.Code == ConfigurationErrorCodes.UnknownProperty && e.JsonPath == "$.extra");
    }

    [Fact]
    public void Invalid_json_and_utf8_bom_are_invalid_v1_content()
    {
        File.WriteAllBytes(PreferencesPath, [0xEF, 0xBB, 0xBF, (byte)'{', (byte)'}']);
        var bomStore = new UserPreferencesStore(PreferencesPath);
        var bom = bomStore.Load();

        Assert.Equal(PreferencesLoadStatus.Invalid, bom.Status);
        Assert.Equal(ConfigurationErrorCodes.Utf8BomNotAllowed, Assert.Single(bom.Errors).Code);

        WriteText("""
            {
              "schemaVersion": 1,
              "window": {
            """);
        var brokenStore = new UserPreferencesStore(PreferencesPath);
        var broken = brokenStore.Load();

        Assert.Equal(PreferencesLoadStatus.Invalid, broken.Status);
        var error = Assert.Single(broken.Errors);
        Assert.Equal(ConfigurationErrorCodes.InvalidJson, error.Code);
        Assert.NotNull(error.LineNumber);
        Assert.NotNull(error.BytePositionInLine);
    }

    [Fact]
    public void Unsupported_schema_version_is_not_overwritten_and_creates_no_backup()
    {
        var original = """
            {
              "schemaVersion": 2,
              "theme": "Light"
            }
            """;
        WriteText(original);
        var store = new UserPreferencesStore(PreferencesPath);

        var load = store.Load();
        var save = store.Save(new UserPreferences { Theme = ThemePreference.Light });

        Assert.Equal(PreferencesLoadStatus.UnsupportedVersion, load.Status);
        Assert.Contains(load.Errors, e => e.Code == ConfigurationErrorCodes.UnsupportedSchemaVersion);
        Assert.False(save.Succeeded);
        Assert.Equal(ConfigurationErrorCodes.UnsupportedSchemaVersion, save.ErrorCode);
        Assert.Equal(original.ReplaceLineEndings("\n"), File.ReadAllText(PreferencesPath).ReplaceLineEndings("\n"));
        Assert.Empty(Directory.GetFiles(_tempDirectory, "preferences.invalid-*.json"));
    }

    [Fact]
    public void Unreadable_path_is_not_overwritten_by_save()
    {
        Directory.CreateDirectory(PreferencesPath);
        var store = new UserPreferencesStore(PreferencesPath);

        var load = store.Load();
        var save = store.Save(UserPreferences.Default);

        Assert.Equal(PreferencesLoadStatus.Unreadable, load.Status);
        Assert.Equal(ConfigurationErrorCodes.ReadFailed, Assert.Single(load.Errors).Code);
        Assert.False(save.Succeeded);
        Assert.Equal(ConfigurationErrorCodes.ReadFailed, save.ErrorCode);
        Assert.True(Directory.Exists(PreferencesPath));
    }

    [Fact]
    public void Save_round_trips_through_an_atomic_replacement_without_temp_files()
    {
        var store = new UserPreferencesStore(PreferencesPath);
        Assert.True(store.Load().Status == PreferencesLoadStatus.Missing);
        var initial = new UserPreferences
        {
            Theme = ThemePreference.Light,
            Window = new WindowPreferences
            {
                Left = 320,
                Top = 140,
                Width = 1400,
                Height = 900,
                State = WindowStatePreference.Maximized,
            },
        };

        var first = store.Save(initial);
        Assert.True(first.Succeeded);
        Assert.Null(first.BackupPath);
        var savedText = File.ReadAllText(PreferencesPath);
        Assert.Contains("\n  \"schemaVersion\": 1", savedText, StringComparison.Ordinal);

        var updated = initial with { Theme = ThemePreference.Dark };
        var second = store.Save(updated);
        Assert.True(second.Succeeded);

        var bytes = File.ReadAllBytes(PreferencesPath);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.Empty(Directory.GetFiles(_tempDirectory, "*.tmp"));
        using var document = JsonDocument.Parse(bytes);
        Assert.Equal("Dark", document.RootElement.GetProperty("theme").GetString());
        Assert.Equal(1400, document.RootElement.GetProperty("window").GetProperty("width").GetDouble());

        var reloaded = new UserPreferencesStore(PreferencesPath).Load();
        Assert.Equal(PreferencesLoadStatus.Loaded, reloaded.Status);
        Assert.Equal(updated, reloaded.Value);
    }

    [Fact]
    public void Save_omits_left_and_top_when_no_position_is_set()
    {
        var store = new UserPreferencesStore(PreferencesPath);
        store.Load();

        var result = store.Save(UserPreferences.Default with
        {
            Window = new WindowPreferences { Width = 1500, Height = 950 },
        });

        Assert.True(result.Succeeded);
        using var document = JsonDocument.Parse(File.ReadAllBytes(PreferencesPath));
        var window = document.RootElement.GetProperty("window");
        Assert.False(window.TryGetProperty("left", out _));
        Assert.False(window.TryGetProperty("top", out _));
        Assert.Equal(1500, window.GetProperty("width").GetDouble());
        Assert.Equal(950, window.GetProperty("height").GetDouble());
        Assert.Equal("Normal", window.GetProperty("state").GetString());
    }

    [Fact]
    public void Invalid_v1_preferences_are_backed_up_before_the_first_save()
    {
        var original = """
            {
              "schemaVersion": 1,
              "theme": "Blue"
            }
            """;
        WriteText(original);
        var store = new UserPreferencesStore(PreferencesPath);
        Assert.Equal(PreferencesLoadStatus.Invalid, store.Load().Status);
        var replacement = new UserPreferences
        {
            Theme = ThemePreference.Light,
            Window = new WindowPreferences
            {
                Left = 100,
                Top = 120,
                Width = 1300,
                Height = 820,
            },
        };

        var firstSave = store.Save(replacement);

        Assert.True(firstSave.Succeeded);
        Assert.NotNull(firstSave.BackupPath);
        Assert.StartsWith("preferences.invalid-", Path.GetFileName(firstSave.BackupPath), StringComparison.Ordinal);
        Assert.Equal(original.ReplaceLineEndings("\n"), File.ReadAllText(firstSave.BackupPath).ReplaceLineEndings("\n"));
        Assert.Equal(replacement, new UserPreferencesStore(PreferencesPath).Load().Value);

        var secondSave = store.Save(replacement with { Theme = ThemePreference.Dark });
        Assert.True(secondSave.Succeeded);
        Assert.Null(secondSave.BackupPath);
        Assert.Single(Directory.GetFiles(_tempDirectory, "preferences.invalid-*.json"));
    }

    [Fact]
    public void Save_failure_preserves_the_existing_file_and_cleans_the_temporary_file()
    {
        var store = new UserPreferencesStore(PreferencesPath);
        store.Load();
        Assert.True(store.Save(new UserPreferences { Theme = ThemePreference.Dark }).Succeeded);
        var original = File.ReadAllBytes(PreferencesPath);

        PreferencesSaveResult result;
        using (File.Open(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            result = store.Save(new UserPreferences { Theme = ThemePreference.Light });
        }

        Assert.False(result.Succeeded);
        Assert.Equal(PreferencesErrorCodes.WriteFailed, result.ErrorCode);
        Assert.Equal(original, File.ReadAllBytes(PreferencesPath));
        Assert.Empty(Directory.GetFiles(_tempDirectory, "*.tmp"));
    }

    [Fact]
    public void Save_rejects_invalid_bounds_without_touching_the_file()
    {
        var store = new UserPreferencesStore(PreferencesPath);
        store.Load();

        var result = store.Save(new UserPreferences
        {
            Window = new WindowPreferences { Width = 500 },
        });

        Assert.False(result.Succeeded);
        Assert.Equal(PreferencesErrorCodes.InvalidPreferences, result.ErrorCode);
        Assert.False(File.Exists(PreferencesPath));
        Assert.Empty(Directory.GetFiles(_tempDirectory, "*.tmp"));
    }

    private void WriteJson(string json)
    {
        WriteText(json);
    }

    private void WriteText(string text)
    {
        File.WriteAllText(
            PreferencesPath,
            text,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}

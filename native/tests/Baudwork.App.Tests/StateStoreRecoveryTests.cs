using Baudwork.App.Services;
using Baudwork.Core.Log;
using Xunit;

namespace Baudwork.App.Tests;

public class StateStoreRecoveryTests
{
    [Fact]
    public void Backup_is_loaded_when_the_primary_file_is_corrupt()
    {
        var directory = NewDirectory();
        try
        {
            var first = new PersistedState();
            first.Prefs.Callsign = "N0CALL";
            first.Qsos.Add(new Qso { Call = "K1ABC" });
            StateStore.SaveTo(first, directory);

            var second = new PersistedState();
            second.Prefs.Callsign = "N0CALL";
            second.Qsos.Add(new Qso { Call = "K1ABC" });
            second.Qsos.Add(new Qso { Call = "W1XYZ" });
            StateStore.SaveTo(second, directory);

            File.WriteAllText(Path.Combine(directory, "state.json"), "{ not json");
            var recovered = StateStore.LoadFrom(directory);

            Assert.Single(recovered.Qsos);
            Assert.Equal("K1ABC", recovered.Qsos[0].Call);
            Assert.Contains("backup", StateStore.LastLoadNote);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Missing_state_starts_fresh_without_a_load_warning()
    {
        var directory = NewDirectory();
        try
        {
            var state = StateStore.LoadFrom(directory);
            Assert.Empty(state.Qsos);
            Assert.Null(StateStore.LastLoadNote);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Legacy_settings_are_migrated_once_and_never_overwrite()
    {
        var legacy = NewDirectory();
        var current = Path.Combine(Path.GetTempPath(), "baudwork-state-" + Guid.NewGuid().ToString("N"));
        try
        {
            var old = new PersistedState();
            old.Prefs.Callsign = "K1ABC";
            old.Qsos.Add(new Qso { Call = "K1ABC" });
            StateStore.SaveTo(old, legacy);

            Assert.True(StateStore.MigrateFrom(legacy, current));
            var migrated = StateStore.LoadFrom(current);
            Assert.Equal("K1ABC", migrated.Prefs.Callsign);
            Assert.Single(migrated.Qsos);

            // A later start must not copy again or overwrite newer state.
            var newer = StateStore.LoadFrom(current);
            newer.Prefs.Callsign = "K2XYZ";
            StateStore.SaveTo(newer, current);

            Assert.False(StateStore.MigrateFrom(legacy, current));
            Assert.Equal("K2XYZ", StateStore.LoadFrom(current).Prefs.Callsign);
        }
        finally
        {
            if (Directory.Exists(legacy)) Directory.Delete(legacy, true);
            if (Directory.Exists(current)) Directory.Delete(current, true);
        }
    }

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "baudwork-state-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}

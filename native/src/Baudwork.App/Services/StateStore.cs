using System.Text.Json;
using System.Text.Json.Serialization;
using Baudwork.Core.Data;

namespace Baudwork.App.Services;

/// <summary>
/// JSON state in %LOCALAPPDATA%\Baudwork\state.json, written atomically with a
/// one-generation backup. If the primary file is unreadable, the backup is
/// loaded instead of silently replacing the operator's log with a fresh state.
/// </summary>
public static class StateStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Directory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Baudwork");

    /// <summary>The settings folder used before the rename, copied once on first start.</summary>
    private static string LegacyDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aether");

    public static string FilePath => Path.Combine(Directory, "state.json");

    public static string BackupPath => FilePath + ".bak";

    /// <summary>Set when the backup was used instead of the primary file.</summary>
    public static string? LastLoadNote { get; private set; }

    public static PersistedState Load()
    {
        var migrated = MigrateFrom(LegacyDirectory, Directory);
        var state = LoadFrom(Directory);
        if (migrated && string.IsNullOrEmpty(LastLoadNote))
            LastLoadNote = "Settings were carried over from the previous name of this app.";
        return state;
    }

    /// <summary>
    /// Copy an older settings folder into a new one, once. Returns false when
    /// there is nothing to migrate or the destination already exists, so a
    /// rename never looks like a wiped log and never overwrites real state.
    /// </summary>
    public static bool MigrateFrom(string legacyDirectory, string directory)
    {
        try
        {
            if (System.IO.Directory.Exists(directory)) return false;
            if (!System.IO.Directory.Exists(legacyDirectory)) return false;
            var legacy = Path.Combine(legacyDirectory, "state.json");
            if (!File.Exists(legacy)) return false;
            System.IO.Directory.CreateDirectory(directory);
            File.Copy(legacy, Path.Combine(directory, "state.json"));
            if (File.Exists(legacy + ".bak"))
                File.Copy(legacy + ".bak", Path.Combine(directory, "state.json.bak"));
            return true;
        }
        catch
        {
            // A failed copy must never stop the app from starting.
            return false;
        }
    }

    public static void Save(PersistedState state) => SaveTo(state, Directory);

    /// <summary>Load from an explicit directory. Used by recovery tests and tools.</summary>
    public static PersistedState LoadFrom(string directory)
    {
        LastLoadNote = null;
        var primary = Path.Combine(directory, "state.json");
        var backup = primary + ".bak";
        if (TryLoad(primary, out var state, out var primaryError)) return state;

        if (TryLoad(backup, out state, out _))
        {
            // Repair the primary from the good copy, so the next save does not
            // promote the corrupt file into the backup slot.
            try { File.Copy(backup, primary, true); }
            catch { /* Read-only or locked state directory: keep using the backup. */ }
            LastLoadNote = "The primary state file could not be read; the previous backup was loaded.";
            return state;
        }

        if (!string.IsNullOrWhiteSpace(primaryError) && File.Exists(primary))
            LastLoadNote = "The state file could not be read; a fresh session was started.";
        return PersistedState.Fresh();
    }

    /// <summary>Save into an explicit directory. Used by recovery tests and tools.</summary>
    public static void SaveTo(PersistedState state, string directory)
    {
        Normalise(state);
        System.IO.Directory.CreateDirectory(directory);
        var primary = Path.Combine(directory, "state.json");
        var backup = primary + ".bak";
        var temp = primary + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, Options));

        // Keep the last good file before replacing it. A failed backup copy must
        // not prevent the new state from being written.
        if (File.Exists(primary))
        {
            try { File.Copy(primary, backup, true); }
            catch { /* The backup is best-effort; the primary write still matters. */ }
        }

        File.Move(temp, primary, true);
    }

    private static bool TryLoad(string path, out PersistedState state, out string error)
    {
        state = PersistedState.Fresh();
        error = "";
        try
        {
            if (!File.Exists(path)) return false;
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<PersistedState>(json, Options);
            if (loaded is null)
            {
                error = "The state file is empty.";
                return false;
            }
            Normalise(loaded);
            state = loaded;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void Normalise(PersistedState state)
    {
        state.Prefs ??= new Prefs();
        state.Audio ??= new AudioSettings();
        state.Rig ??= new RigConfig();
        state.DxFeed ??= new DxFeedSettings();
        state.LastDraft ??= "";
        state.DxFeed.Port = Math.Clamp(state.DxFeed.Port, 1, 65535);
        state.DxFeed.Host = (state.DxFeed.Host ?? "").Trim();
        state.DxFeed.LoginCallsign = (state.DxFeed.LoginCallsign ?? "").Trim().ToUpperInvariant();
        state.Bookmarks ??= [];
        state.Qsos ??= [];
        state.Macros ??= PersistedState.DefaultMacros();
        state.Spots ??= [];

        if (!ModeCatalog.TryGet(state.ModeId, out _)) state.ModeId = "psk31";
        if (state.Macros.Count == 0) state.Macros = PersistedState.DefaultMacros();
        if (state.DialHz < 100_000)
            state.DialHz = BandPlan.CallingFrequency(state.ModeId, state.Band);
        state.Audio.InputLevel = Math.Clamp(state.Audio.InputLevel, 0, 100);
        state.Audio.OutputLevel = Math.Clamp(state.Audio.OutputLevel, 0, 100);
        state.Audio.Drive = Math.Clamp(state.Audio.Drive, 0, 100);
        state.Audio.WaterfallZoom = Math.Clamp(state.Audio.WaterfallZoom, 1, 4);
        state.Audio.WaterfallSeconds = Math.Clamp(state.Audio.WaterfallSeconds, 5, 120);
        state.Rig.PttLeadMs = Math.Clamp(state.Rig.PttLeadMs, 50, 2000);
    }
}

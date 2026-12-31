using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VxProxy;

/// <summary>
/// Persists VX Connector's own preferences: the last-used mode, whether to check
/// GitHub for new releases, and the IP of a simulator running on another PC. Read on
/// startup; written when the user changes one from
/// the tray menu. CLI flags are intentionally transient and never touch this file —
/// they're one-shot overrides.
///
/// Every write is a read-modify-write of the whole file. There is more than one key
/// now, and each setter has to preserve the others rather than serialize its own value
/// into a fresh document.
///
/// Note "Start with Windows" is deliberately NOT stored here — see
/// <see cref="StartupRegistration"/>: the registry is its only source of truth.
/// </summary>
public static class UserSettings
{
    /// <summary>
    /// Bumped when a saved value needs reinterpreting. Files written before this
    /// existed (v1.3.3 and earlier) have no "schema" key and are treated as 1.
    ///
    /// Adding a key doesn't need a bump — an absent key falls back to its default.
    ///
    /// 3: Folder Watcher left the tray menu, so a saved Folder Watcher mode can only
    /// be a leftover. Migrated again for those who re-picked it after schema 2.
    /// </summary>
    private const int CurrentSchema = 3;

    public static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "VxConnector", "settings.json");

    /// <summary>What's on disk. Null members mean "the file didn't say".</summary>
    private sealed record Stored(EngineMode? LastMode, bool? UpdateChecks, string? SimulatorIp, bool? LinkPromptAnswered, int Schema);

    public static EngineMode? LoadLastMode()
    {
        var stored = Read();
        if (stored.LastMode is not { } mode) return null;

        if (stored.Schema < CurrentSchema)
        {
            mode = MigrateFolderWatcher(mode);
            Write(stored with { LastMode = mode });
        }

        return mode;
    }

    public static void SaveLastMode(EngineMode mode) => Write(Read() with { LastMode = mode });

    /// <summary>Background update checks are on unless the user turned them off.</summary>
    public static bool LoadUpdateChecksEnabled() => Read().UpdateChecks ?? true;

    public static void SaveUpdateChecksEnabled(bool enabled) =>
        Write(Read() with { UpdateChecks = enabled });

    /// <summary>IPv4 address of the PC the sim runs on, or null for this PC.</summary>
    public static string? LoadSimulatorIp() =>
        SimConfig.TryParseSimulatorIp(Read().SimulatorIp, out var ip) ? ip : null;

    public static void SaveSimulatorIp(string? ip) => Write(Read() with { SimulatorIp = ip });

    /// <summary>
    /// Whether the user has answered the one-time offer to set up ProTee Link. Kept so
    /// someone who chose the GSPro connection isn't asked again at every launch.
    /// </summary>
    public static bool LoadLinkPromptAnswered() => Read().LinkPromptAnswered ?? false;

    public static void SaveLinkPromptAnswered() => Write(Read() with { LinkPromptAnswered = true });

    /// <summary>
    /// A saved FolderWatcher mode comes from v1.3.3 or earlier (the only forwarding
    /// mode then) or from the tray's old Legacy submenu (v1.4.0–v1.5.4). On ProTee
    /// Labs 1.12.9.0+ that mode receives nothing at all, and the tray can no longer
    /// select it, so honouring it would leave the user silently dead. Move them to the
    /// equivalent proxy target instead.
    ///
    /// The mode is now reachable only through the --watch-* flags, which never write
    /// this file, so nothing saved can need this again after the migration runs.
    /// </summary>
    private static EngineMode MigrateFolderWatcher(EngineMode saved) => saved switch
    {
        EngineMode.FolderWatcherDrills => EngineMode.ProxyDrills,
        EngineMode.FolderWatcherInfiniteTees => EngineMode.ProxyInfiniteTees,
        _ => saved,
    };

    private static Stored Read()
    {
        try
        {
            // No file yet: nothing saved, and nothing to migrate either.
            if (!File.Exists(SettingsPath)) return new Stored(null, null, null, null, CurrentSchema);

            using var doc = JsonDocument.Parse(File.ReadAllBytes(SettingsPath));
            var root = doc.RootElement;

            EngineMode? mode =
                root.TryGetProperty("lastMode", out var m)
                && m.ValueKind == JsonValueKind.String
                && Enum.TryParse<EngineMode>(m.GetString(), out var parsed)
                    ? parsed
                    : null;

            bool? checks =
                root.TryGetProperty("checkForUpdates", out var c)
                && c.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? c.GetBoolean()
                    : null;

            string? simulatorIp =
                root.TryGetProperty("simulatorIp", out var ip) && ip.ValueKind == JsonValueKind.String
                    ? ip.GetString()
                    : null;

            bool? linkPrompt =
                root.TryGetProperty("linkPromptAnswered", out var lp)
                && lp.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? lp.GetBoolean()
                    : null;

            int schema = root.TryGetProperty("schema", out var s) && s.ValueKind == JsonValueKind.Number
                ? s.GetInt32()
                : 1;

            return new Stored(mode, checks, simulatorIp, linkPrompt, schema);
        }
        catch
        {
            // Locked or malformed — treat as no saved preferences.
        }
        return new Stored(null, null, null, null, CurrentSchema);
    }

    private static void Write(Stored settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(
                new
                {
                    schema = CurrentSchema,
                    lastMode = settings.LastMode?.ToString(),
                    checkForUpdates = settings.UpdateChecks,
                    simulatorIp = settings.SimulatorIp,
                    linkPromptAnswered = settings.LinkPromptAnswered,
                },
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    // Keep unset preferences out of the file rather than writing nulls,
                    // so an absent key keeps meaning "use the default".
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                });

            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Best-effort: writes that fail (e.g. permission denied) shouldn't
            // crash the app — the user just won't get sticky behavior.
        }
    }
}

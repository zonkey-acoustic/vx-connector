using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VxProxy;

/// <summary>
/// Read/write helpers for the target sim config files we touch.
/// </summary>
public static class SimConfig
{
    public static readonly string InfiniteTeesIniPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InfiniteTees", "Saved", "Config", "Windows", "GameUserSettings.ini");

    public const string DrillsJsonPath =
        @"C:\Program Files\DrillsGolfSimulator\Drills\DrillsConnect\settings.json";

    /// <summary>
    /// Best available "is Infinite Tees on this machine" signal. It registers no
    /// uninstall entry, so we go by its per-user data folder — which the game creates
    /// on first run, not at install. A freshly installed, never-launched copy
    /// therefore reads as absent.
    /// </summary>
    public static bool IsInfiniteTeesInstalled() => Directory.Exists(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InfiniteTees"));

    /// <summary>
    /// Parse a user-entered simulator address. Blank and loopback both mean "this PC" and
    /// yield null. Returns false for anything that isn't a full dotted IPv4 address;
    /// IPAddress.TryParse alone would accept "5" as 0.0.0.5.
    /// </summary>
    public static bool TryParseSimulatorIp(string? text, out string? ip)
    {
        ip = null;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return true;

        if (text.Split('.').Length != 4
            || !IPAddress.TryParse(text, out var address)
            || address.AddressFamily != AddressFamily.InterNetwork
            || address.Equals(IPAddress.Any)
            || address.Equals(IPAddress.Broadcast))
            return false;

        if (!IPAddress.IsLoopback(address)) ip = address.ToString();
        return true;
    }

    private static readonly Regex PortRegex = new(@"Port=(\d+)", RegexOptions.Compiled);

    /// <summary>Returns the port Infinite Tees is configured to listen on, or null if not found.</summary>
    public static int? GetInfiniteTeesPort()
    {
        if (!File.Exists(InfiniteTeesIniPath)) return null;
        var content = File.ReadAllText(InfiniteTeesIniPath);
        var match = PortRegex.Match(content);
        return match.Success && int.TryParse(match.Groups[1].Value, out var p) ? p : null;
    }

    /// <summary>Returns the port Drills is configured for, or null if not found / unreadable.</summary>
    public static int? GetDrillsPort()
    {
        if (!File.Exists(DrillsJsonPath)) return null;
        try
        {
            var options = new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            };
            using var doc = JsonDocument.Parse(File.ReadAllBytes(DrillsJsonPath), options);
            if (doc.RootElement.TryGetProperty("openConnect", out var oc)
                && oc.TryGetProperty("port", out var port)
                && port.ValueKind == JsonValueKind.Number)
            {
                return port.GetInt32();
            }
        }
        catch
        {
            // Treat malformed config as not configured.
        }
        return null;
    }

    /// <summary>
    /// Detects every sim configured for port 921 (may return a combined flags value).
    ///
    /// Only used for Direct mode's status text. Direct mode assumed ProTee Labs could
    /// reach the sim itself on :921 — a lane removed in PTL 1.12.9.0 — so this is
    /// vestigial on current ProTee Labs builds.
    /// </summary>
    public static SimTarget DetectDirectTarget()
    {
        var result = SimTarget.None;
        if (GetDrillsPort() == 921) result |= SimTarget.Drills;
        if (GetInfiniteTeesPort() == 921) result |= SimTarget.InfiniteTees;
        return result;
    }
}

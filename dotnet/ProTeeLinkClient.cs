using System.Runtime.InteropServices;
using System.Text.Json;

namespace VxProxy;

/// <summary>
/// Receives shots through ProTee Link, the connector ProTee opened to third parties with
/// its Open SDK (December 2026). Runs alongside <see cref="OpenConnectListener"/>; whichever
/// game the user picks in ProTee Labs is the one that connects.
///
/// Raises the same events as the listener, in the same message format, so ProxyEngine
/// doesn't care which route a shot took.
/// </summary>
internal sealed class ProTeeLinkClient : IDisposable
{
    private const string Identifier = "VX Connector";

    /// <summary>
    /// ProTee Labs reports "not ready" ~250ms after a shot, which with slow club data lands
    /// between the ball and club halves and would make SplitShotMerger release the ball on
    /// its own. The shot message already says not-ready, so one this close to it is dropped.
    /// </summary>
    private static readonly TimeSpan NotReadyAfterShot = TimeSpan.FromSeconds(1);

    // The DLL's state is process-wide and its callbacks can't be unloaded, so they're static
    // and route to whichever client is current. Connect and Disconnect block, so they run
    // on a queue, which also keeps a quick Stop/Start in order.
    private static readonly ProTeeLinkSdk.MessageCallback MessageCb = (p, n) => Dispatch(c => c.OnMessage(Text(p, n)));
    private static readonly ProTeeLinkSdk.MessageCallback StatusCb = (p, n) => Dispatch(c => c.OnStatus(Text(p, n)));
    private static readonly ProTeeLinkSdk.BallCallback BallCb = b => Dispatch(c => c.OnBall(b));
    private static readonly ProTeeLinkSdk.ClubCallback ClubCb = d => Dispatch(c => c.OnClub(d));
    private static readonly object QueueGate = new();
    private static Task _queue = Task.CompletedTask;
    private static volatile ProTeeLinkClient? _current;

    // The SDK gives up for good once ProTee Labs disconnects or validation fails, so
    // reconnecting is our job. Every attempt contacts ProTee's server, hence the slow retry
    // after a failure; an ordinary disconnect is retried quickly because ProTee Labs may
    // already be waiting for us again.
    private static readonly TimeSpan RetryAfterDisconnect = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(30);

    private volatile bool _disposed;
    private volatile string? _lastStatus;
    private int _retryPending;
    private bool? _readyBeforeConnect;
    private int _lastShot;
    private long _lastShotTicks = long.MinValue / 2;
    private LinkClub _club;
    private LinkHandedness _handedness;

    public bool IsConnected { get; private set; }

    public event Action<string>? MessageReceived;
    public event Action<bool>? UpstreamConnectionChanged;
    public event Action<string>? Log;

    public void Start() => Enqueue(() =>
    {
        if (_disposed) return;
        try
        {
            ProTeeLinkSdk.EnsureLoaded(MessageCb, StatusCb, BallCb, ClubCb);
            _current = this;
            Connect();
        }
        catch (Exception ex)
        {
            Log?.Invoke($"ProTee Link is unavailable: {ex.Message} The GSPro connection still works.");
        }
    });

    // Runs on the queue.
    private void Connect()
    {
        if (ProTeeLinkSdk.Connect(Identifier)) return;
        Log?.Invoke("ProTee Link could not start; retrying. The GSPro connection still works.");
        ScheduleRetry(RetryAfterFailure, force: true);
    }

    /// <summary>
    /// Reconnect after a delay, one retry at a time. The status is checked again when the
    /// delay ends, so a late "disconnected" from an old session can't undo a new one.
    /// </summary>
    private void ScheduleRetry(TimeSpan delay, bool force = false)
    {
        if (Interlocked.Exchange(ref _retryPending, 1) == 1) return;
        _ = Task.Delay(delay).ContinueWith(_ => Enqueue(() =>
        {
            Interlocked.Exchange(ref _retryPending, 0);
            if (_disposed || !(force || HasEnded(_lastStatus))) return;
            ProTeeLinkSdk.Disconnect();
            Connect();
        }), TaskScheduler.Default);
    }

    private static bool HasEnded(string? status) =>
        status is not null && (status == "DISCONNECTED" || status.Contains("FAILED"));

    /// <summary>Tell ProTee Labs a shot reached the sim.</summary>
    public void ReportShotReceived() => UpdateGame(LinkSimStatus.ShotReceived);

    /// <summary>
    /// Pass on the club and handedness from a sim's Code 201, which is also its "ready for
    /// the next shot" moment.
    /// </summary>
    public void ReportPlayerInfo(string? club, string? handed)
    {
        if (!Enum.TryParse<LinkClub>(club, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed)) return;
        _club = parsed;
        _handedness = handed?.ToUpperInvariant() switch
        {
            "RH" => LinkHandedness.Right,
            "LH" => LinkHandedness.Left,
            _ => LinkHandedness.None,
        };
        UpdateGame(LinkSimStatus.ReadyForShot);
    }

    // The SDK can't report status without a club. Until the sim has told us one, stay quiet
    // rather than risk clearing the club selected in ProTee Labs; shots arrive regardless.
    private void UpdateGame(LinkSimStatus status)
    {
        if (!IsConnected || _club == LinkClub.None) return;
        var (club, handedness) = (_club, _handedness);
        Enqueue(() =>
        {
            if (!_disposed && IsConnected) ProTeeLinkSdk.UpdateGameData(status, club, handedness);
        });
    }

    private void OnStatus(string status)
    {
        if (status == _lastStatus) return;
        _lastStatus = status;

        var connected = status is "CONNECTED" or "READY FOR SHOT" or "NOT READY";
        if (!connected || !IsConnected) Log?.Invoke($"ProTee Link: {status.ToLowerInvariant()}.");
        SetConnected(connected);

        if (HasEnded(status))
            ScheduleRetry(status == "DISCONNECTED" ? RetryAfterDisconnect : RetryAfterFailure);
    }

    private void OnMessage(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("launchMonitorIsReadyForShot", out var r)) return;
        var ready = r.ValueKind == JsonValueKind.True;

        if (!ready && Environment.TickCount64 - _lastShotTicks < NotReadyAfterShot.TotalMilliseconds) return;

        // On connect, PTL's ready message can beat the SDK's own status by a millisecond.
        // Relaying it then would drop it, since the sim link isn't open yet.
        if (!IsConnected) { _readyBeforeConnect = ready; return; }
        MessageReceived?.Invoke(LinkConverter.Status(_lastShot, ready));
    }

    private void OnBall(LinkBallData ball)
    {
        _lastShot = ball.ShotNumber;
        _lastShotTicks = Environment.TickCount64;
        MessageReceived?.Invoke(LinkConverter.Ball(ball));
    }

    private void OnClub(LinkClubData club) => MessageReceived?.Invoke(LinkConverter.Club(club));

    private void SetConnected(bool connected)
    {
        if (IsConnected == connected) return;
        IsConnected = connected;
        UpstreamConnectionChanged?.Invoke(connected);

        if (connected && _readyBeforeConnect is { } ready)
            MessageReceived?.Invoke(LinkConverter.Status(_lastShot, ready));
        _readyBeforeConnect = null;
    }

    // An exception escaping into native code would take the process down.
    private static void Dispatch(Action<ProTeeLinkClient> handle)
    {
        var client = _current;
        if (client is null || client._disposed) return;
        try { handle(client); }
        catch (Exception ex) { client.Log?.Invoke($"ProTee Link error: {ex.Message}"); }
    }

    private static string Text(IntPtr data, int length) =>
        data == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(data, length).TrimEnd('\0');

    private static void Enqueue(Action action)
    {
        lock (QueueGate)
            _queue = _queue.ContinueWith(_ =>
            {
                try { action(); } catch { /* a DLL call failing must not stop later ones */ }
            }, TaskScheduler.Default);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        IsConnected = false;
        Enqueue(() =>
        {
            if (_current != this) return;
            _current = null;
            ProTeeLinkSdk.Disconnect();
        });
    }
}

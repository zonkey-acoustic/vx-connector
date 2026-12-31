using System.Runtime.InteropServices;
using System.Text.Json;

namespace VxProxy;

/// <summary>Ball data as ProTee's Open SDK hands it over. Layout is the SDK's; don't reorder.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkBallData
{
    public int ShotNumber;
    public double BallSpeed;        // m/s
    public double LaunchDirection;  // degrees, positive right
    public double LaunchAngle;      // degrees
    public double TotalSpin;        // rpm
    public double SpinAxis;         // degrees, positive right
    public double BackSpin;         // rpm
    public double SideSpin;         // rpm
}

/// <summary>Club data as ProTee's Open SDK hands it over. Layout is the SDK's; don't reorder.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkClubData
{
    public int ShotNumber;
    public double ClubSpeed;             // m/s
    public double FaceAngle;             // degrees, positive right (see LinkConverter)
    public double SwingPath;             // degrees, positive right (see LinkConverter)
    public double AttackAngle;           // degrees
    public double DynamicLoft;           // degrees
    public double Lie;                   // degrees
    public double HorizontalImpactPoint; // metres from the sweet spot
    public double VerticalImpactPoint;   // metres from the sweet spot
}

/// <summary>
/// Turns ProTee Link data into the OpenConnect messages ProTee Labs sends on :12321, so
/// everything downstream (SplitShotMerger, the relay) treats both routes alike. Ball and
/// club data stay separate messages here because the SDK delivers them separately; the
/// merger joins them.
///
/// Face and path signs are passed straight through. The SDK reference says positive means
/// left, but its data says otherwise: a live shot with face -1.7 and path +5.3 launched at
/// -0.1 and curved left (spin axis -10.8), which only works if positive means right, as in
/// OpenConnect (2026-12-30).
/// </summary>
internal static class LinkConverter
{
    private const double MphPerMetrePerSecond = 2.2369362920544;

    // PTL 1.12.26.0 sends face impact in millimetres on :12321: a live wedge read -21.2
    // horizontal, which no other unit makes a possible strike.
    private const double MillimetresPerMetre = 1000;

    public static string Ball(in LinkBallData b) => Message(b.ShotNumber, new
    {
        Speed = b.BallSpeed * MphPerMetrePerSecond,
        b.SpinAxis,
        b.TotalSpin,
        b.BackSpin,
        b.SideSpin,
        HLA = b.LaunchDirection,
        VLA = b.LaunchAngle,
        CarryDistance = 0.0,
    }, null, ready: false);

    /// <summary>ClosureRate is left out: the SDK doesn't provide it, and 0 would read as a measurement.</summary>
    public static string Club(in LinkClubData c) => Message(c.ShotNumber, null, new
    {
        Speed = c.ClubSpeed * MphPerMetrePerSecond,
        AngleOfAttack = c.AttackAngle,
        FaceToTarget = c.FaceAngle,
        c.Lie,
        Loft = c.DynamicLoft,
        Path = c.SwingPath,
        SpeedAtImpact = c.ClubSpeed * MphPerMetrePerSecond,
        VerticalFaceImpact = c.VerticalImpactPoint * MillimetresPerMetre,
        HorizontalFaceImpact = c.HorizontalImpactPoint * MillimetresPerMetre,
    }, ready: false);

    public static string Status(int shotNumber, bool ready) => Message(shotNumber, null, null, ready);

    private static string Message(int shotNumber, object? ball, object? club, bool ready) =>
        JsonSerializer.Serialize(new
        {
            DeviceID = "ProTee Labs",
            Units = "Yards",
            ShotNumber = shotNumber,
            APIversion = "1",
            ClubIndex = 0,
            BallData = ball,
            ClubData = club,
            ShotDataOptions = new
            {
                ContainsBallData = ball is not null,
                ContainsClubData = club is not null,
                LaunchMonitorIsReady = ready,
                LaunchMonitorBallDetected = ready,
                IsHeartBeat = false,
            },
        });
}

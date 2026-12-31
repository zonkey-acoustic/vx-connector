using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace VxProxy;

/// <summary>
/// Bindings to ProTeeConnector.dll, the native half of ProTee's Open SDK.
///
/// The DLL isn't shipped with VX Connector: the SDK carries no licence that says apps may
/// redistribute it. The user downloads the SDK from ProTee and imports it from the tray,
/// which is also what opts them in to the DLL contacting ProTee's server on each connect.
///
/// It lives in %LOCALAPPDATA%\VxConnector\sdk rather than beside the exe so it survives
/// self-updates and serves the portable and installed copies alike.
/// </summary>
internal static class ProTeeLinkSdk
{
    public const string DllName = "ProTeeConnector.dll";

    /// <summary>ProTee's article with the SDK download and the terms for using it.</summary>
    public const string TermsUrl =
        "https://csc.protee-united.com/hc/en-us/articles/32807169914652-ProTee-VX-Open-SDK-Third-Party-Software-Integration-and-Support-Policy";

    public static readonly string DllPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VxConnector", "sdk", DllName);

    public static bool IsInstalled => File.Exists(DllPath);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void MessageCallback(IntPtr data, int length);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void BallCallback(LinkBallData data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void ClubCallback(LinkClubData data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ConnectFn([MarshalAs(UnmanagedType.LPUTF8Str)] string identifier);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DisconnectFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RegisterMessageFn(MessageCallback callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RegisterBallFn(BallCallback callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RegisterClubFn(ClubCallback callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void UpdateGameDataFn(int status, int club, int handedness,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string playerName,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string playerEmail);

    private static ConnectFn? _connect;
    private static DisconnectFn? _disconnect;
    private static UpdateGameDataFn? _updateGameData;

    /// <summary>
    /// Load the DLL and register the callbacks, once per process: it's a NativeAOT library,
    /// which can't be unloaded. The caller must keep the delegates alive for good.
    /// Throws if the DLL is missing, unloadable or lacks an expected export.
    /// </summary>
    public static void EnsureLoaded(
        MessageCallback onMessage, MessageCallback onStatus, BallCallback onBall, ClubCallback onClub)
    {
        if (_connect is not null) return;

        var lib = NativeLibrary.Load(DllPath);
        T Get<T>(string name) => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(lib, name));

        var connect = Get<ConnectFn>("Connect");
        _disconnect = Get<DisconnectFn>("Disconnect");
        _updateGameData = Get<UpdateGameDataFn>("UpdateGameData");
        var registerMessage = Get<RegisterMessageFn>("RegisterMessageCallback");
        var registerStatus = Get<RegisterMessageFn>("RegisterStatusUpdateCallback");
        var registerBall = Get<RegisterBallFn>("RegisterBallDataCallback");
        var registerClub = Get<RegisterClubFn>("RegisterClubDataCallback");

        registerMessage(onMessage);
        registerStatus(onStatus);
        registerBall(onBall);
        registerClub(onClub);
        _connect = connect;   // last: marks loading as complete
    }

    /// <summary>Starts connecting. True if the attempt started, not if it succeeded.</summary>
    public static bool Connect(string identifier) => _connect!(identifier) == 0;

    public static void Disconnect() => _disconnect?.Invoke();

    public static void UpdateGameData(LinkSimStatus status, LinkClub club, LinkHandedness handedness) =>
        _updateGameData?.Invoke((int)status, (int)club, (int)handedness, "", "");

    /// <summary>
    /// Copy the DLL out of the SDK zip ProTee publishes, or from the DLL itself.
    /// A copy already loaded by this process can be renamed but not overwritten, so it's
    /// moved aside; the new one is used from the next launch.
    /// </summary>
    public static void Import(string sourcePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DllPath)!);
        var staged = DllPath + ".new";

        if (Path.GetExtension(sourcePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var zip = ZipFile.OpenRead(sourcePath);
            var entry = zip.Entries.FirstOrDefault(e => e.Name.Equals(DllName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"{Path.GetFileName(sourcePath)} doesn't contain {DllName}.");
            entry.ExtractToFile(staged, overwrite: true);
        }
        else
        {
            File.Copy(sourcePath, staged, overwrite: true);
        }

        if (File.Exists(DllPath)) File.Move(DllPath, DllPath + ".old", overwrite: true);
        File.Move(staged, DllPath);
    }
}

internal enum LinkSimStatus { NotReady, ReadyForShot, ShotReceived }

internal enum LinkHandedness { None, Right, Left }

/// <summary>The SDK's club list. Names match the codes sims send in a Code 201.</summary>
internal enum LinkClub
{
    None, PT, I2, I3, I4, I5, I6, I7, I8, I9, PW, LW, GW, SW,
    H2, H3, H4, H5, H6, H7, H8, H9,
    W2, W3, W4, W5, W6, W7, W8, W9, DR,
}

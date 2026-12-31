# VX Connector

An unofficial Windows tray app that sends shots from a ProTee VX launch monitor to Infinite Tees or any OpenAPI-compatible sim. GSPro and a GSPro licence are not required.

## Supported Sims

| Sim | VX Connector mode | Port | Tested |
|-----|-------------------|------|--------|
| Infinite Tees | Infinite Tees | 999 | ✅ |
| ShotForge | OpenAPI Compatible | 921 | ✅ |
| The Fitting Bay | OpenAPI Compatible | 921 | ✅ |
| Drills | OpenAPI Compatible | 921 | ✅ |
| Muni Golf | OpenAPI Compatible | 921 | ✅ |
| manydivots | OpenAPI Compatible | 921 | ✅ |

Any other sim that accepts GSPro OpenAPI (OpenConnect) shots on port 921 should work in OpenAPI Compatible mode. If you've tried one that isn't listed, please open an issue and say whether it worked.

## Requirements

- Windows 10/11 (x64)
- ProTee Labs with a ProTee VX. ProTee Link needs ProTee Labs beta 1.12.24 or later (tested on 1.12.26)
- A sim from the [table above](#supported-sims)

## Install

Download from the [latest release](https://github.com/zonkey-acoustic/vx-connector/releases/latest):

- **`VxConnectorSetup.exe`** (recommended): installs for your user only, so there's no admin prompt. It adds a Start Menu shortcut and an uninstall entry.
- **`vx-connector.exe`**: the portable version of the same app. Run it from wherever you like.

**Windows SmartScreen will warn you on first run** because the binaries aren't code-signed. Choose **More info → Run anyway**. Each release includes `.sha256` files if you want to check your download with `Get-FileHash <file> -Algorithm SHA256`.

Some antivirus products flag VX Connector because it creates a copy of itself named `GSPconnect.exe`. The [GSPro connection](#using-the-gspro-connection-instead) needs it: ProTee Labs only opens that connection when a process with that name is running. If your antivirus blocks it, allowlist the install folder.

## Quick Start

**ProTee Link** is the recommended way to connect. It's ProTee's own connection for third-party apps. If you can't use it, use the [GSPro connection](#using-the-gspro-connection-instead).

### 1. Set up ProTee Link (once)

1. Download the ProTee VX Open SDK from [ProTee's support site](https://csc.protee-united.com/hc/en-us/articles/32807169914652-ProTee-VX-Open-SDK-Third-Party-Software-Integration-and-Support-Policy). VX Connector doesn't include it.
2. Launch VX Connector. The first time, it offers to set up ProTee Link: click **Select SDK file…** and choose the zip.

If you chose **Use GSPro instead**, you can still set it up later: right-click the tray icon and choose **Set Up ProTee Link…**

### 2. Connect and play

1. **Launch VX Connector.** The tray icon turns purple.
2. **Launch your sim.** Infinite Tees only accepts connections once you're **in a round or on the practice range**. You don't need to do anything else: VX Connector keeps retrying in the background.
3. **Launch ProTee Labs**, go to **Game Options → Game: ProTee Link**, and click **Connect**. Click it again if you restart VX Connector.

When both ProTee Labs and your sim are connected, the tray icon turns **green** and you're ready to hit.

Your sim shows "not connected" until ProTee Labs connects too. That's on purpose: it stops the sim from showing **READY** when no shot could actually reach it.

### About ProTee Link

- It needs an internet connection. ProTee's SDK contacts ProTee's server (`proteelabs.online`) when it connects.
- If ProTee Labs keeps switching back to GSPro, turn off auto-connect for GSPro in its Game Options.
- It doesn't provide closure rate. The GSPro connection does.
- It's in beta, and ProTee can change or withdraw it at any time.
- ProTee doesn't support or endorse VX Connector or this connection. Please report problems [here](https://github.com/zonkey-acoustic/vx-connector/issues) rather than to ProTee.
- By using it, you accept [ProTee's terms](https://csc.protee-united.com/hc/en-us/articles/32807169914652-ProTee-VX-Open-SDK-Third-Party-Software-Integration-and-Support-Policy).

### Using the GSPro connection instead

Use this if your ProTee Labs is older than beta 1.12.24, you have no internet connection, or ProTee Link isn't working. There's nothing to set up, and you don't need GSPro.

Follow the [same steps](#2-connect-and-play), but choose **Game Options → Game: GSPro** in ProTee Labs. It warns that *"connecting through the OpenAPI connector is no longer supported"*. Dismiss the warning. Shots still come through.

VX Connector always listens for both, so you can switch between them in ProTee Labs at any time.

### Choosing your sim

On first launch VX Connector picks **Infinite Tees** if it's installed and **OpenAPI Compatible** if not. To change it, right-click the tray icon:

- **Switch to Infinite Tees** sends shots to port 999.
- **Switch to OpenAPI Compatible** sends shots to port 921, for Drills, ShotForge, The Fitting Bay, Muni Golf, manydivots and other OpenAPI-compatible sims. If you've changed Drills's port, VX Connector reads it from Drills's settings. Other sims need to listen on 921.

VX Connector remembers your choice. You can also pick on the command line with `--proxy-itees` or `--proxy-open-api`.

### Simulator on another PC

If your sim runs on a different PC from ProTee Labs, right-click the tray icon, choose **Simulator IP…** and enter that PC's IPv4 address. Leave it blank to go back to this PC. VX Connector remembers the setting.

- VX Connector still runs on the same PC as ProTee Labs.
- The sim must accept connections from the network, and the firewall on its PC must allow the port (999 for Infinite Tees, 921 for OpenAPI Compatible).
- VX Connector can't read a custom port from the other PC, so the sim must use the default one.

## Tray Icon

| Color  | Meaning |
|--------|---------|
| Green  | ProTee Labs **and** your sim are connected |
| Purple | Running, waiting for one side. Hover over the icon to see which |
| Red    | Stopped |

Double-click the icon to open the log window. Right-click it for:

- **Show Log**
- **Switch to …**: change your sim (see above)
- **Simulator IP…**: send shots to a sim on another PC
- **Set Up ProTee Link…**: import ProTee's SDK (see [Quick Start](#1-set-up-protee-link-once)). Once it's set up, this becomes **Update ProTee Link SDK…**
- **Start with Windows**: launch at login. Turn it off here or in Task Manager's Startup apps
- **Check for Updates…** / **Automatically Check for Updates**
- **Quit**

The version number is shown at the top of the menu and on the first line of the log. Please include it when you report a problem.

## Updating

VX Connector checks GitHub for new releases when it starts and every six hours after that. When an update is available, an **Update to v…** item appears at the top of the tray menu. Click it and VX Connector downloads the update, checks its SHA-256 hash, and restarts with the same sim selected. Forwarding stops for a few seconds while it restarts, so don't update mid-shot.

It never updates without your click. The update check is the only internet traffic VX Connector itself sends, and you can turn it off from the tray menu. If you set up [ProTee Link](#about-protee-link), ProTee's SDK also contacts ProTee's server.

## Uninstalling

- **Installer:** go to **Settings → Apps → VX Connector → Uninstall**.
- **Portable:** untick **Start with Windows**, quit, then delete the exe and the `GSPconnect.exe` beside it.

Your settings are kept in `%APPDATA%\VxConnector`. Delete that folder as well if you want to remove everything. If you used the portable version with ProTee Link, also delete `%LOCALAPPDATA%\VxConnector`, which holds ProTee's SDK.

## Note

This is an unofficial, community-built integration. It is provided as-is and isn't supported by ProTee, GSPro, or the sim makers.

## License

MIT

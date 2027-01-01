# VolFix

[简体中文](readme/README.zh-CN.md) · [Latest release](https://github.com/954-Ivory/VolFix/releases/latest) · [How it works](readme/architecture.md) · [Build from source](#build-from-source)

VolFix is a Windows x64 tray app for Bluetooth speakers and headphones that stop responding to the volume slider after you pause playback. The slider might jump back to its old position, or it might move while the sound stays just as loud.

## Quick start

<img align="right" src="readme/images/tray-menu.svg" width="30%" alt="VolFix tray menu showing an active Bluetooth speaker">

1. Download `VolFix-<version>-win-x64-portable.zip` under **Assets** on the [latest release page](https://github.com/954-Ivory/VolFix/releases/latest). Extract it and run `VolFix.exe`. The portable build includes the .NET 10 Desktop Runtime.
2. Set your Bluetooth speaker or headphones as the default output in Windows.
3. Click the purple waveform in the system tray and turn on **Enable VolFix** if it is off. Choose **Activate current device**. You can select several paired devices under **Devices**. VolFix activates automatically when a selected device becomes the default output.
4. Play a video, pause it, then lower the Windows volume. Check whether the slider stays put and a familiar notification sounds quieter.

For **v0.1.0**, see the [menu and instructions for that release](https://github.com/954-Ivory/VolFix/blob/v0.1.0/README.md).

**Start with Windows** runs VolFix at sign-in. It is off by default. Under **Language**, choose **English**, **简体中文** or **Use system language**. Changes take effect immediately. VolFix falls back to English for unsupported languages.

<br clear="right">

## Tray controls

| Action | Effect |
| --- | --- |
| **Activate** | Check a device under **Devices**, or choose **Activate current device** for the default output. |
| **Deactivate** | Uncheck that device. VolFix remembers the other selections. |
| **Reactivate** | Restart the session on the current output while keeping it selected. |
| **Enable VolFix** | Turn off to pause all devices. Turn on to resume with your previous selections. VolFix remembers this setting when it restarts. |

Hover over a device to see its full name and what a click will do.

## Tray status

| Indicator | What it means |
| --- | --- |
| 🟢 Active | The silent loop is playing and Windows has selected VolFix as the current media session. |
| 🟡 Media playing, Resuming or Waiting for control | Another player has priority or VolFix is waiting to regain control. |
| 🔴 Inactive | The current output is unchecked. Choose **Activate current device**. |
| 🔴 Paused | Turn on **Enable VolFix** to resume with your previous selections. |
| 🔴 Waiting for Bluetooth audio, Starting or Retrying after error | Hover over the icon for the status. Check that your Bluetooth device is connected and set as the default output. |

VolFix keeps a silent audio loop running and hides its media card while another player is active. By default, it requests the card again 500 ms after playback pauses. Increase **Media card delay** if the card appears between tracks. Windows may route media keys to VolFix when the card returns.

### If the volume still feels stuck

If the dot is green but the volume still sounds the same, choose **Reactivate** and try the notification again. If the dot is yellow, pause other players and wait for **Active**.

We tested media control handoff and recovery on Windows 11 with a Tmall Genie X5. Results can vary by device, driver and firmware. Switching quickly between the slider and speaker buttons can look like a rollback. VolFix only corrects volume downward.

When you [report a bug](https://github.com/954-Ivory/VolFix/issues/new?template=bug_report.yml), include your Windows version, device model, tray status and what you heard before and after pausing. **Diagnostic logs** opens the local log. VolFix writes its messages in English. Remove personal device names, identifiers and file paths before sharing excerpts.

## Build from source

Use Windows and the .NET 10 SDK. Open [VolFix.slnx](VolFix/VolFix.slnx) in Visual Studio 2026 or run these commands from the repository root.

```powershell
dotnet build VolFix/VolFix.slnx -c Release
dotnet test VolFix/tests/VolFix.Tests/VolFix.Tests.csproj -c Release --no-build
dotnet run --project VolFix/src/VolFix/VolFix.csproj -c Release --no-build
```

VolFix runs one instance per desktop session. Exit an existing copy with **Exit** before testing another build.

See [Build and release](readme/architecture.md#build-and-release) for the CI workflow and portable package contents.

## License

VolFix is distributed under the [MIT License](LICENSE). Copyright © 2027 [954-Ivory](https://github.com/954-Ivory).

See [Third-party notices](licenses/ThirdPartyNotices.txt) for bundled dependencies.

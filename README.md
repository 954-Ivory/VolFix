# VolFix

[简体中文](readme/README.zh-CN.md) · [Latest release](https://github.com/954-Ivory/VolFix/releases/latest) · [How it works](readme/architecture.md) · [Build from source](#build-from-source)

VolFix is a Windows x64 tray app for Bluetooth speakers and headphones that stop responding to the volume slider after you pause playback. The slider might jump back to its old position, or it might move while the sound stays just as loud.

## Quick start

<img align="right" src="readme/images/tray-menu.png" width="30%" alt="VolFix tray menu showing active repair for a Bluetooth speaker">

1. Download `VolFix-<version>-win-x64-portable.zip` under **Assets** on the [latest release page](https://github.com/954-Ivory/VolFix/releases/latest). Extract it and run `VolFix.exe`. The portable build includes the .NET runtime. If the release list is empty, you can [build from source](#build-from-source).
2. Set your Bluetooth speaker or headphones as the default output in Windows.
3. Click the purple waveform in the system tray and select **Repair current device**. To enable other paired devices, check them under **Devices**. VolFix only works on the selected device while it is the default output.
4. Play a video, pause it, then lower the Windows volume. Check whether the slider stays put and a familiar notification sounds quieter.

**Start with Windows** runs VolFix at sign-in. It is off by default. Under **Language**, choose **English**, **简体中文** or **Use system language**. Changes take effect immediately. VolFix falls back to English for unsupported languages.

<br clear="right">

## Tray status

| Indicator | What it means |
| --- | --- |
| 🟢 Active | The silent loop is playing and Windows has selected VolFix as the current media session. |
| 🟡 Media playing, Resuming or Waiting for control | Another player has priority or VolFix is waiting to regain control. |
| 🔴 Repair off, Paused or another inactive state | Hover over the icon for the reason. Check your default output, device selection and pause state. |

VolFix keeps a silent audio loop running and hides its media card while another player is active. By default, it requests the card again 500 ms after playback pauses. Increase **Media card delay** if the card appears between tracks. Windows may route media keys to VolFix when the card returns.

### If the volume still feels stuck

The green dot confirms the Windows session. Listen to the speaker to check the actual volume. Choose **Reactivate** to reconnect VolFix to the current output, or **Pause repair** to compare how the speaker responds with repair paused.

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

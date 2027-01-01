# How VolFix works

[简体中文](architecture.zh-CN.md) · [User guide](../README.md) · [Build and release](#build-and-release)

## From device selection to volume changes

```mermaid
flowchart LR
    Tray["Tray menu"] -->|Settings| Model["TrayModel"]
    Model -->|Preferences| Engine["AudioEngine"]
    Engine -->|Status snapshot| Model
    Engine --> Catalog["DeviceCatalog"]
    Catalog --> Inventory["BluetoothInventory"]
    Engine --> Session["RepairSession"]
    Session --> Player["SilentPlayer"]
    Session --> Policy["RepairPolicy"]
    Session -->|Recheck and write| Endpoint["Default output"]
```

- [TrayModel](../VolFix/src/VolFix/ViewModels/TrayModel.cs) receives status snapshots on the WPF UI thread and updates the menu, tooltip and tray indicator. [LocalData](../VolFix/src/VolFix/Storage/LocalData.cs) saves the user's preferences.
- [AudioEngine](../VolFix/src/VolFix/Audio/AudioEngine.cs) owns the audio objects on a background thread. It refreshes the device list when the menu opens, the default output changes or Windows reports device changes. It also scans every 15 seconds.
- [DeviceCatalog](../VolFix/src/VolFix/Audio/DeviceCatalog.cs) matches Windows pairing records from [BluetoothInventory](../VolFix/src/VolFix/Audio/BluetoothInventory.cs) to stereo or LE Audio outputs by container ID or Bluetooth address. It prefers the default output, then a connected one, and skips hands-free-only devices.
- [RepairSession](../VolFix/src/VolFix/Audio/RepairSession.cs) binds to the default multimedia output when it is connected and checked under **Devices**. Switching outputs, turning off **Enable VolFix** or choosing **Reactivate** releases the player and volume listener. Each session starts with a fresh policy.

## Media sessions

[SilentPlayer](../VolFix/src/VolFix/Audio/SilentPlayer.cs) uses Windows `MediaPlayer` to loop two seconds of zero-valued PCM samples. When another session is playing or changing tracks, VolFix disables Stop, the only enabled control on its media card, and cancels pending volume writes. The silent loop runs independently of the card.

By default, VolFix waits 500 ms after the other player pauses before requesting its card again. The tray shows **Active** in green when Windows selects VolFix and both the system session and the local player report playback. Windows routes media keys. A longer delay can reduce card changes between tracks.

### Activation and pause

**Activate** and **Deactivate** change the selection for one device. **Inactive** means the current output is unchecked. A checked device can be offline or waiting to become the default output. **Reactivate** recreates the current session and clears its pending volume changes. The **Enable VolFix** switch stores its state in `Enabled`. Turning it off sets the global status to **Paused** and preserves the device list. Turning it on reevaluates the current output. **Start with Windows** controls sign-in independently.

## Volume rollback

[RepairPolicy](../VolFix/src/VolFix.Core/RepairPolicy.cs) receives monotonic timestamps, volume percentages, mute state and event context IDs. The [unit tests](../VolFix/tests/VolFix.Tests/RepairTests.cs) replay events with generated context IDs.

1. The volume callback ignores the session's own writes and queues other events. Changes with a nonempty context ID and two-point steps with an empty ID can set a target.
2. After 300 ms at the target, the policy may resend the same value. For example, after a change from 40% to 10%, it can request 10% again if Windows still shows 10%.
3. If a different nonempty context restores a higher value seen during the last 2.5 seconds of the gesture, the policy waits another 300 ms. For 40% → 10% → 40%, it can correct the volume down to 10% once if it is still higher. A lower reading never triggers an upward correction.
4. The policy can suppress repeated feedback from the same context for up to 15 seconds. Muting, yielding control or switching devices clears that history. Before writing, the session rechecks the default output, media control, mute state, current level and event queue.

Callers supply context IDs. An ID alone cannot distinguish a speaker update from a user action. Alternating between two controls in quick succession can look like a rollback.

## Windows integration and local data

- [NativeMethods.txt](../VolFix/src/VolFix/NativeMethods.txt) lists Windows SDK symbols for shortcut interfaces and device property keys. CsWin32 generates declarations at build time. VolFix reads the actual device properties at runtime.
- [ShellIdentity](../VolFix/src/VolFix/Storage/ShellIdentity.cs) creates a Start menu shortcut for the current user and identifies the media session as `VolFix.Desktop`. Before moving the executable, turn off **Start with Windows**. Enable it again from the new location.
- `%LOCALAPPDATA%\VolFix\` holds `settings.json`, `VolFix.log` and the cached cover image `speaker-1.png`. VolFix saves settings through a temporary file and rotates the log at about 1 MB, keeping one previous copy.
- To uninstall, turn off **Start with Windows**, exit from the tray menu and delete the program and its Start menu shortcut. Delete the local data directory to remove settings and logs as well.

## Interface languages

[UiText](../VolFix/src/VolFix/Resources/UiText.cs) uses .NET `ResourceManager` to load English from [Strings.resx](../VolFix/src/VolFix/Resources/Strings.resx) and Simplified Chinese from [Strings.zh-Hans.resx](../VolFix/src/VolFix/Resources/Strings.zh-Hans.resx). The `Language` setting accepts `system`, `en` or `zh-Hans`. Older configurations follow the Windows display language. Missing translations fall back to English.

Saving a language preference refreshes the menu and tooltip. The audio thread updates the subtitle on the existing `MediaPlaybackItem`. Device names come from Bluetooth pairing records. VolFix logs messages in English. Windows may return error details in the system language.

To add a language, copy the English resource to `Strings.<language-code>.resx`. Translate each entry, preserve its format placeholders, set `LanguageName` to the language's own name and register the code in `UiText.Languages`. CI runs [localization tests](../VolFix/tests/VolFix.Tests/LocalizationTests.cs) to check resource keys, empty values and format arguments.

## Build and release

The [GitHub Actions workflow](../.github/workflows/build.yml) checks formatting, versions and bilingual release notes alongside the .NET 10 builds and tests on Windows Server 2022 and 2025.

After changes land on `main`, [Release Please](https://github.com/googleapis/release-please) maintains a release PR based on commits since the last release. It updates the [version manifest](../.github/release/manifest.json) and [VolFix.csproj](../VolFix/src/VolFix/VolFix.csproj) together. The highest applicable change determines the proposed version.

| Commit | Version change |
| --- | --- |
| `fix(audio): …` | Patch, e.g. `0.1.0 → 0.1.1` |
| `feat(tray): …` | Minor, e.g. `0.1.1 → 0.2.0` |
| `BREAKING CHANGE: …` in the commit footer | Major, e.g. `0.2.0 → 1.0.0` |
| Only documentation, tests or CI changes | No release |

Before merging a change to audio behavior, test it on Windows with a Bluetooth speaker. Check that VolFix yields control during playback, recovers after pausing and releases the previous output when you switch devices. Try the slider, speaker buttons and media keys, and listen for changes in volume.

### Publish a release

1. Review the proposed version and changes in the release PR. Write the English and Simplified Chinese notes for users in `readme/releases/vX.Y.Z.md` following the [first release](releases/v0.1.0.md). Commit this file when ready to merge, as an automatic branch refresh can overwrite manual edits.
2. Run `python .github/release/notes.py` to check both language sections and the project version. Merge the release PR once checks pass. Regular feature PRs only update the proposed release.
3. After checks pass on the merged commit, the workflow creates a tag and draft, verifies the executable version and ZIP checksum, and uploads both assets. The [published release](https://github.com/954-Ivory/VolFix/releases) includes the bilingual notes, download links and guides pinned to the packaged commit.

The portable Windows x64 ZIP contains `VolFix.exe`, [LICENSE](../LICENSE) and [ThirdPartyNotices.txt](../licenses/ThirdPartyNotices.txt). Actions keeps the ZIP and SHA-256 checksum for seven days.

Pushing a `vX.Y.Z` tag matching both the manifest and project version also starts publication. To resume an interrupted upload, open [Actions → VolFix](https://github.com/954-Ivory/VolFix/actions/workflows/build.yml), select **Run workflow** and choose the existing tag. The workflow skips public releases. A manual run on `main` checks for release PRs again.

The repository setting **Allow GitHub Actions to create and approve pull requests** controls automatic PR creation. The workflow opens and updates PRs. Maintainers decide when to merge.

<p align="center">
  <code>♬⋆.˚ ✩°｡⋆⸜ 🎺 ⸝⋆｡°✩ ˚.⋆♬</code>
</p>

<h1 align="center">BetterTrumpet</h1>

<p align="center">
  <a href="https://bettertrumpet.com">
    <img src="https://img.shields.io/badge/website-bettertrumpet.com-trumpet?labelColor=0a0a0a&color=4a9&style=for-the-badge" alt="Website"/>
  </a>
  <a href="https://github.com/xammen/BetterTrumpet/releases/latest">
    <img src="https://img.shields.io/github/v/release/xammen/BetterTrumpet?labelColor=0a0a0a&color=888&style=for-the-badge&label=download" alt="Latest release"/>
  </a>
  <a href="https://www.reddit.com/r/BetterTrumpet/">
    <img src="https://img.shields.io/badge/reddit-r%2FBetterTrumpet-ff4500?labelColor=0a0a0a&style=for-the-badge&logo=reddit&logoColor=ff4500" alt="Reddit"/>
  </a>
</p>

<p align="center">
  <i>Per-app volume control for Windows that actually feels good to use.</i><br/>
  <i>A polished fork of EarTrumpet, with app rules, presets, a media popup, themes and a CLI.</i>
</p>

<p align="center">
  <img src="assets/readme/hero.jpg" alt="The BetterTrumpet volume flyout" width="900"/>
</p>

<p align="center">
  <a href="#install">Install</a> ·
  <a href="#features">Features</a> ·
  <a href="#cli">CLI</a> ·
  <a href="#privacy">Privacy</a> ·
  <a href="#code-signing-policy">Code signing</a> ·
  <a href="#build-from-source">Build</a> ·
  <a href="#community">Community</a>
</p>

---

## Why BetterTrumpet

The Windows volume mixer is two clicks too deep and forgets everything. BetterTrumpet lives in the tray and keeps it simple:

- **Every app, one click away.** Click the tray icon, drag a slider, done.
- **It remembers.** Start Discord at 50%, keep that one game muted, lock an app's volume so it stops creeping up.
- **One click setups.** Save "work", "gaming" or "night" as presets: output device, mic, device and app volumes, all at once.
- **Your media, on hover.** Hover the tray icon to control what's playing.
- **Looks the part.** Fits Windows 10 and 11, with themes if you want something else.

It started as a fork of [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) and keeps what made it great.

## Install

| Method | Command / link |
| --- | --- |
| **Installer or portable zip** | [GitHub Releases](https://github.com/xammen/BetterTrumpet/releases/latest) |
| **Winget** | `winget install --id xmn.BetterTrumpet` |
| **Chocolatey** | `choco install bettertrumpet` |

Requires Windows 10 (1809 or later) or Windows 11. The settings window uses the Microsoft Edge WebView2 runtime, which ships with Windows 11 and up-to-date Windows 10.

> **Windows Defender or SmartScreen complaining?** The builds aren't code-signed yet, so new releases sometimes trip a machine-learning heuristic (a false positive). Each release ships a `release-checksums-X.Y.Z.txt` so you can check the SHA-256 of what you downloaded. Signing is on the way, see the [code signing policy](#code-signing-policy). Once signing is active, Windows release binaries will be signed through this policy.

## Features

### Per-app volume, done right

<p align="center">
  <img src="https://github.com/xammen/BetterTrumpet/releases/download/v3.0.11/3.0.11.gif" alt="BetterTrumpet flyout in action" width="420"/>
</p>

- Every playing app gets its own slider, grouped by output device.
- Send an app to a specific output (game on the headset, music on the speakers).
- Hide the apps and devices you never touch.
- `Ctrl+click` an app to solo it, `Ctrl+Z` / `Ctrl+Y` to undo and redo volume changes, `Ctrl+P` to pin the flyout open.
- Global shortcuts for the flyout, the mixer, volume up/down and switching devices, plus one shortcut per device.

### App rules

Rules follow an app across restarts and reboots:

- **Set at launch:** the app always starts at the volume you chose.
- **Lock:** the volume stays put, whatever the app tries.
- **Keep muted:** muted every time it makes a sound.
- **Folder defaults:** a starting volume for everything installed in a folder (handy for game libraries).
- **Focus-lost:** quietly lower apps when you switch away from them, with a fade.

### QuickTrumpet presets

Save the current setup and bring it back in one click, from a hotkey or from the CLI. A preset can switch your default output and microphone, set device volumes and set app volumes, in any combination. Cycle through your presets with the next/previous shortcuts.

### Media popup

<p align="center">
  <img src="assets/readme/media-popup.png" alt="Media popup" width="300"/>
</p>

Hover the tray icon to see what's playing: play/pause, skip, seek, shuffle, repeat and the app's own volume. Expand it to show the cover art.

### Make it yours

<div align="center">
  <table>
    <tr>
      <td align="center">
        <img src="assets/Windows.png" alt="Windows theme" width="240" />
        <br />
        <sub>Default: follows your Windows accent</sub>
      </td>
      <td align="center">
        <img src="assets/Spotify.png" alt="Spotify theme" width="240" />
        <br />
        <sub>Spotify</sub>
      </td>
      <td align="center">
        <img src="assets/readme/theme-custom.png" alt="Custom colors" width="180" />
        <br />
        <sub>Your own colors</sub>
      </td>
    </tr>
  </table>
</div>

- 12 built-in themes (Discord, Nord, Dracula, Catppuccin, high contrast and more), or pick your own seven colors.
- Window opacity, peak meter styles, and an album-art mode that tints the sliders with the cover of what's playing.
- An eco mode that lowers refresh rates, always or only on battery.

### A tray icon that tells you where the sound goes

<p align="center">
  <img src="assets/readme/tray-icons.gif" alt="Tray icon per output type" width="660"/>
</p>

Optional: the tray icon can show the kind of output you're on (speakers, headphones or a monitor) and animates while something plays. *Coming in the next release.*

### Settings

A modern settings window with search: type "mute" or "startup" and jump straight to the right option. The classic window is still there if you prefer it.

## CLI

BetterTrumpet comes with a `bt` command (the installer can add it to your PATH). It talks to the running app and answers in JSON, so it's easy to script.

```powershell
bt help                          # everything it can do
bt volume discord 40             # set an app's volume
bt toggle-mute spotify
bt set-default "Headphones"      # switch the default output
bt save gaming                   # save the current setup as a preset
bt gaming                        # ...and apply it later
bt preset next                   # cycle through presets
bt doctor                        # quick health check
```

The full reference lives in [docs/CLI.md](docs/CLI.md).

## Privacy

- **Anonymous usage ping** (one switch): at each launch, a random install ID, the app version, the Windows version and the time go to bettertrumpet.com. The installer asks on a fresh install. It starts off in the EU and the UK, and in the portable zip. Change it anytime in Settings → Privacy & data.
- **Update checks** ask the GitHub API for the latest release every 6 hours. They're a separate switch, also on the installer's Privacy page.
- **Diagnostic exports** are zip files you create yourself and review before sharing. Nothing is uploaded automatically.
- Nothing else is sent: no crash reports, no analytics SDK.

Details in [PRIVACY.md](PRIVACY.md).

## Build from source

You need the .NET 8 SDK and Node.js (npm builds the settings UI during the build). Releases ship x86 and x64 builds. CI also builds arm64, which nobody has run on real hardware yet.

```powershell
git clone https://github.com/xammen/BetterTrumpet
cd BetterTrumpet
dotnet build EarTrumpet\EarTrumpet.csproj -c Release -r win-x86 --self-contained -p:Platform=x86 -p:OutputPath="..\Build\Release"
```

The app lands in `Build\Release\BetterTrumpet.exe`. `build-portable.ps1` makes the portable zip, and `installer.iss` builds the installer with [Inno Setup 6](https://jrsoftware.org/isinfo.php).

For x64 or arm64, build with `-r win-x64 -p:Platform=x64 -p:OutputPath="..\Build\Release-x64"` (or `arm64` in all three places), then run `build-portable.ps1 -Arch x64` and `ISCC /DArch=x64 installer.iss`. Build the project, not the solution: `EarTrumpet.ColorTool` and `EarTrumpet.Package` are x86-only.

| Area | Stack |
| --- | --- |
| App | C# / WPF on .NET 8 |
| Audio | Windows Core Audio, Windows media sessions |
| Settings | React + Fluent UI in WebView2 |
| CLI | Named pipe to the running app |
| Packaging | GitVersion, Inno Setup, portable zip, Winget, Chocolatey |

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- **Authors:** [xammen](https://github.com/xammen)
- **Committers and reviewers:** [xammen](https://github.com/xammen)
- **Approvers:** [xammen](https://github.com/xammen)

Contributions from others (pull requests) are reviewed by xammen before merge. Release binaries are built by [GitHub Actions](.github/workflows/build.yml) from this repository. Each signing request is manually approved by an approver before signing. Only BetterTrumpet's own binaries are signed; bundled third-party runtime files keep their original signatures.

Privacy: see [PRIVACY.md](PRIVACY.md). Full policy: [bettertrumpet.com/code-signing](https://bettertrumpet.com/code-signing).

## Community

- [GitHub Issues](https://github.com/xammen/BetterTrumpet/issues) for bugs and feature requests
- [r/BetterTrumpet](https://www.reddit.com/r/BetterTrumpet/) to chat, share setups and give feedback

## Credits

Built on [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) by David Golden, Rafael Rivera and Dave Amenta.

## License

[MIT](./LICENSE)

<p align="center">
  <br/>
  <code>♬⋆.˚ ✩°｡⋆⸜ 🎺 ⸝⋆｡°✩ ˚.⋆♬</code>
  <br/>
  <br/>
  <i>made with volume ˚ʚ♡ɞ˚</i>
  <br/>
  <br/>
</p>

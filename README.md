# SC Cinematic Location Titles

A local, unofficial Windows companion for Star Citizen. Independent of RSI and Cloud Imperium Games. This project is not endorsed or supported by them.

![Supervisor Station title with Pyro effects](previews/v0.3.0/Supervisor-Station-3-4.png)

[Settings](previews/v0.3.0/Settings-Pyro.png) · [Title editor](previews/v0.3.0/Edit-location-titles.png) · [Nyx](previews/v0.3.0/Nyx-settled.png) · [Stanton](previews/v0.3.0/Stanton-settled.png) · [Pyro glitch](previews/v0.3.0/Pyro-motion.png)

## Get started with v0.3

From a clean checkout, [build and verify](#build-and-verify) first. The repository contains source and sample renders. The publish command creates the Windows executable.

1. Open **dist/v0.3.0/SC Cinematic Location Titles.exe**, or restore **v0.3** from the taskbar. The companion requires the Windows .NET 8 Desktop Runtime (x64). Keep the files in its folder together. You can preview offline while a previous build stays connected. Disconnect the previous build before connecting here to avoid overlapping titles. Each version needs its own local sign-in.
2. **Orbituary** is selected at launch. Click it or **PYAM-SUPVISR-3-4** to replay in the panel. **Test on game** plays the selected example over the visible game. Use windowed or borderless mode. Exclusive fullscreen can obscure Windows overlays. If switching out minimizes the game, restore it before testing. Previews never change the last live location.
3. For live titles, enable **Game Telemetry** under **Options → Comms, FOIP, VR & Head Tracking**. Leave access local. Game Telemetry Actions and Debug Info can stay off. Type the Game Telemetry Passphrase into the masked field here and press **Connect**. No game password is needed. You can minimize the companion while playing.
4. **Connected** means a frame arrived. Watch **Last location change** for the local clock time including milliseconds. The first named frame counts even if you're already there. **Disconnect** stops the stream. If the connection drops or the game rotates the passphrase, enter the current value again and reconnect.

The overlay uses a transparent, nonactivating, click-through window near the lower third. It follows the Star Citizen client area and hides over unrelated apps. It never changes focus or sends game input. A title that starts while you’re away may finish before you switch back. The last arrival remains visible in the panel until a preview replaces it. Last location and time remain separate.

## Edit location titles

1. Open **Edit location titles**. Select the last detected location, a preview, or a saved rule. **Add location** accepts a system and an exact telemetry name or record ID. Use the in-game system name with or without the trailing word “System”.
2. Type the title and subtitle. Leave the subtitle empty to hide it. The preview updates as you type. **Preview** replays the effect in the editor. **Save title** stores the rule locally and selects it for **Test on game**. Save before changing locations. Cancel discards the draft.
3. **Reset to default** followed by **Save reset** removes the selected rule. Supervisor Station returns to its built-in wording. For a manually entered ID whose official label is unavailable, the editor uses the ID until the next live arrival supplies the name.

Exact IDs take priority over names in the same system. Names match whole labels without regard to capitalization. For two places with identical names in one system, choose record IDs. An ID-only rule requires that ID in telemetry or the selected editor target. Built-in preview edits use the location name so they work before a live connection. The actual location and timestamp remain separate from custom text. Saving does not fire a live title.

The main title settles to off-white. Nyx uses cyan in its sweep and subtitle, Pyro uses amber in its glitch and subtitle, and Stanton uses cool green in its letter glow and subtitle. Turning off animation keeps those subtitle colors.

## How locations work

Orbituary and Orbiturary both map to **Orbituary** with Bloom and Pyro below. PYAM-SUPVISR-3-4 maps to **SUPERVISOR STATION 3-4** with **PYROTECHNIC AMALGAMATED · PYRO** below. A recognized station in the hierarchy takes priority over nested rooms and keeps its own stable ID. The two mappings check the local display and record names, including common separator variations, with [Orbituary](https://api.star-citizen.wiki/locations/orbituary) and [PYAM](https://api.star-citizen.wiki/locations/pyam-supvisr-3-4) starmap UUIDs as additional aliases. The app performs no online lookups.

The game reports the hierarchy outermost first. The outermost system only supplies styling and subtitle context. A system-only frame leaves the last location unchanged, even during quantum travel. The deepest named location below the system becomes the title, with the nearest distinct parent and system underneath. The font applies globally. Nyx uses a provisional eclipse sweep, Stanton a staggered fade and Pyro horizontal distortion with scan lines. Unrecognized systems use the fade. Effects off holds a static title for four seconds.

No distance or dwell threshold applies. The first new ID triggers immediately. Duplicate sequence numbers, empty frames and repeated IDs are ignored. A six-second per-ID guard suppresses rapid boundary repeats. A sustained return becomes eligible after the guard. A fresh connection starts fresh. Timing reflects receipt and processing on this PC, not the ship’s distance or a server-side crossing time.

## Data and support

Only the documented read-only TelemetryStream RPC is called, over HTTP/2 to 127.0.0.1 port 2942 with redirects and proxies disabled. The local connection is unencrypted. The game receives its telemetry passphrase for authentication. The companion keeps no credential file, telemetry log, or location history on disk. It uses the live location, a short in-memory repeat filter, and the last displayed change. Closing the app releases session state. Saved rules contain only the system, name or ID selector, title and subtitle in %LOCALAPPDATA%\SC Cinematic Location Titles\titles.json. Font and effects are stored in %LOCALAPPDATA%\SC Cinematic Location Titles\appearance.txt. To reset the app, close it and remove the relevant preference file. No external recipients, uploads, or analytics. Contact the repository maintainer privately for support or privacy questions. Never include a passphrase in messages or issues.

## Build and verify

Use Windows x64 with the .NET 8 SDK, Windows Desktop Runtime 8 and ASP.NET Core Runtime 8. Run in PowerShell at the project root. The first build restores packages from NuGet. The official telemetry schemas are included with their [licence](sdk/LICENSE) and [notice](sdk/NOTICE). No separate SDK download, game installation, or passphrase is required for the checks.

```powershell
dotnet build Tests/Tests.csproj -c Release
dotnet Tests/bin/Release/net8.0-windows/Checks.dll
dotnet publish Companion/Companion.csproj -c Release -o dist/v0.3.0 --no-self-contained
```

Tests use a synthetic HTTP/2 stream on an ephemeral loopback port, off-screen WPF rendering and a separate test window. They never authenticate to the game. Rendered examples are in previews. To start minimized, pass the --quiet argument.

The two schema files under sdk/proto are unmodified from the [official sc-5.0.4 SDK release](https://github.com/cig-oss/starcitizen-sdk/releases/tag/sc-5.0.4), whose SDK_VERSION.md identifies the Alpha 5.0.0 telemetry schema. Grpc.Tools generates the C# client during compilation. The companion and test code are original additions. The SDK licence and notice accompany the build. [RSI Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) · [ActorLocation](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/sc-game-telemetry-v1/messages/actorlocation/) · [LocationName](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/sc-game-telemetry-v1/messages/locationname/)

# SC Cinematic Location Titles

See a cinematic title when you arrive at a named location in Star Citizen. This free Windows companion uses read-only game telemetry on your PC. It draws a click-through overlay in windowed or borderless mode and never sends game input.

**[Download for Windows x64](https://github.com/BTTN-Holdings/sc-cinematic-location-titles/releases/latest/download/SC-Cinematic-Location-Titles-win-x64.zip)** · [Release notes and checksums](https://github.com/BTTN-Holdings/sc-cinematic-location-titles/releases/latest) · [How to use](#how-to-use) · [Data and support](#data-and-support)

Unofficial and independent. Neither RSI nor Cloud Imperium Games endorses or supports this project.

Thanks to [u/plot12340](https://www.reddit.com/user/plot12340/), whose Reddit post inspired the idea of showing cinematic location titles when you arrive in Star Citizen.

![Supervisor Station title with Pyro effects](previews/v0.3.2/Supervisor-Station-3-4.png)

[Settings](previews/v0.3.2/Settings-Pyro.png) · [Left alignment](previews/v0.3.2/Settings-Left.png) · [Location search](previews/v0.3.2/Location-search.png) · [Title overrides](previews/v0.3.2/Overrides.png) · [Nyx](previews/v0.3.0/Nyx-settled.png) · [Stanton](previews/v0.3.0/Stanton-settled.png) · [Pyro glitch](previews/v0.3.2/Pyro-motion.png)

## How to use

### 1. Run the companion

Download **[SC-Cinematic-Location-Titles-win-x64.zip](https://github.com/BTTN-Holdings/sc-cinematic-location-titles/releases/latest/download/SC-Cinematic-Location-Titles-win-x64.zip)** from Releases. In File Explorer, right-click the ZIP, choose **Extract All**, then open **SC Cinematic Location Titles.exe** in the extracted folder. The Windows x64 download includes the .NET runtime. The source archives are for [building the app](#build-and-verify).

If you’re upgrading, save your edits and close the older companion first. Version 0.3.2 imports previous overrides from this PC and saves them in an updated format. Use the new version for future edits.

### 2. Try a title offline

Click **Orbituary**, **Levski** or **Orison** to preview Pyro, Nyx or Stanton. Choose a font and **Center** or **Left** alignment. **Drop shadow** affects both lines. Turn off **Star system effects** for a 200 ms fade in, a 3.6-second hold and a 200 ms fade out. The subtitle keeps its system color.

![Settings with the Orbituary preview](previews/v0.3.2/Settings-Pyro.png)

### 3. Connect to Star Citizen

1. Start the game in **Windowed** or **Borderless** mode. Open **Options → Comms, FOIP, VR & Head Tracking**.
2. Set **Local Services Access** to **Local Only** and **Game Telemetry** to **Yes**. Leave **Game Telemetry Actions** and **Game Telemetry Debug Info** off. See [RSI’s telemetry guide](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/).
3. Enter the **Game Telemetry Passphrase** in the companion. Never enter your RSI account password. Hold the eye button to check the entry, then release to hide it. Click **Connect**.
4. Once **Connected** appears, return to the game. The first named location counts, even if you’re already there. **Last location change** shows the latest arrival and its local time. You can minimize the companion while playing. Click **Disconnect** to stop.

### 4. Check the overlay

Select a preview and click **Test on game** while the game window is visible. This replays your selection without changing the last detected location. If nothing appears, restore the game window and check that exclusive fullscreen is off. The overlay hides over unrelated apps, and a title may finish while you’re away.

If the connection drops or you regenerate the passphrase, enter the current telemetry passphrase and reconnect. A system name by itself, such as *Pyro System*, does not trigger an arrival.

## Edit location titles

![Editing the Supervisor Station override](previews/v0.3.2/Overrides.png)

1. Open **Edit location titles**. The list counts active overrides, including Supervisor Station by default. Each row shows the title, system and exact name or record ID. Select a row to see the preview and edit its title and optional subtitle. **Preview** replays the effect. **Save** updates the list and stores the change locally. Save before switching rows. **Close** returns to settings with the last saved change ready for **Test on game**.
2. Choose **Add** and type part of a name or record ID in **Exact telemetry value**. Click a match or use the arrow keys and Enter to fill the system, match type and original value. Esc dismisses the list. You can also enter all three fields manually. **Use last detected** opens a matching rule or fills in the last live location for you.
3. **Telemetry** shows values received in this app session. **Preview** suggests built-in names, and **Saved** uses existing rule keys. Search runs locally. Click [Location names · Community starmap](https://api.star-citizen.wiki/locations) to open a separate reference in your browser. The link sends no search text or game data. Use the starmap for spelling. Its UUIDs are unverified as telemetry record IDs.
4. **Remove** previews the result without this rule. Choose **Confirm removal** to delete only that override. Any remaining matching rule takes over. Otherwise the original location name and parent context return. When an ID has no known display name the editor uses its ID as a placeholder. Removing Supervisor Station persists across restarts. Click **Restore Supervisor Station** and **Save** to bring its original wording back.

Exact IDs take priority over names in the same system. Names match whole labels without regard to capitalization. For two places with identical names in one system, choose record IDs. An ID-only rule requires that ID in telemetry or the selected editor target. Built-in preview edits use the location name so they work before a live connection. The actual location and timestamp remain separate from custom text. Saving does not fire a live title.

The main title settles to off-white. Nyx uses cyan in its sweep and subtitle, Pyro uses amber in its glitch and subtitle, and Stanton uses cool green in its letter glow and subtitle. The same settings apply to previews, **Test on game** and live arrivals.

## How locations work

Orbituary and Orbiturary both map to **Orbituary** with Bloom and Pyro below. The initial override for PYAM-SUPVISR-3-4 maps to **SUPERVISOR STATION 3-4** with **PYROTECHNIC AMALGAMATED · PYRO** below. A recognized station in the hierarchy takes priority over nested rooms and keeps its own stable ID. The two station detections check the local display and record names, including common separator variations. The app performs no online lookups.

The game reports the hierarchy outermost first. The outermost system only supplies styling and subtitle context. A system-only frame leaves the last location unchanged, even during quantum travel. The deepest named location below the system becomes the title, with the nearest distinct parent and system underneath. The font applies globally. Nyx uses a provisional eclipse sweep, Stanton a staggered fade and Pyro a softened glitch with faint moving scan lines and occasional tiny shifts in a narrow band of the title through the exit. Unrecognized systems use the fade.

No distance or dwell threshold applies. The first new ID triggers immediately. Duplicate sequence numbers, empty frames and repeated IDs are ignored. A six-second per-ID guard suppresses rapid boundary repeats. A sustained return becomes eligible after the guard. A fresh connection starts fresh. Timing reflects receipt and processing on this PC, not the ship’s distance or a server-side crossing time.

## Data and support

Only the documented read-only TelemetryStream RPC is called, over HTTP/2 to 127.0.0.1 port 2942 with redirects and proxies disabled. The local connection is unencrypted. The game receives its telemetry passphrase for authentication. The companion keeps no credential file, telemetry log, or location history on disk. It uses the live location, a short in-memory repeat filter, the last displayed change and a set of observed names and record IDs for local search. Closing the app releases session state. Saved rules contain only the system, name or ID selector, title and subtitle in %LOCALAPPDATA%\SC Cinematic Location Titles\titles.json. Font, effects, shadow and alignment are stored in %LOCALAPPDATA%\SC Cinematic Location Titles\appearance.txt. To reset the app, close it and remove the relevant preference file. No external recipients, uploads, or analytics. For support, [open an issue](https://github.com/BTTN-Holdings/sc-cinematic-location-titles/issues/new). For privacy questions, ask [the maintainers](https://github.com/BTTN-Holdings/sc-cinematic-location-titles/issues/new) for a private follow-up without including personal information. Never post a passphrase, raw telemetry or personal details in an issue.

## License and credits

[extrakerned](https://github.com/extrakerned) created SC Cinematic Location Titles. Copyright © 2026 BTTN Holdings LLC.

The original companion and test code are licensed under the [Apache License 2.0](LICENSE). You can use, modify and share that code. When redistributing it, include the license, preserve applicable credits from [NOTICE](NOTICE) and clearly mark any files you changed.

The bundled Star Citizen SDK materials have their own [license](sdk/LICENSE) and [notice](sdk/NOTICE). Keep both with any copies of those materials. RSI requires Star Citizen integrations and their features to remain free unless you have prior written permission for commercial use.

## Build and verify

Use Windows x64 with the .NET 8 SDK, Windows Desktop Runtime 8 and ASP.NET Core Runtime 8. Run in PowerShell at the project root. The first build restores packages from NuGet. The official telemetry schemas are included with their [licence](sdk/LICENSE) and [notice](sdk/NOTICE). No separate SDK download, game installation, or passphrase is required for the checks.

```powershell
dotnet build Tests/Tests.csproj -c Release
dotnet Tests/bin/Release/net8.0-windows/Checks.dll
dotnet publish Companion/Companion.csproj -c Release -r win-x64 --self-contained true -o dist/win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false
```

Tests use a synthetic HTTP/2 stream on an ephemeral loopback port, off-screen WPF rendering and a separate test window. They never authenticate to the game. Rendered examples are in previews. To start minimized, pass the --quiet argument.

The two schema files under sdk/proto are unmodified from the [official sc-5.0.4 SDK release](https://github.com/cig-oss/starcitizen-sdk/releases/tag/sc-5.0.4), whose SDK_VERSION.md identifies the Alpha 5.0.0 telemetry schema. Grpc.Tools generates the C# client during compilation. The companion and test code are original additions. The SDK licence and notice accompany the build. [RSI Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) · [ActorLocation](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/sc-game-telemetry-v1/messages/actorlocation/) · [LocationName](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/sc-game-telemetry-v1/messages/locationname/)

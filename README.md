# Nida Connect for Windows

> **This repository has moved to [joohann/Nida-Connect](https://github.com/joohann/Nida-Connect).**
> From version 1.5.0 on, the Mac and Windows apps live there together, with one release for both.
> Installed apps update there by themselves. This repository is archived and stays online, so older
> installations still find their way to the new one.

A Windows 11 tray app that shows the next Islamic prayer as Nida's mosque next to the taskbar clock, in the
colours of the countdown, with the countdown in its tooltip and panel. Prayer times come from the [Nida](https://nida.majikan.nl) integration in Home Assistant,
or, without Home Assistant, from the Aladhan API.

This is the Windows sibling of the macOS menu bar app. The product name, version and URLs live only in
[`config.json`](config.json).

## Status

Early skeleton (0.1.0). What works today:

- the pure prayer-time logic, ported from the macOS app and covered by unit tests: upcoming prayer,
  pre-adhan phases, countdown formats, gold label at the adhan, prayer curtain timing, notification
  and sound planning, playback modes;
- the language files in 10 languages, with English as the source;
- Home Assistant: the app finds Home Assistant on the network, signs in through Home Assistant's own
  login page in the browser (or with a long-lived access token, stored encrypted for your Windows account)
  and follows Nida's prayer sensors and pre-adhan settings live, reconnecting by itself. More than
  `away.distanceKm` (15 km) from Nida's location, the times follow where the PC is, calculated with Nida's
  method; pre-adhan settings stay Nida's;
- prayer times without Home Assistant, or until Nida answers: Aladhan's times for the PC's location (Windows location) or a
  fixed place, fetched once per day and kept for offline starts;
- Nida's mosque in the notification area (the macOS menu bar logo), ticking with the system clock: the taskbar's colour, orange and red
  at the pre-adhans and a gold tile at the adhan, with the prayer and countdown in its tooltip. This is the
  macOS app's "Icon only" style: Windows 11 offers apps no room for text in the taskbar;
- Windows notifications at the first and second pre-adhan and at the adhan, with the app's name and the
  Nida app icon; a click opens the panel. Start the app with `--test-notification` to see a sample;
- sounds: Nida's pre-adhan jingle and adhan from Home Assistant (`/local/nida/sounds/`), kept locally and
  played at Nida's volumes when the playback mode says so (by default only away from home, where Home
  Assistant cannot be heard). Other media pauses through the Windows media controls and resumes after.
  Opening the panel or Stop in the notification ends the sound. `--test-sound` plays the jingle after 10 s;
- the prayer curtain (off by default): at the adhan a dark curtain covers every screen with the prayer,
  until Ctrl + Alt + Esc is held for 2 seconds or 20 minutes have passed. `--test-curtain` shows it for 15 s;
- a first-start setup like the macOS app: welcome, source, connecting, alerts, sound and done (with opening
  at sign-in); run it again from the settings, or start the app with `--setup`;
- a settings window in the Windows 11 style, grouped like the macOS settings: icon colour and gold
  label, notifications, playback mode with a test, pausing music, prayer-time source and calculation
  method, Home Assistant, and opening at sign-in;
- a panel, opened by clicking the mosque, with the next prayer and its countdown,
  today's five times, the hijri date and where the times come from.

Until the settings window exists, a fixed place can be set by hand in
`%APPDATA%\Nida Connect\settings.json` (the folder follows `appName`):

```json
{
  "standalone": {
    "method": 3,
    "manualPlace": { "name": "Amsterdam", "coordinate": { "latitude": 52.37, "longitude": 4.9 } }
  }
}
```

Planned next: choosing a fixed place, sounds from the Nida library without Home Assistant, code signing
via WinSparkle.

## Requirements

- Windows 11 (x64 or ARM64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0): `winget install Microsoft.DotNet.SDK.10`

Visual Studio is optional. The app is unpackaged and self-contained: no MSIX, no Developer Mode and
no separate Windows App SDK runtime needed.

## Build and run on Windows

From the repository root, in PowerShell or a terminal:

```powershell
dotnet test tests\NidaConnect.Core.Tests
dotnet build src\NidaConnect.App -c Debug
dotnet run --project src\NidaConnect.App -c Debug
```

The executable lands in `src\NidaConnect.App\bin\x64\Debug\net10.0-windows10.0.22621.0\win-x64\`.
On an ARM PC add `-p:Platform=ARM64` to the build and run commands.

Windows asks for your location on the first start. If it does not, turn on Settings, Privacy and
security, Location, "Let desktop apps access your location".

Windows puts new tray icons behind the ^ arrow. To keep the mosque next to the clock, drag it onto the
taskbar, or turn it on under Settings, Personalization, Taskbar, Other system tray icons.
Quit from the panel.

## Release

GitHub builds the installers; this Mac signs them for updates, so the update key never leaves the macOS Keychain.

1. Set the new `version` in `config.json`, give `CHANGELOG.md` a `## [<version>] - <date>` section, commit and
   push, then push the tag:

   ```sh
   git tag v<version> && git push origin v<version>
   ```

   The release workflow (`.github/workflows/release.yml`) tests the logic, publishes the app self-contained for x64
   and ARM64, builds a per-user installer for each with [Inno Setup](https://jrsoftware.org/isinfo.php) (no
   administrator rights needed) and puts both in a draft GitHub release.

2. Sign them and write `appcast.xml`, with the EdDSA key from the Keychain (account `update.keyAccount`):

   ```sh
   scripts/release.sh
   ```

3. Publish:

   ```sh
   scripts/publish.sh
   ```

   It checks that the draft holds exactly the signed installers, publishes the release with the version's notes from
   `CHANGELOG.md`, checks that the downloads work, and only then commits and pushes `appcast.xml`. The app checks for
   updates with [WinSparkle](https://winsparkle.org) once a day.

Without GitHub, `NIDA_VM="<Parallels VM name>" scripts/build-vm.sh` builds the installers in a Windows VM; sign them
with `scripts/release.sh --local`.

The installers are not code-signed yet, so Windows SmartScreen warns once.

## Build on macOS or Linux

The WinUI app needs Windows tools (XAML compiler, MakePri), but the logic and its tests build anywhere:

```sh
dotnet test tests/NidaConnect.Core.Tests
```

## Structure

| Path | What |
| --- | --- |
| `config.json` | Central config: product name, executable name, version, URLs. Read by MSBuild and the app. |
| `Strings/<lang>.json` | One flat file per language. `en.json` is the source; missing or empty keys fall back to English. |
| `.github/workflows/release.yml` | Builds both installers for a version tag into a draft GitHub release. |
| `scripts/release.sh` | Signs the installers on the Mac and writes the appcast. |
| `scripts/publish.sh` | Publishes the release, then pushes the appcast. |
| `scripts/build-vm.sh` | Builds the installers in a Parallels Windows VM instead of on GitHub. |
| `installer/NidaConnect.iss` | The Inno Setup installer for one architecture. |
| `scripts/i18n.ps1` | Reports missing keys, creates an empty language file, or adds missing keys empty. |
| `src/NidaConnect.Core` | Platform-free logic: value objects, prayer clock, label presenter, planners, localizer, config. |
| `src/NidaConnect.Infrastructure` | Platform-free I/O: Aladhan client, JSON preferences store. |
| `src/NidaConnect.App` | WinUI 3 app: composition root, windows and Windows services. |
| `tests/NidaConnect.Core.Tests` | xUnit tests for Core and Infrastructure. |

The app only draws what Core decides. Services take their dependencies through constructors and
interfaces, so everything with logic can be tested without Windows.

## Languages

English (source), Dutch, Arabic, German, Spanish, French, Indonesian, Japanese, Turkish and
Simplified Chinese. Placeholders are `{0}`, `{1}`, as in .NET format strings.

```powershell
scripts\i18n.ps1                # report missing, empty and extra keys
scripts\i18n.ps1 new de-AT      # create Strings\de-AT.json with every key empty
scripts\i18n.ps1 fill nl        # add the missing keys to Strings\nl.json, empty
```

A unit test also checks that every language has exactly the English keys and placeholders.

## Renaming

Change `appName` (and `executableName` if needed) in `config.json`. Nothing else holds the name.

## License

MIT, see [LICENSE](LICENSE).

# Changelog

All notable changes to this project are listed here. Versions follow [Semantic Versioning](https://semver.org).

## [Unreleased]

### Added

- Uninstalling from the settings ("Uninstall Nida Connect"), besides Windows' list of installed apps.
- Uninstalling stops the app, removes "Open at login" and asks whether to also remove the settings, the Home
  Assistant sign-in and the downloaded sounds (kept by default and on a silent uninstall).

### Changed

- The icon shows next to the clock after installing instead of behind the "^", unless you chose otherwise in the
  taskbar settings.
- The installer lists the app as "Nida Connect" in Windows' installed apps.

## [0.1.0] - 2026-11-29

### Added

- Solution skeleton for Windows 11: platform-free Core library, WinUI 3 app (unpackaged,
  self-contained, x64 and ARM64) and xUnit tests.
- Central `config.json` with the product name, executable name and version, read by MSBuild and the app.
- Language files for English, Dutch, Arabic, German, Spanish, French, Indonesian, Japanese, Turkish and
  Simplified Chinese, converted from the macOS app with Windows wording, plus `scripts/i18n.ps1`.
- Prayer-time logic ported from the macOS app: upcoming prayer and pre-adhan phases, countdown formats,
  label styles and colours, gold label at the adhan, prayer curtain timing, notification and sound
  planning, and playback modes.
- Nida's mosque in the notification area is the label ("Icon only", as in the macOS app): its colour follows
  the pre-adhan phases, it turns into a gold tile at the adhan, and its tooltip shows the prayer and countdown.
  Windows 11 gives apps no place for text in the taskbar, so there is no text label.
- Prayer times without Home Assistant from Aladhan, for the PC's location or a fixed place, fetched once
  per day and place and kept in `%APPDATA%` for offline starts.
- Tray icon: Nida's mosque, the same silhouette as the macOS menu bar logo, in the phase colours (gold tile at the adhan), with the countdown as tooltip.
- Panel with the next prayer, a countdown and progress bar, today's times, the hijri date and the source,
  opened from the tray icon. Opening it ends the gold label; it takes the focus and closes on a click elsewhere.
- Hijri month names in all 10 languages.
- Notifications at the first and second pre-adhan and at the adhan, through the Windows App SDK, with the app
  name from config.json and the Nida app icon. Shown on the second they are due while the app runs; missed ones
  are skipped after sleep. A click opens the panel. `--test-notification` shows a sample at start.
- Home Assistant connection: sign-in through Home Assistant's login page in the browser (OAuth with PKCE on a
  loopback port) or a long-lived token, kept encrypted with Windows DPAPI. Follows Nida's sensors and settings
  over the WebSocket API, tries the home address before the external one or Nabu Casa, and reconnects with
  growing pauses. Nida's last day and pre-adhan settings are kept for offline starts.
- Sounds with Home Assistant: Nida's files are downloaded from /local/nida/sounds/ and kept locally; the
  pre-adhan jingle and adhan play at Nida's volumes according to the playback mode (away, always, at home,
  off), with home detected through discovery. Other media pauses through the Windows media controls and
  resumes after. The panel shows what plays with a Stop button, opening it stops the sound, and the
  notifications have a Stop button. `--test-sound` plays the jingle after 10 seconds.
- Updates through WinSparkle 0.9.4: the signed appcast in the GitHub repository, checked daily when "Check for
  updates" is on, and "Check now" in the settings. Signed with a new EdDSA key kept in the macOS Keychain.
- Per-user installers for x64 and ARM64 built with Inno Setup, and `scripts/release.sh`, which builds them in a
  Parallels Windows VM, signs them and writes the appcast.
- The Nida app icon for the program, its windows and its notifications.
- First-start setup like the macOS app (without the menu bar style step): welcome, prayer-time source, signing in
  to Home Assistant or the place, alerts, playback mode and done with opening at sign-in. Shown once; someone
  already signed in skips it. "Run setup again" in the settings; `--setup` opens it.
- Welcome and done texts describe the Nida icon next to the clock, in all languages.
- Without Home Assistant the pre-adhan is set in the app: first and second pre-adhan and per prayer, in the
  settings and in a setup step after the place.
- The setup's place step follows the macOS app: the location with a link to the Windows location settings when
  it is off, the calculation method, and today's five times, which update when the method changes.
- Sounds without Home Assistant from the Nida sound library, like the macOS app: adhan, Fajr adhan and pre-adhan
  jingle (by default the Nida voice in the app's language) with their volumes in the settings, and the adhan's voice
  in the setup. Downloaded when chosen, kept only when the SHA-256 matches, and played offline after.
- Each library sound has a play button that turns into stop while it plays; the sounds are listed in the order
  they sound (pre-adhan, Fajr adhan, adhan). The location card in the settings shows the location's state, with a
  link to the Windows location settings when it is off.
- Choosing a fixed place by name without Home Assistant, in the settings and the setup, like the macOS app. The
  search uses Open-Meteo's geocoding (no key; only the typed name and the app's language are sent), with places
  named in the app's language and told apart by region and country.
- Prayer curtain: at the adhan a dark curtain with the prayer covers every screen (the taskbar stays), opened by
  holding Ctrl + Alt + Esc for 2 seconds or by itself after 20 minutes. Switch and test in the settings;
  `--test-curtain` shows it for 15 seconds. A preview also works while the curtain is off, as on the Mac.
- Settings window, opened from the panel: icon colour, gold label (duration and test), the three notifications
  with Nida's minutes, playback mode with a test, pausing music, prayer-time source and Aladhan method, Home
  Assistant status, and opening at sign-in (the user's startup list). Changes apply at once.
- Away from home: beyond `away.distanceKm` from Nida's location (or Home Assistant's home), the times come from
  Aladhan for where the PC is, with Nida's calculation method; the panel shows the distance. One shared
  location tracker serves both Aladhan uses.
- Discovery of Home Assistant on the local network through Windows' DNS-SD support, shown as a list with the
  Home Assistant logo; the address field only appears when needed.
- Connect window with a clear status bar, opened at first start and from the panel.
- A log in `%APPDATA%` for finding out why times are missing, including crashes.

# Changelog

All notable changes to this project are listed here. Versions follow [Semantic Versioning](https://semver.org).

## [Unreleased]

### Added

- Solution skeleton for Windows 11: platform-free Core library, WinUI 3 app (unpackaged,
  self-contained, x64 and ARM64) and xUnit tests.
- Central `config.json` with the product name, executable name and version, read by MSBuild and the app.
- Language files for English, Dutch, Arabic, German, Spanish, French, Indonesian, Japanese, Turkish and
  Simplified Chinese, converted from the macOS app with Windows wording, plus `scripts/i18n.ps1`.
- Prayer-time logic ported from the macOS app: upcoming prayer and pre-adhan phases, countdown formats,
  label styles and colours, gold label at the adhan, prayer curtain timing, notification and sound
  planning, and playback modes.
- Floating label above the taskbar clock, always on top, ticking on whole seconds.
- Prayer times without Home Assistant from Aladhan, for the PC's location or a fixed place, fetched once
  per day and place and kept in `%APPDATA%` for offline starts.
- Tray icon: a crescent in the phase colours (gold tile at the adhan), with the countdown as tooltip.
- Panel with the next prayer, a countdown and progress bar, today's times, the hijri date and the source,
  opened from the tray icon or the label. Opening it ends the gold label.
- Hijri month names in all 10 languages.
- Home Assistant connection: sign-in through Home Assistant's login page in the browser (OAuth with PKCE on a
  loopback port) or a long-lived token, kept encrypted with Windows DPAPI. Follows Nida's sensors and settings
  over the WebSocket API, tries the home address before the external one or Nabu Casa, and reconnects with
  growing pauses. Nida's last day and pre-adhan settings are kept for offline starts.
- Discovery of Home Assistant on the local network through Windows' DNS-SD support, shown as a list with the
  Home Assistant logo; the address field only appears when needed.
- Connect window with a clear status bar, opened at first start and from the panel.
- A log in `%APPDATA%` for finding out why times are missing, including crashes.

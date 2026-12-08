# Xemu Xenia Manager

[![Latest Release](docs/badges/latest-release.svg)](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases)
[![Total Downloads](docs/badges/total-downloads.svg)](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases)
[![Latest Release Downloads](docs/badges/latest-release-downloads.svg)](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases)

> **Note:** This project is **not affiliated** with the official [Xenia Team](https://xenia.jp/) or the official [Xemu Team](https://xemu.app/).

---

**Xemu Xenia Manager** is a user-friendly tool designed to simplify the use of the [Xenia Emulator](https://xenia.jp/) and [Xemu](https://xemu.app/). It streamlines game management, patch installation, and configuration, all through an intuitive interface.

---

## Table of Contents

- [Main Features](#main-features)
- [Quickstart](#quickstart)
- [Xemu Configuration](#xemu-configuration)
- [FAQ](#faq)
- [Contributing](#contributing)
- [Screenshots](#screenshots)
- [Translation Progress](#translation-progress)
- [Credits](#credits)
- [License](#license)

---

## Main Features

- **Easy 1-click setup for Xenia** with automatic profile creation
- **Automatic updater for Xenia** (configurable via settings)
- **Easy Content Installer & Manager** – Install DLC/TUs without launching Xenia
- **Support for [Canary](https://github.com/xenia-canary/game-patches) & [Netplay](https://github.com/AdrianCassar/Xenia-WebServices/tree/main/patches) game patches**
- **Advanced Patch Management** – Add, edit, and remove patches in a unified window with duplicate patch support
- **Per-game configuration profiles** (with [community-optimized settings](https://github.com/xenia-manager/optimized-settings))
- **Xemu support** with global and per-game settings, game-specific overrides, and Big Screen controls
- **Offline Xemu game catalog** with authored summaries, genres, modes, and other metadata
- **Xenia Profile Management** – Import, export, and edit profiles with automatic save backups
- **Dynamic Xenia Settings UI** – Automatically adapts to Xenia's config file structure
- **Smart Steam Shortcuts** – Creates shortcuts with full artwork support
- **Cross-platform Input Listener** – Reliable keyboard/mouse input detection using Avalonia
- **Import and export game saves** with XUID-based backup system
- **Low resource usage** with on-demand loading and caching

---

## Xemu Configuration

Xemu emulates the original Xbox, while Xenia is for Xbox 360. The manager supports a separate Xemu library for `.iso` and `.xiso` images, installation and updates for Xemu, and game-specific settings. Launching a library game supplies its image to Xemu automatically.

### Getting started

1. Open **Xemu Library** and choose **Install Xemu** from the More menu.
2. In **Xemu Settings**, set the Boot ROM, BIOS (flash ROM), and HDD image paths. These files are not included with the manager; use files you are legally entitled to use.
3. Add or scan folders containing `.iso` or `.xiso` images, then launch a game from the library.

The manager keeps Xemu's managed configuration and EEPROM under `%LOCALAPPDATA%\Xemu-Xenia-manager\xemu\`. It also keeps per-game profiles in that folder. The EEPROM path is retained when restoring defaults.

### Settings and defaults

- Xemu settings are available in both the desktop interface and Big Screen mode. Setting labels provide descriptions; Big Screen also shows the selected setting's description for controller users.
- **Show Welcome** is off by default so games launched from the manager can boot directly. Turning it on displays Xemu's welcome/menu screen.
- Global **Xemu Defaults** restores Xemu's default settings and clears the Boot ROM, BIOS, and HDD paths. Re-enter those paths before launching. EEPROM, other existing Xemu paths, and the manager's game-library folders are preserved; no files are deleted.
- Per-game settings use global settings unless the game has an override. **Reset To Global** removes that game's overrides. Per-game **Xemu Defaults** restores the game's settings to defaults while keeping system-file paths inherited from global settings.

### Big Screen

Big Screen provides controller-friendly access to the Xemu library, game details, file browser, and global and per-game settings. Its dashboard mixes the most recently played Xenia and Xemu games in one list.

---

## Quickstart

Download the [Xemu Xenia Manager Version 1 stable release](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases/tag/XemuXeniaManagerVer1), or use the latest stable downloads:

- [Standard download](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases/latest/download/xemu_xenia_manager.zip) — requires the .NET 10 runtime.
- [Portable download](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases/latest/download/xemu_xenia_manager_portable.zip) — includes the runtime.
- [All releases](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases) — includes experimental builds.

1. Extract the archive and run `xemu-xenia-manager.exe`. To launch Big Screen directly, run `xemu-xenia-manager-bigscreen.exe`.
2. Follow the [Xemu and Big Screen guide](docs/howtouse.txt) for setup and usage. For Xenia-specific setup, see the [Xenia Quickstart guide](https://github.com/xenia-manager/xenia-manager/wiki/Quickstart).

Both downloads include the desktop and Big Screen apps. Manager data is stored
alongside the extracted executables; Xemu settings and EEPROM remain under
`%LOCALAPPDATA%\Xemu-Xenia-manager\xemu\`.

---

## FAQ

If you have any questions, check out the [Frequently Asked Questions](https://github.com/xenia-manager/xenia-manager/wiki/FAQ) page.

---

## Contributing

We welcome contributions! Please read our [Contributing Guide](docs/CONTRIBUTING.md) to get started.

- Check the open [issues](https://github.com/xenia-manager/xenia-manager/issues) and our [TODO list](https://github.com/orgs/xenia-manager/projects/2/) for ideas.
- Want to help with translations? See our [Translations Guide](docs/TRANSLATIONS.md)!

---

## Screenshots

![Game Library](assets/Screenshots/1.%20Library.png)

> **See more:** Browse our complete [Screenshots Gallery](assets/Screenshots/README.md) for additional interface views.

---

## Translation Progress

![Translation Progress Graph](assets/translation-progress.png)

---

## Credits

### Contributors

[![Contributors](https://contrib.rocks/image?repo=Xemu-Xenia-Manager/xemu-xenia-manager)](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/graphs/contributors)
[![Contributors](https://contrib.rocks/image?repo=Xemu-Xenia-Manager/xemu-xenia-manager)](https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/graphs/contributors)

### Translators

- [Roll8ack](https://github.com/Roll8ack) - Chinese (Simplified) Translation (v3 & v4)
- [Shazzaam](https://github.com/shazzaam7) – Croatian Translation (v3 & v4)
- [AC-DEV-WEB](https://github.com/AC-DEV-WEB) - French Translation (v3)
- [xxOrdulu52xx](https://github.com/xxOrdulu52xx) - German Translation (v3)
- [theheroGAC](https://github.com/theheroGAC) - Italian Translation (v3)
- [AllChrist](https://github.com/AllChrist) - Italian Translation (v4)
- [Captain HoodT](https://github.com/Captain-HoodT) - Korean Translation (v3)
- [Mavethee](https://github.com/mavethee) - Polish Translation (v3)
- [AndylgTom](https://github.com/AndylgTom) - Russian Translation (v4)
- [ElTioRata](https://github.com/ElTioRata) – Spanish Translation (v3)
- [luzility](https://github.com/luzility) - Turkish Translation (v4)

### Research & References

- [Xenia Team](https://xenia.jp/) – for creating Xenia
- [Xemu Project](https://github.com/xemu-project/xemu) – for creating Xemu and the XDB identifier/artwork data used by Xemu features
- [Team Resurgent](https://github.com/Team-Resurgent/Xbox360Toolkit) – for Xbox360Toolkit
- [Free60](https://free60.org/) - for documentation on Xbox 360 file formats
- [LenovoLegionToolkit](https://github.com/BartoszCichecki/LenovoLegionToolkit/) – for configuration/settings inspiration
- [Xemu Team](https://xemu.app/) - for creating Xemu 

### Libraries Used

- [Avalonia UI](https://avaloniaui.net/) – cross-platform UI framework
- [Avalonia.Controls.ColorPicker](https://www.nuget.org/packages/Avalonia.Controls.ColorPicker) – Avalonia color-picker controls
- [Avalonia.Fonts.Inter](https://www.nuget.org/packages/Avalonia.Fonts.Inter) and [Avalonia.Themes.Fluent](https://www.nuget.org/packages/Avalonia.Themes.Fluent) – font and theme packages for Avalonia
- [AvaloniaUI.DiagnosticsSupport](https://www.nuget.org/packages/AvaloniaUI.DiagnosticsSupport) – Avalonia diagnostics support in Debug builds
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) – MVVM framework for .NET
- [FluentAvaloniaUI](https://github.com/amwx/FluentAvalonia/) – Fluent Design controls for Avalonia
- [FluentIcons.Avalonia.Fluent](https://github.com/davidxuang/FluentIcons) – Fluent Design icon library
- [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime) – dependency injection container
- [NLog](https://github.com/NLog/NLog) – logging and diagnostics
- [ppy.SDL3-CS](https://github.com/ppy/SDL3-CS) – SDL3 bindings for gamepad input support
- [SkiaSharp](https://github.com/mono/SkiaSharp) – image decoding, resizing, and encoding
- [SharpCompress](https://github.com/adamhathcock/sharpcompress) – archive compression handling
- [System.IO.Hashing](https://learn.microsoft.com/en-us/dotnet/api/system.io.hashing) – fast hashing algorithms (XxHash)
- [Tomlyn](https://github.com/xoofx/Tomlyn) – TOML parsing and serialization for Xemu configuration
- [TweenAvalonia](https://github.com/SBUplakankus/tween-avalonia) – programmatic tween animations for Avalonia
- [ZstdSharp.Port](https://github.com/oleg-st/ZstdSharp) – Zstandard compression for .NET

---

## Community & Support

- **Issues & Suggestions:** [GitHub Issues](https://github.com/xenia-manager/xenia-manager/issues)
- **Project Board:** [TODO List](https://github.com/orgs/xenia-manager/projects/2/)
- **Wiki:** [Project Wiki](https://github.com/xenia-manager/xenia-manager/wiki)

---

## License

This project is licensed under the [BSD-3 License](LICENSE).

The bundled `xboxd_final.json` catalog contains original summaries and metadata
authored for this project. Separate upstream Xemu license notices are included
under `LICENSES/xemu-project/` for the corresponding upstream materials.

---

**Thank you for using and supporting Xemu Xenia Manager!**

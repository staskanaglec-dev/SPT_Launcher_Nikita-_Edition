# SPT Tools — NicknameIcon + SPT Launcher

*[Читать на русском](./README.md)*

Source code for two related Escape from Tarkov / SPT projects:

- **[`NicknameIcon/`](./NicknameIcon)** — a client-side BepInEx/IL2CPP/Harmony mod for SPT 5.0.0 (BLEEDINGEDGE, EFT 1.3.5.1, Unity 6000.x): colors/animates the player's in-game nickname (solid color, gradient, or per-letter; Rainbow/Pulse/Wave/Scroll/Sparkle/Glitch/Bounce effects), adds an outline/glow/shadow around the letters, swaps the level/tag icon next to the nickname, and can be fully disabled with a single toggle.
- **[`SPT_Launcher/`](./SPT_Launcher)** — a custom Avalonia (.NET) launcher replacing the stock `SPT_Launcher.exe`: multiple servers and profiles, UI themes, a mods page (on/off toggle + its own settings page for NicknameIcon), FPS diagnostics, tray support, and more.

## Requirements

- **NicknameIcon** only builds and works on **SPT 5.0.0 (BLEEDINGEDGE)** — it uses `UnityEngine.Object.FindObjectsByType` (Unity 2022.2+/6000.x) and that client's specific interop assemblies. It will not run on SPT 4.1.7 (the older track, older Unity) — the launcher itself disables its settings page and shows a warning when version 4.1.7 is selected.
- **SPT_Launcher** builds with the `.NET 9 SDK`: `dotnet publish -c Release -r win-x64 --self-contained false -o publish` (see `publish.bat`).
- **NicknameIcon** builds with the `.NET SDK` (see `build.bat` / `NicknameIcon.csproj`); the output is `NicknameIcon.dll`, placed in `BepInEx/plugins`.

## Structure

```
NicknameIcon/        — mod source (Plugin.cs, .csproj, build.bat)
SPT_Launcher/         — launcher source (src/, assets/, .csproj, publish.bat, its own README.md)
```

See [`SPT_Launcher/README.en.md`](./SPT_Launcher/README.en.md) for launcher details.

## What's new in the installer

- The installer (`installer.nsi` → `Universal_Launcher_Nikita_Edition_Setup.exe`) now asks for an **installation language** at startup: Russian, English, or Simplified Chinese (the language-selection dialog appears right away, before the welcome screen). All wizard text — component names and descriptions for Launcher, BossSense, and NicknameIcon — is translated into all three languages.
- The language chosen during setup is passed on to the launcher itself: on a **fresh** install (no settings file yet), the installer writes the chosen language into `SPT_Launcher.json` once, so the launcher opens in that language on its very first run (English chosen → launcher starts in English; Chinese chosen → starts in Chinese; Russian chosen → starts in Russian, as before). On an upgrade over an already-configured launcher, the installer leaves the language alone — it stays whatever was set in the launcher's own settings.

## License

See [LICENSE](./LICENSE).

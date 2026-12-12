# HitStream

A lightweight, always-on-top **Keys Per Second (KPS)** overlay for Windows built with C# and WPF (.NET 6), designed for mania-style rhythm games (`1K`–`10K`).

---

## Features

- **1K to 10K Support** — Track anywhere from 1 to 10 customizable keys (defaults to `4K`: `D F J K`), with separate keybindings and grid layouts saved per key count.
- **Accurate Rolling KPS** — Measures key presses over a rolling 1-second window while ignoring OS key-repeat events so held long notes only count once.
- **Draggable Grid Layout** — Enter **Edit Layout** mode to drag and swap any key tile or stat (`KPS`, `MAX`, `Total`, `S.MAX`, `S.TOT`) onto a `1x1` grid; the overlay automatically expands or trims to fit.
- **Floating Key Waterfall** — Transparent note bars rise above each key column with a `65ms` tap-vs-hold threshold, customizable height, speed, width, color, and FPS (`15`, `30`, `60`, `120`, `240`, or `Unlimited`).
- **All-Time & Session Stats** — Tracks both **All-Time** (`MAX`, `Total`) and **Session** (`S.MAX`, `S.TOT`) stats with individual visibility toggles and an **Emphasize Total Counter** option.
- **Full Theme & UI Scaling** — Pick any RGB/Hex accent color and card background (`Slate`, `Black`, `Midnight`, `Glass`), plus proportional UI scaling (`0.60x`–`2.50x`).
- **Click-Through Lock & System Tray** — Lock the overlay (`WS_EX_TRANSPARENT`) so clicks pass through to your game, and control everything from the custom dark right-click menu or system tray icon.
- **Discord Rich Presence** — Built-in local Discord IPC integration showing key mode, live/peak KPS, session/all-time hits, elapsed time, and an optional custom icon asset.
- **Debug FPS Counter** — Optional live rendered FPS badge.

---

## Quick Start

### Option 1: Run the Prebuilt Executable
1. Download or run [`publish/HitStream.exe`](publish/HitStream.exe) (requires [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/6.0) on Windows).
2. Right-click the overlay (or the system tray icon) and open **Settings...** to customize key count, keybinds, scale, waterfall, theme, and Discord RPC.
3. Click any key tile while unlocked to rebind it directly (`Esc` cancels).

### Option 2: Run / Build from Source
```powershell
# Run directly
dotnet run

# Build Release
dotnet build -c Release

# Publish single-file executable
dotnet publish -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o publish
```

---

## Using Over Games (osu! / Fullscreen Note)

Windows only composites desktop overlays over **Borderless Windowed** or **Windowed** games (exclusive DirectX fullscreen bypasses the Desktop Window Manager).
- **osu!stable**: *Options → Graphics → Borderless* (or disable *Fullscreen*).
- **osu!lazer**: *Settings → Graphics → Screen Mode → Borderless*.

---

## Discord Rich Presence Setup

1. Create an application at the [Discord Developer Portal](https://discord.com/developers/applications) and copy its **Application ID**.
2. *(Optional)* Upload a square icon under **Rich Presence → Art Assets** and note its asset name.
3. Open **HitStream → Settings... → DISCORD RICH PRESENCE**, paste your **Client ID** (and optional **Icon Key**), and check **Enable Discord RPC** while the Discord desktop app is running.

---

## Releases

All development happens on `main`, with versioned releases tagged as `v*` (e.g., `v1.0.0`) on [GitHub Releases](https://github.com/xls6/HitStream/releases).

---

## License

This project is licensed under the [MIT License](LICENSE).

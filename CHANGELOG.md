# Changelog

## v1.0.0
### Features
- **1K–10K Mania Support**: Track 1 to 10 customizable keys (defaults to 4K: `D F J K`), with separate keybindings and layouts saved per key count.
- **Rolling 1-Second KPS**: High-accuracy KPS tracking that ignores OS key-repeat events so held long notes only count once.
- **Draggable Grid Layout**: Toggle **Edit Layout** to drag and swap any key tile or stat (`KPS`, `MAX`, `Total`, `S.MAX`, `S.TOT`) onto a `1x1` grid; the overlay auto-fits and trims empty edges.
- **Floating Key Waterfall**: Transparent note bars rise above each key column with a `65ms` tap-vs-hold threshold, customizable height, speed, width, color, and FPS (`15`, `30`, `60`, `120`, `240`, or `Unlimited`).
- **All-Time & Session Stats**: Tracks persistent all-time `MAX`/`Total` and session `S.MAX`/`S.TOT` with individual visibility toggles and an **Emphasize Total Counter** option.
- **Full Theme & UI Scaling**: Custom RGB/Hex accent color picker, card themes (`Slate`, `Black`, `Midnight`, `Glass`), proportional UI scaling (`0.60x`–`2.50x`), and custom dark settings UI & context menus.
- **Click-Through Lock & System Tray**: Lock the overlay (`WS_EX_TRANSPARENT`) so clicks pass through to your game, with full control from the system tray icon and screen-bounds clamping.
- **Discord Rich Presence**: Local Discord IPC integration showing key mode, live/peak KPS, session/all-time hits, elapsed time, and optional custom art asset key.
- **Debug FPS Counter**: Optional live rendered FPS badge.

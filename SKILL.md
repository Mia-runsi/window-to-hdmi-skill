---
name: window-to-hdmi
description: Build a local Windows tool that mirrors only selected window(s) to an HDMI-connected display or projector while keeping the rest of the desktop private. Use when the user asks to project or present a single window (隐私投屏, 单窗口投屏, 窗口投到投影仪/HDMI 电视, lightweight alternative to OBS window capture), or wants this capability created on their own PC. Probe the local environment first, confirm a plan with the user, then build, install to a user-chosen directory, and verify what actually works.
---

# Window-to-HDMI: privacy window casting built on this PC

Create a tiny local Windows tool (single exe, no installer, no network) that lists all open windows
with live thumbnails and mirrors the selected one—or several in an auto grid—full-screen onto an
HDMI / extended display using DWM Thumbnail. The rest of the desktop stays private on the main screen.

Reference implementation: `references/reference-src/` (C#, .NET Framework 4.8 WinForms, ~65 KB exe).
It has been verified on one real Windows 11 x64 machine (2880×1800 @150% primary + 2560×1440 extended
display). Other machines, Windows 10, ARM64 and exotic DPI layouts are NOT verified—do not claim they are.

## When to use
- User wants to show only one window (or a few) on a projector / TV via HDMI, while using the main screen.
- User asks for "隐私投屏", "单窗口投屏", "HDMI 窗口投屏", or a lighter alternative to OBS window capture.

## Hard rules
- Work locally. No network downloads, no telemetry, no admin rights, no registry/service installs.
- Ask before writing outside the workspace/install directory. Never overwrite an existing install or
  existing files without explicit confirmation; never touch user source files.
- Do NOT silently change the implementation or swap technology (WGC, Roslyn, `Add-Type`, OBS, AutoHotkey …).
  If the reference build cannot work here, report the reason and propose options; continue only after
  the user agrees. Any adaptation must keep the original reference source intact and be explained as a diff.
- Never weaken security controls (Defender, SmartScreen, ExecutionPolicy). Never claim a build or
  feature was tested on hardware/displays that were not actually exercised.
- `probe` and `build` scripts are `scripts/probe-env.ps1` and `scripts/build.ps1`; run them from this skill folder.

## Workflow
1. **Probe** — run:
   `pwsh -NoProfile -File scripts/probe-env.ps1`
   (If PowerShell 7 is missing, use `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/probe-env.ps1`
   for that process only; do not change machine-wide policy.)
   Read the report: Windows version, OS architecture, .NET Framework `csc.exe` candidates, .NET SDK,
   displays/DPI, install-dir suggestion.
2. **Plan & confirm** — send the user one short message covering:
   - what will be built: single exe (~65 KB), .NET Framework 4.8 WinForms, 100% local, no install/registry/service;
   - where: default `%LOCALAPPDATA%\Programs\WindowRelay`, or the directory the user names;
   - limits: DWM mirror only (pop-up menus / IME candidates may not follow; DRM video may be black;
     minimised source shows a placeholder; the mirrored view is not interactive), the exe is unsigned so
     SmartScreen may warn (More info → Run anyway), and multi-window/HDMI behavior depends on the local setup.
   Wait for the user's confirmation before building/installing.
3. **Build & install** — run:
   `pwsh -NoProfile -File scripts/build.ps1 -InstallDir "<chosen directory>"`
   - `csc.exe` not found: stop and report. Only if a .NET SDK is present, you may (after explaining to the
     user) make a temporary SDK-style project from the same sources — that is an adaptation, not the
     verified path. ARM64 or missing prerequisites: report first, do not guess.
   - Add `-Force` only when the user explicitly agrees to overwrite an existing installation.
4. **Verify** — check `WindowRelay.exe` and `WindowRelay.exe.config` exist in the install directory;
   start the exe, confirm the process stays alive and its main window appears (title `窗口投屏`);
   then close the window. If an extended display exists, optionally let the user try:
   click a window card → confirm `投到` shows the extended display → `开始投屏`. If no second display
   exists, say clearly that real HDMI casting was not exercised on this machine.
5. **Hand off** — tell the user: launch path; steps (click cards to select, `投到` select display,
   `开始投屏` / `停止投屏`, multi-select up to 9, live add/remove while casting); hotkeys
   `Ctrl+Alt+P` (bring control window to front) and `Ctrl+Alt+S` (stop casting); tray menu;
   and the limits from step 2. Keep it short.
6. **Report honestly** — separate what was verified on this machine from what was not.

## References (read when needed)
- `references/reference-src/` — verified C# sources, `app.manifest`, `app.config`, `app.ico`
- `references/design-and-limitations.md` — why DWM Thumbnail, API sketch, boundaries & alternatives
- `references/troubleshooting.md` — probe failures, compile issues, SmartScreen, display quirks

## Out of scope
No installer/auto-update/code-signing, no network or cross-device streaming, no hardware support matrix.
This skill is a recipe + reference implementation; if the user wants something different, adapt after
confirming with them — and never present an adapted build as the verified reference.
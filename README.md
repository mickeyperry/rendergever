# RenderGever

Press a hotkey in After Effects and the Render Queue renders in the background, while you keep working in the same project.

- Renders the queue exactly as you set it up: format, template, range and output path.
- A small window shows the comp, the frame and the time left, then folds into a pill in the corner.
- Pick your own hotkeys. Stop ends only the background render, never the After Effects you work in.
- Uses Adobe's own background renderer (`aerender`). Works offline.

## Install

With [Loadout](https://github.com/mickeyperry/loadout): install RenderGever.

By hand: download `RenderGever.exe` from [Releases](../../releases/latest) and double-click it. No admin needed. It sits in the tray and starts with Windows; you can turn that off in its settings.

Windows may say "Windows protected your PC", because the app isn't code-signed. Click **More info > Run anyway**.

## Use

1. Turn on **Edit > Preferences > Scripting & Expressions > Allow Scripts to Write Files and Access Network** in After Effects.
2. Set up the Render Queue as usual.
3. Press **Ctrl+Alt+Shift+Q** while After Effects is in front.

The render reads the project from disk, so it asks to save first when there are unsaved changes.

## Build

`build.ps1` makes `dist\RenderGever.exe` with the C# compiler that comes with Windows.

## Uninstall

Remove it in Loadout, or in Settings > Apps.

---

Made by [Mickey Perry](https://mickeyperry.github.io). More tools in [Loadout](https://github.com/mickeyperry/loadout).

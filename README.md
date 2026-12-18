# DeskStickyNotes

DeskStickyNotes is a lightweight, open-source desktop sticky notes app for Windows 10/11 x64, inspired by the Windows 7 sticky-note workflow.

Keep a reminder in view, pin an important note, or jump between notes from the keyboard. DeskStickyNotes combines a native WPF paper-style interface, rich text, a compact draggable icon mode, tray management, and local storage without an account.

中文文档: [README.zh-CN.md](README.zh-CN.md)

**Version 0.8.0** groups notes in tabs. Drag a note's title onto another note to put them in one window. Pull a tab out to open it on its own. Local saves retry after a write failure, and damaged data files are preserved for recovery.

[Download the Windows x64 installer](https://github.com/ht7850142/DeskStickyNotes/releases/download/v0.8.0/DeskStickyNotesSetup-0.8.0-runtime.exe) · [Download the portable ZIP](https://github.com/ht7850142/DeskStickyNotes/releases/download/v0.8.0/DeskStickyNotes-portable-0.8.0-win-x64-runtime.zip) · [Changelog](CHANGELOG.md)

- Press `Ctrl+Alt+P` in another app to open your last note on top, with the cursor ready to type. Press it again while editing to unpin.
- Right-click the tray icon and choose **Pin notes by name** to select a note. Use **Pin all notes** or `Ctrl+Alt+Shift+P` to toggle the whole set. Hidden and minimized notes keep their visibility.
- Right-click the title bar, note text, or collapsed icon for the same pin controls. All four global shortcuts can be changed or cleared in Settings. Open **Settings → About** for the project's GitHub repository.

### Group notes in tabs

Grab a note by its title and drag it onto another note. Release when the border lights up to group them in one window. Drop on the desktop to move the note, or press **Esc** during the drag to cancel.

Click a tab to switch notes and drag it left or right to reorder it. Drag a tab or the selected note’s title out of the window to detach it, or onto another note to join that group. Drag the empty part of the title bar to move the whole group.

To save a passage, select the text and drag it into the body of a note.

Inside a note, **Ctrl+T** opens a new tab. **Ctrl+Tab** and **Ctrl+Shift+Tab** switch forward and back. The **+** at the left of the title bar creates an independent note. Groups, order and the selected tab are restored on startup.

![Three notes share one tabbed window in the Chinese interface](docs/images/note-tabs.png)

Open the tabs button in the title bar and choose **Switch tab** to see the notes in this window. A check marks the current tab. The tab menu, right-click menus and toolbar popups share a paper surface and pine-green highlight.

Starting with the **0.8.1 preview**, right-click a tab and choose **Delete this note**. Check the note name, then select **Delete this note** again to confirm. Even empty notes require confirmation. Press **Esc** or select **Cancel** to keep the note.

![The tab menu and its switcher, with a check beside the current note](docs/images/note-menus.png)

## AI-Assisted Development

This project uses AI assistance for implementation, UI iteration, documentation, and packaging. The development specification tracks product behavior and engineering requirements. [Development specification (Chinese)](docs/开发提示词.md)

## Why

Windows 11 Sticky Notes behaves like a regular app window and does not provide the old desktop-widget feeling. DeskStickyNotes focuses on one narrow use case: visible desktop notes that can stay on top when you need them.

- desktop-first note windows
- per-note always-on-top
- compact collapsed icon mode for topmost notes
- tray-managed sticky notes
- lightweight local storage
- portable or installer-based distribution
- simple rich text without a full note-taking platform

## Strengths

- **Visible desktop notes for Windows 11**: notes feel like lightweight desktop objects instead of a full note-taking workspace.
- **Per-note always-on-top**: pin important notes above other windows when you need them to remain visible.
- **Collapsed icon mode**: keep a topmost note available without letting a full note window cover your work area.
- **Tray-managed, taskbar-clean workflow**: normal note windows stay out of the taskbar, while the tray menu handles note creation, visibility, settings, and exit.
- **Local-first and private**: notes are saved as local JSON files under `%AppData%`; there is no account, sync, analytics, or network feature.
- **Small but practical editor**: rich text, todo items, headings, alignment, hyperlinks, compact text slices, colors, adjustable note transparency, and a clean Windows-friendly UI.
- **Portable or installed**: users can choose a small framework-dependent package or a runtime/self-contained package.
- **Open-source and AI-assisted**: the codebase is readable, documented, and includes the original development prompt.

## Best For

- users who miss Windows 7 Sticky Notes on Windows 11
- users who want important notes to stay visible above other windows
- users who want a compact always-on-top reminder icon
- users who want sticky notes without Microsoft account or cloud sync
- users who prefer a tray-managed desktop notes app
- users who want a lightweight open-source Windows sticky notes tool
- developers looking for a small WPF/.NET desktop app example

## Features

- Multiple independent sticky-note windows
- Rename each note by double-clicking its title bar, using its title-bar/icon context menu, or pressing F2; names are saved automatically
- Right-click the tray icon to browse all notes by name and show or hide each note independently
- No taskbar button for normal note windows
- System tray menu: New Note, Show All Notes, Hide All Notes, Settings, Exit
- Double-click tray icon to show existing notes
- Customizable global shortcuts to create a note and cycle through all notes, including hidden, minimized, and collapsed notes
- Auto-save note content, position, size, color, transparency, text color, visibility, and topmost state
- Per-note background opacity with Auto, Dark, and Light text color modes
- Rich text editing: bold, italic, underline, strikethrough, bullets, numbering, todo items, headings, alignment, and hyperlinks
- Turn selected or clipboard text into a compact slice that opens in a full-text preview
- Drag, paste, or choose common text, Markdown, JSON, CSV, log, and source-code files to import them as slices
- Imported text files are local snapshots, so their previews keep working if the originals move or are deleted
- Restore notes on startup
- Per-note always-on-top
- Collapse a note into a small draggable icon
- Resize notes by dragging any edge or corner; custom sizes are saved even for empty notes
- Compact notes down to 300 × 180 with grouped, wrapping tools, current-format indicators, and keyboard access
- Click the title bar to keep editing, drag to move, and use the dedicated collapse button; expansion preserves the saved pin preference
- Empty-note guidance and scrollbars for overflowing content; restore collapsed notes with Enter or Space
- Expanding an icon near a screen edge keeps the note inside that monitor's available work area
- Optional "Keep after Win+D" best-effort behavior
- Light Windows 11-friendly note and settings UI
- Simplified Chinese, Traditional Chinese, English, French, Spanish, Portuguese, and Japanese UI, plus Auto language detection
- Start with Windows through `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
- Local JSON storage under `%AppData%\DeskStickyNotes`

### Global shortcuts

The default shortcuts are `Ctrl+Alt+N` to create a note and `Ctrl+Alt+PageDown` to switch to the next note. Cycling follows note creation order and reveals hidden, minimized, and collapsed notes.

Open **Settings → Global shortcuts**, click a shortcut field, and press the desired combination. Use Ctrl, Alt, or Win with another key; Shift is optional. Clear a field to disable that shortcut, or choose Reset to restore the defaults. Shortcuts pause while a field is recording. Save checks for duplicate or occupied combinations and keeps the previous working shortcuts if a replacement is unavailable.

### Languages

Choose **Auto**, **简体中文**, **繁體中文**, **English**, **Français**, **Español**, **Português**, or **日本語** in **Settings → Desktop & startup → Language**, then save. No restart is needed. Auto uses the Windows UI language, distinguishes Simplified and Traditional Chinese, and falls back to English for unsupported languages.

### Text slices

- Select text in a note and use the document button in the editor toolbar to tuck it into a slice.
- Copy a long passage and choose **Paste clipboard as a text slice**, or press `Ctrl+Shift+V`.
- Drop text files onto the note editor, or choose files from the slice menu, to create clickable file slices.
- Click a slice to read, scroll, wrap, or copy the full text in a separate preview window.
- Each text slice is limited to 2 MB, with an 8 MB text-slice limit per note.

## Download

The release page provides four Windows x64 packages and their SHA-256 checksums. [DeskStickyNotes 0.8.0 on GitHub Releases](https://github.com/ht7850142/DeskStickyNotes/releases/tag/v0.8.0)

| Package | Use when |
| --- | --- |
| `DeskStickyNotesSetup-*-fd.exe` | You already have the .NET 8 Desktop Runtime installed. Small installer. |
| `DeskStickyNotesSetup-*-runtime.exe` | You want an installer that includes the .NET 8 Desktop Runtime. Larger installer. |
| `DeskStickyNotes-portable-*-fd.zip` | You want a portable build and already have the .NET 8 Desktop Runtime. |
| `DeskStickyNotes-portable-*-runtime.zip` | You want a portable build that does not need a separate runtime install. |

Exit the previous version from the tray before upgrading, then install over it. The installer supports a custom install path. Installed and portable builds both keep notes and settings in `%AppData%\DeskStickyNotes`; the portable ZIP does not store notes beside the executable. All four package checksums are listed in the release's SHA-256 manifest.

## First Use

1. Start the app; its icon appears in the notification area, and the first launch creates a note.
2. Type to edit. Use `Ctrl+Alt+N` for another note and `Ctrl+Alt+PageDown` to cycle through notes.
3. Pin a note above other windows, or use its dedicated collapse button to turn it into a draggable reminder. Click the title bar to keep editing, drag to move, and double-click or press F2 to rename.
4. Right-click the tray icon to pin a note by name, pin them all, or change which notes are visible. Open Settings to change the shortcuts.

## Interface Preview

These images show the compiled controls with sample notes.

For release images and distribution channels, see the [publishing guide](docs/PUBLISHING.md).

### Notes, Settings, And Tray

![DeskStickyNotes overview showing a paper-style note, grouped settings, global shortcuts, and tray menu](docs/images/interface-overview.png)

### Note Window

![DeskStickyNotes sticky note window with rich text and todo items](docs/images/note-window.png)

### Customizable Global Shortcuts

![English settings for recording, clearing, and resetting global shortcuts, with the fixed Save/Cancel footer](docs/images/settings-hotkeys-en-US.png)

## Requirements

For users:

- Windows 10/11 x64
- .NET 8 Desktop Runtime, unless using a runtime/self-contained package

For development:

- Windows 10/11
- .NET 8 Desktop SDK
- Inno Setup 6, only needed for installer builds

Install the SDK:

```powershell
winget install Microsoft.DotNet.SDK.8
```

If you use Visual Studio, install the ".NET desktop development" workload.

## Run From Source

```powershell
dotnet run --project .\src\DeskStickyNotes\DeskStickyNotes.csproj
```

The app starts in the system tray. If there are no saved notes, it creates one default note.

If `dotnet` is not recognized but the SDK is installed, restart your IDE or terminal first. You can also run the SDK directly:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' run --project .\src\DeskStickyNotes\DeskStickyNotes.csproj
```

## Build

```powershell
dotnet build -c Release
```

Run the Windows regression checks, including native window stacking, global shortcut registration/conflicts, local storage, and all seven language layouts:

```powershell
dotnet run --project tests/DeskStickyNotes.RegressionTests -c Release
```

## Package

Create a small framework-dependent installer and portable package:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1
```

Create all installer and portable variants:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1 -AllInstallers
```

The script writes two installers, two portable ZIPs, and a SHA-256 manifest to `artifacts/installer/`. Each filename includes the build version.

The packaging script downloads and verifies the Microsoft runtime installer automatically when it is missing:

```text
windowsdesktop-runtime-8.0.31-win-x64.exe
```

This file is ignored by Git because it is a local packaging dependency.

More details: [docs/RELEASE.md](docs/RELEASE.md)

## Data And Privacy

DeskStickyNotes stores notes and settings locally:

```text
%AppData%\DeskStickyNotes\notes.json
%AppData%\DeskStickyNotes\settings.json
```

If a data file contains invalid JSON, the app displays its backup path. The original bytes are kept in the same folder as `notes.json.corrupt-*.bak` or `settings.json.corrupt-*.bak`. If a write fails, the app keeps the pending changes in memory and retries automatically.

There is no account system, sync service, telemetry, analytics, or network feature in the app itself. Note content stays on the local machine unless the user copies or backs it up elsewhere.

## Known Limitations

`Keep after Win+D` is best effort. Windows "Show Desktop" is shell-level behavior, and ordinary app windows cannot perfectly behave like real desktop icons or widgets in every scenario. Always-on-top and collapsed-icon mode are the reliable options when a note must stay visible.

## Project Structure

```text
DeskStickyNotes.sln   Visual Studio / dotnet solution
src/DeskStickyNotes/   WPF app source code
  Models/             Data models and note palette
  Services/           Storage, tray, hotkeys, desktop recovery, startup, and localization
  ViewModels/         MVVM view models and commands
  Views/              WPF windows
  Localization/       Complete resources for seven UI languages
  Themes/             Shared control styles, states, and UI tokens
  Assets/             App icon files
installer/            Inno Setup script and installer image
scripts/              Packaging script
docs/                 Architecture, release guide, development prompt, and images
```

Architecture notes: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

## Contributing

Issues and pull requests are welcome. Please keep the project focused: small, native Windows, tray-managed, local-first sticky notes.

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

MIT License. See [LICENSE](LICENSE).

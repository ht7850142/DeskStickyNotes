# Changelog

All notable changes to DeskStickyNotes are documented here.

The project follows practical semantic versioning while it is pre-1.0. Breaking behavior may still change between minor versions.

## [0.8.1-preview.1] - 2026-12-15

- Right-click a tab to delete that note. Both the Tabs and More menus ask for confirmation even for empty notes. The dialog shows the note name and puts focus on Cancel.

## [0.8.0] - 2026-12-12

- Drag a note title onto another note to group them in tabs. Drag tabs to reorder them or move them out into independent windows. Press Ctrl+T to add a tab and Ctrl+Tab or Ctrl+Shift+Tab to switch. Reopening the app restores groups, tab order, and the selected note.
- Drag selected text into a note to capture it alongside existing content. Undo removes the insertion in one step.
- Use matching paper-style tab menus, context menus, settings panels, and dialogs. The tray explains when clicking an entry will switch to another tab.
- Keep edits in memory and retry when saving fails. Preserve damaged local data files at startup, show their backup paths, and repair duplicate note IDs while retaining each note's content.

## [0.8.0-preview.4] - 2026-12-12

- Keep edits in memory and retry when local storage cannot be written. Preserve damaged data files and show where to find them at startup.
- Repair duplicate note IDs on load so each note keeps its own content and editor.
- Clarify the tray action for inactive tabs and support detaching from groups that have no open window.
- Verify desktop recovery through the note windows’ own activation and stacking messages. Share the runtime version between the packaging script and installer.

## [0.8.0-preview.3] - 2026-12-11

- The tab menu, note and attachment menus, toolbar popups, tooltips and settings dropdown now share a paper surface and pine-green selection. The current tab has a checkmark, shortcuts stay visible, and long menus scroll.
- Text fields, link and rename dialogs, text slice previews and confirmation prompts follow the same theme as Settings. The delete prompt identifies the note and opens with Cancel focused.
- Drag a note's title onto another note and release when the border lights up to group them in one window. Drag a tab to reorder it or pull it out to open a separate window. The Tabs menu also offers grouping and detaching.
- Use Ctrl+T to add a tab and Ctrl+Tab or Ctrl+Shift+Tab to switch. Each note keeps its editor, colour and pin preference. Groups, tab order and the selected note are restored on startup.

## [0.7.1] - 2026-11-27

- Open the project's GitHub repository from **Settings → About**. The address stays visible beside the app version as you scroll through settings.

## [0.7.0] - 2026-11-27

- Pin a note by name or pin and unpin all notes from the tray. The title bar, editor, and collapsed icon also have pin actions. Bulk changes preserve hidden, minimized, and collapsed states.
- Press Ctrl+Alt+P from another app to pin and edit your last note. In the active note the same shortcut toggles its pin. Ctrl+Alt+Shift+P toggles all notes. Both shortcuts can be changed or disabled in Settings.
- Pinned notes show an upright pin and a localized label. Formatting groups have separators and distinct list and checklist icons.

## [0.6.1] - 2026-11-08

- Replaced system-style scrollbar rails and arrows with slim rounded grips across notes, settings, and text-slice previews. The visible grip grows from 4 to 6 DIPs on hover/drag while retaining a stable 16-DIP pointer target.
- Note scrollbars follow the selected text color, including translucent notes with light text. High-contrast mode uses a fully opaque grip.
- Preserved native track paging, proportional thumb dragging, mouse-wheel scrolling, editor selection, and automatic hiding when content fits. Text previews retain horizontal scrolling and hide it when wrapping is enabled.
- Added native scrolling regression checks and a sample-only before/after renderer.
- Updated the maintained development specification, bilingual introduction and usage guide, interface previews, and contribution documentation for the 0.6.0 feature set.
- Added a reusable 0.6.0 press kit with bilingual launch graphics, high-resolution sample UI renders, editable composition/export sources, and a researched publishing guide with ready-to-edit drafts.

## [0.6.0] - 2026-11-06

- Added customizable global shortcuts for creating a note and cycling through notes, including hidden, minimized, and collapsed notes. Defaults are Ctrl+Alt+N and Ctrl+Alt+PageDown.
- Added keyboard shortcut recording, clear/disable and reset actions, duplicate detection, and native registration conflict messages. Replacing shortcuts preserves the previous working bindings if a new combination is unavailable.
- Added complete French, Spanish, Portuguese, Japanese, and Traditional Chinese interfaces, including tray actions, settings, editor hints, and dialogs.
- Added regional system-language detection, language-appropriate UI fonts, and live language switching without restarting.
- Added regression coverage for shortcut transactions, native RegisterHotKey conflicts and callbacks, note navigation, settings migration, all translation keys, and localized settings layouts.

## [0.5.0] - 2026-11-06

- Rebuilt settings with grouped sections, selectable color chips, live appearance previews, consistent switches/sliders, a scrollable body, and a fixed Save/Cancel footer.
- Added a shared editable vector app mark and dedicated multi-resolution notification-area icons, plus a styled tray menu with note counts, action icons, and direct per-note visibility toggles.
- Reduced note-title-bar clutter with a More menu for rename/minimize/delete, kept formatting tools on one row at the default width, and refined the bottom-right resize grip.
- Fixed overlapping notes flickering on the desktop: one application-level coordinator restores notes in activation order, coalesces shell notifications, and bounds retries instead of repeatedly raising every note.
- Desktop recovery preserves normal/topmost bands and keyboard focus, and excludes intentionally hidden or taskbar-minimized notes.
- Collapsing to a floating icon no longer permanently enables the note's saved always-on-top preference.
- Refined paper colors, grouped formatting tools, vector action icons, pin feedback, keyboard focus, and accessible control names. Added current-format indicators, an empty-note hint, and a visible scrollbar for long notes.
- Clicking the title bar keeps the note open; drag to move, double-click or press F2 to rename, and use the dedicated collapse button to fold the note.
- Added desktop-recovery policy and native-window regression coverage, plus reproducible WPF preview rendering with sample content.

## [0.4.0] - 2026-10-05

- Fixed note resizing with drag handles on all four edges and corners, including transparent borderless windows.
- Preserve manually resized notes, including empty notes, when saving and restarting.
- Keep notes inside the current monitor's work area when expanding a collapsed icon, including high-DPI displays.
- Added compact text slices that preserve full pasted text behind a clickable preview.
- Added drag-and-drop, clipboard-file paste, and file-picker import for common text, Markdown, data, log, and source-code files.
- Text files are imported as local snapshots with encoding, binary-content, per-file, and per-note size safeguards.
- Added independent note names with title-bar/icon context menus and an F2 shortcut; names persist across restarts.
- Added a tray note list with live names, visible/hidden indicators, and per-note Show/Hide actions.
- Added compact 300 × 180 minimum sizing with a wrapping toolbar that keeps editing tools accessible.
- Keep edge icons anchored through repeated expansion and collapse.
- Fit restored notes to the work area at startup and after display or DPI changes.
- Added Enter/Space restoration for collapsed notes and Escape dismissal for editor flyouts.
- Removed forced synchronous layout on every resize movement.
- Added Windows regression checks for sizing, names, persistence, compact layouts, text encodings, and snapshots.
- Updated runtime packages to .NET Desktop Runtime 8.0.31 with verified downloads and SHA-256 release checksums.

## [0.3.0] - 2026-07-20

- Added per-note background opacity from 30% to 100% without fading text, controls, or images.
- Added Auto, Dark, and Light note text color modes with contrast-aware link colors.
- Preserved the existing opaque appearance for notes created by earlier versions.

## [0.2.9] - 2026-07-16

- Fixed maximized notes so dragging the title bar restores the previous window size.
- Preserved normal window bounds when collapsing a maximized note into an icon.

## [0.2.8] - 2026-07-10

- Automatically fit pasted screenshots to the available note width.
- Added edge and corner drag resizing, Ctrl + mouse wheel resizing, and a right-click size menu for images.
- Persist embedded images with rich note content while retaining compatibility with existing text notes.

## [0.2.7] - 2026-07-08

- Fixed hyperlink dialog spacing so the URL field is not clipped by the action buttons.
- Added a clear disabled state for primary buttons.

## [0.2.6] - 2026-07-08

- Made hyperlink insertion clearer by requiring both display text and link address.
- Enlarged the hyperlink dialog and added explanatory copy in English and Simplified Chinese.

## [0.2.5] - 2026-07-08

- Changed tray icon double-click to show existing notes instead of creating a new note.
- Updated the topmost button to use one pin icon with normal and inverted states.
- Hidden the editor scrollbar during normal note editing.

## [0.2.4] - 2026-07-08

- Removed debug symbol files from public release packages.
- Disabled Release build debug symbols to reduce local path exposure in distributed artifacts.

## [0.2.3] - 2026-07-08

- Added a runtime guard that prevents empty notes from saving oversized heights.
- Applied the initial note size explicitly when creating note windows.

## [0.2.2] - 2026-07-08

- Reduced the default new-note height to the compact minimum.
- Compact oversized empty restored notes so first launch after upgrade does not show a huge blank note.

## [0.2.1] - 2026-07-08

- Made newly created notes smaller by default.
- Added a title-bar `+` button for creating a new note from any note window.

## [0.2] - 2026-07-08

- Prepared the project for an open-source release.
- Added English and Simplified Chinese README files, contribution guide, security policy, release guide, architecture notes, changelog, license, and GitHub issue/PR templates.
- Hardened `.gitignore` for build outputs, local runtime installers, secrets, certificates, and publish credentials.

## [0.1.12] - 2026-07-08

- Replaced system-style editor flyouts with custom note-themed popup menus.
- Unified heading and color picker flyout styling.

## [0.1.11] - 2026-07-08

- Improved collapsed-note icon mode so it renders without the sticky-note background panel.

## [0.1.10] - 2026-07-08

- Made collapsed-note icons draggable.
- Preserved the expanded note size while moving the collapsed icon.

## [0.1.9] - 2026-07-08

- Added collapse-to-icon behavior for notes.
- Improved topmost behavior for compact desktop workflows.

## [0.1.0] - 2026-07-08

- Initial public-ready app foundation.
- Added tray-managed sticky notes, local storage, settings, localization, rich text editing, startup support, installers, and portable packages.

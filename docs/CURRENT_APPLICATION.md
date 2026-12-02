# Current Application

A living summary of what the code does today. `pagemerge-spec.md` is the authoritative spec
(working title "PageMerge"); this file describes what was actually built from it, and where it
went further. Rewritten from the source on 2 October 2026.

## Status

| Version | State |
|---|---|
| 1.0.0 | In the Microsoft Store since 1 September 2026 (Store ID `9NF364X93V6L`) |
| 1.0.1 | In the Store since 1 October 2026: fixes listed in `RELEASE_NOTES.md` |
| 1.0.2 | Never released: held back so the About list would ship with all four apps, then folded into 1.0.3 |
| 1.0.3 | In the Store since 21 November 2026: adopts Bureau.Common (shared About dialog with cross-promotion, rating prompt, title-bar theming, message bar, Help window), plus the fixes in `RELEASE_NOTES.md` |

Version numbers live in `Directory.Build.props` and `Package.appxmanifest` and must be bumped
together.

## Overview

ClickTo: PDF (code name ClickToPDF; Img2PDF until 2026-11-21) turns images into one PDF.
1. The user selects images or a folder in File Explorer and right-clicks **Combine to PDF**
   (**Convert to PDF** for a single item).
2. A WinUI window shows every page as a thumbnail. The user can reorder, rotate, remove, sort,
   preview and undo.
3. **Save** writes the PDF with the chosen page size, margins, quality and options.

Everything runs locally. There is no network code, no telemetry and no updater.

## Architecture

Five projects in `ClickToPDF.sln`, plus one submodule:

| Project | Role |
|---|---|
| `ClickToPDF.ShellExtension` | Native C++ (WRL) `IExplorerCommand`. Decides menu visibility and launches the app. |
| `ClickToPDF.App` | C# / .NET 8 / WinUI 3 window. The UI, page state, save flow. |
| `ClickToPDF.Core` | UI-free engine: image inspection, page layout, OCR, PDF composition. |
| `ClickToPDF.Cli` | Console front end to Core. A dev tool for checking PDF output and size; not shipped. |
| `ClickToPDF.Package` | wapproj that builds the MSIX. Registers the shell extension through the manifest. |
| `external/Bureau.Common` | Git submodule of chrome shared across ClickTo apps (see below). |

### Launch handshake (shell extension → app)

- **`GetState`** shows the command if at least one selected item is a supported image or a
  folder. It never scans folder contents, so it stays fast for huge selections.
- **`Invoke`** works out the file list:
  - Folders expand one level deep (not recursive).
  - Supported files go into `{guid}.list`, one path per line, UTF-8, in the package's own
    TempState when packaged (so uninstall removes it) or `%LOCALAPPDATA%\Temp\Img2PDF\` when
    unpackaged.
  - Unsupported names go into a matching `.skipped` file.
  - The app is started with `--list <file> [--skipped <file>]`; paths are never put on the
    command line.
- **Starting the app:** when packaged, it is activated by AUMID, because a packaged full-trust
  exe can't be started with `ShellExecute`. When unpackaged (dev loop), `ShellExecute` is used
  on the exe found next to the DLL.
- **The app** (`App.OnLaunched`) reads both files and deletes them. A bare folder path argument
  also works, as a manual dev shortcut.

### Supported formats

`.jpg .jpeg .png .heic .heif .tif .tiff .bmp .webp .gif`, all decoded through WIC.
- **Two copies of the list:** `SupportedExtensions.h` (C++) and
  `MainViewModel.SupportedExtensions` (C#). `SupportedExtensionsSyncTests` fails if they drift
  apart.
- **HEIC/HEIF and WEBP** need Store codecs on many machines. A missing codec gives that page
  an error tile naming what to install, with a Store link (`CodecFixLinks`).

### The window (`MainWindow` + `MainViewModel`)

- **Grid of `PageItem` tiles.**
  - Thumbnails decode at most 4 at a time.
  - The embedded EXIF thumbnail is used when it is at least 320 px; otherwise the image is
    decoded at a smaller size.
  - EXIF rotation is applied as the tile's starting rotation.
- **Loading order and sorting.**
  - Pages load in natural filename order (IMG_2 before IMG_10).
  - Sort can change it to date taken or date modified, or reverse it.
  - The last sort choice is remembered and re-applied after loading.
- **Editing.** Drag to reorder; rotate; remove; Ctrl+←/→ moves the selection; R rotates
  clockwise (Shift+R anticlockwise); Delete removes; Ctrl+A selects all.
  - Ctrl+Z undoes, up to 20 steps (`UndoStack`), with focus anywhere in the window except a
    text box (`RootGrid_KeyDown`). Each sort, append, drag or multi-page edit is one step. A
    drag is recorded by comparing the order at `DragItemsStarting` and `DragItemsCompleted`,
    because GridView reorders by remove-and-insert, not `Move`.
- **Preview.** Double-click or the preview button opens a full-size overlay. ←/→ steps through
  pages and Esc closes it.
- **Adding images.** Drag-and-drop or the round **+** button (Bureau.Common `AddButton`) add to
  the current set as one undoable step. The empty state offers a file picker.
  - A dropped folder adds its supported images one level deep, like the right-click menu: its
    other files are reported as skipped, subfolders are ignored, and a folder with no image
    directly inside is skipped by name (`ImagesToAdd`).
  - An image already in the set (same full path, ignoring case) isn't added again; the skipped
    row says "already added".
- **Messages.** Saved, skipped and error messages all go in Bureau.Common's `MessageBar`,
  floating over the bottom of the grid, one row per kind ("skipped", "saved", "error"). The +
  rises above it. Skipped wording is in `SkippedMessage` ("Skipped notes.txt", "2 files
  skipped: …").
- **Save.**
  - Enter anywhere in the window saves.
  - Save is disabled while pages are still loading, because their EXIF rotation may not be
    applied yet.
  - The suggested name is `Scan_yyyy-MM-dd.pdf`, made unique if the source folder already has
    one. It is deliberately not named after the folder (see `SaveFileNaming`).
  - A progress bar with Cancel appears above 10 pages.
  - While saving (`MainViewModel.IsSaving`), Save, Undo, Sort, +, drops, drag-reorder, tile and
    preview rotate/remove and the options are disabled (`CanEdit`), and the view model ignores
    the keyboard edits. Cancel stays usable.
  - The PDF is written to a sibling temp file and moved over the target only when complete, so
    a cancelled or failed save never damages an existing PDF.
  - Error tiles are left out and reported as skipped.
- **Closing** with unsaved changes asks Save / Don't save / Cancel.
- **Help.** The **?** button beside About and F1 open Bureau.Common's Help window. F1 is a
  `KeyboardAccelerator` on `RootGrid`, so it works with focus in the grid and over the preview
  overlay. The 12 topics are `Help<Key>Title`/`Help<Key>Body` strings in the app's resw, listed
  in `HelpTopicKeys`; the Keyboard shortcuts topic is a `keys | action` table.
- **Window title** shows the source folder name first, so several windows can be told apart.
- **Unexpected errors** are logged, and an error row is shown; the app keeps running
  (`App.OnUnhandledException`).

### PDF composition (`ClickToPDF.Core`)

**Layout** (`PageLayout`, used by `PdfComposer`):
- **Page sizes:** A4, Letter, or Match image (pixel size at 300 DPI).
- **Margins:** none, 5 mm or 10 mm.
- **Orientation:** auto or forced portrait.
- **Placement:** each image is fitted and centred, never cropped.

**Quality:**

| Setting | What is embedded |
|---|---|
| Original + JPEG source | Original bytes, untouched (JPEG passthrough, spec §4.3) |
| Original + anything else (or greyscale) | Lossless PNG at native resolution |
| High / Medium / Small | JPEG at 300 / 200 / 150 DPI, quality 0.85 |

**Rotation** is always a PDF graphics transform, never a change to the pixels; that is what
keeps passthrough byte-identical. Mirrored EXIF orientations (2, 4, 5, 7) are treated as
unrotated.

**Searchable and Deskew:**
- Both use Windows OCR (`Windows.Media.Ocr`), run once per page.
- **Searchable** draws each word as near-invisible text (alpha 0.0001, not 0), scaled to the
  word's box.
- **Deskew** rotates the page content by the detected text angle and scales it down so it
  still fits.
- **Failure handling:** without an OCR language pack both silently do nothing; a page that
  fails OCR just gets no text layer.

**Metadata:** `/Producer` is `ClickTo: PDF`, and the title is the output file name.

### Shared chrome: Bureau.Common

From 1.0.3, the About dialog, "More from The Bureau of Stuff" list, Store rating prompt,
title-bar dark mode, surface palette, `IconButtonStyle`, the message bar, the + button and the
Help window come from the submodule. The app
supplies its product name, description, log folder and third-party notices.
- **Rating prompt:** it is only offered after a save the user started, with no error earlier
  in the session (`MainViewModel.HasErrorsThisSession`): a failed save, nothing to save, an
  unexpected error or an image that couldn't be opened. A skipped unsupported file or an
  "already added" skip doesn't count. It is offered at most once per install, and never when
  unpackaged.
- **Changes:** make them in the Bureau.Common repo, then move the pin here (see `CLAUDE.md`).

### Local data

Both live in `AppDataFolders.LocalRoot`. When packaged, that is the package's own LocalState,
which Windows deletes on uninstall. When unpackaged (dev loop), it is the plain
`%LOCALAPPDATA%\ClickTo PDF\`. Packaged writes to raw `%LOCALAPPDATA%` are not redirected, so
1.0.0 and 1.0.1 left that folder behind after an uninstall. From 1.0.3 the first packaged launch
moves the old `settings.json` across and deletes the old folder, logs included. It also deletes
`%LOCALAPPDATA%\Temp\Img2PDF\`, where the shell extension wrote its file lists before 1.0.3.
- **`settings.json`:** zoom level and last sort order. A missing or corrupt file gives defaults.
- **`logs\yyyy-MM-dd.log`:** errors and per-file load warnings. The newest 14 files are kept.
  It is never sent anywhere; About → Open logs folder opens it.

## Key Files

| File | What it holds |
|---|---|
| `src/ClickToPDF.ShellExtension/ExplorerCommand.cpp` | Menu title/visibility, folder expansion, temp-file handshake, activation |
| `src/ClickToPDF.App/App.xaml.cs` | Launch arguments, unhandled-exception handling |
| `src/ClickToPDF.App/MainWindow.xaml(.cs)` | Layout, keyboard, drag-drop, preview, save and close flows, About wiring |
| `src/ClickToPDF.App/HelpTopicKeys.cs` | The Help topics, in order; their text is in `Strings/en-us/Resources.resw` |
| `src/ClickToPDF.App/ViewModels/MainViewModel.cs` | Page collection, loading, sort, undo, unsaved-change tracking, save |
| `src/ClickToPDF.App/ViewModels/PageItem.cs` | One tile: path, rotation, thumbnail, error state |
| `src/ClickToPDF.Core/Pdf/PdfComposer.cs` | The PDF writer: passthrough/lossless/resample paths, OCR layer, deskew |
| `src/ClickToPDF.Core/Layout/PageLayout.cs` | Page size, margins, orientation, fit-and-centre maths |
| `src/ClickToPDF.Package/Package.appxmanifest` | Identity, COM surrogate + context-menu registration, runtime dependency |
| `tests/` | xunit: Core 34 tests (layout, OCR mapping, deskew scale), App 25 (settings, undo, sort, naming, codec links, extension-list sync) |

## External Dependencies

- **PDFsharp 6.2.4** (MIT): PDF writing. JPEG passthrough is verified, not assumed.
- **CommunityToolkit.Mvvm 8.4.2** (MIT): observable properties.
- **Windows App SDK 2.3.1**, framework-dependent: the manifest depends on
  `Microsoft.WindowsAppRuntime.2`. Bureau.Common must use the same version.
- **WIL** (MIT): in the shell extension.
- **WinRT APIs:** `BitmapDecoder`/`BitmapEncoder` (WIC) for images, `Windows.Media.Ocr` for
  OCR.
- **Bureau.Common** (submodule, [public](https://github.com/The-Bureau-of-Stuff/Bureau.Common)):
  see above.
- **Avoided on purpose:** System.Drawing.Common and ImageSharp (spec §3.2).

## Known Issues / Constraints

- **Never modify, move or delete the user's source images.** The app only reads them.
- **No network calls.** The app is `runFullTrust`, so a missing `internetClient` capability
  proves nothing. The guarantee is that the code contains no networking APIs.
- **The shell extension must never throw** (it would destabilise Explorer).
- **Backlog:** `pagemerge-spec.md` §8 is the backlog. Still open there: auto-crop, blank-page
  detection, duplex interleave, save presets, PDF-page import. PDF-page import is planned for
  the next release.
- **Acceptance criteria:** `pagemerge-spec.md` §7.

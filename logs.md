# Development & Verification Logs

## Phase 1 — .NET 8 Migration, GRBL Output, Machine Profile, & G-Code Simulator
**Date:** 2026-12-19
**Status:** Built & unit-tested (NOT tested on physical hardware)

### Changes Implemented
- **Build & Migration**:
  - Migrated `3DWriter/3DWriter.csproj` from `.NET Framework 4.5.2` to `.NET 8.0` WinForms (`net8.0-windows`, `SupportedOSPlatformVersion=7.0`), preserving the original 3-column UI layout and copying `3DWriter/fonts/**` untouched to the output directory.
  - Added project-local `nuget.config` pointing to `https://api.nuget.org/v3/index.json` and added xUnit test project `3DWriter.Tests/3DWriter.Tests.csproj` to `3DWriter.sln`.
- **Machine Profile & JSON Persistence**:
  - Replaced `Properties.Settings.Default` with human-readable JSON files next to the executable: `machine_profile.json` (`MachineProfile.cs`) and `app_settings.json` (`AppSettings.cs`).
  - Added `MachineProfileForm.cs` (`Settings > Machine Profile...` and `Machine Profile...` button) with user-editable placeholder defaults:
    - Max drawing area: `240 x 300 mm`
    - Default page size: `210 x 297 mm` (A4)
    - Pen Up command: `M3 S300` (unverified placeholder)
    - Pen Down command: `M3 S650` (unverified placeholder)
    - Pen move wait: `0.3` s (`G4 P0.3`)
    - Axis options: `Invert X`, `Invert Y`, `Swap X/Y` (all `false` by default)
    - Default speeds: Travel `120 mm/s`, Draw `50 mm/s`, Collinear merge tolerance `0.05 mm`
  - Added first-run warning dialog on `Form1_Shown` reminding the user that machine defaults are unverified and to run a Dry run first.
- **GRBL G-Code Generator (`Core/GCodeGenerator.cs`, `Core/HersheyFont.cs`, `Core/StrokeSimplifier.cs`)**:
  - Removed `G28` homing, `Home X/Y/Z` checkboxes, 3D-printer Z-height pen moves, and all laser/heater/fan M-codes (`M452`, `M3 S255`, `M3 S0`, `M5 S0`, `M18`, `zspeed`).
  - Emits GRBL header (`G21`, `G90`, `G92 X0 Y0`, initial pen up + dwell) and footer (pen up + dwell, `G0 X0 Y0 F...`, `M2`).
  - Converts UI speeds (`mm/sec`) to GRBL feed rates (`mm/min`, `F`) and enforces `CultureInfo.InvariantCulture` (decimal point `.`, never `,`) everywhere.
  - Chains connected Hershey segments into continuous polylines and applies Ramer-Douglas-Peucker collinear point merging (`StrokeSimplifier.SimplifyPolyline`).
  - Enforces strict bounds checking against both page bounds and `240 x 300 mm` machine bounds, refusing to generate G-code and reporting the offending line number and character.
  - Preserved Dry run mode (pen is never lowered; `PenDownCommand` is never emitted).
  - Added `Calibration Page` button generating an origin `(0, 0)` corner cross, margin rectangle, and test line of text.
- **G-Code Simulator (`Core/GCodeSimulator.cs`, `GCodeSimulatorForm.cs`)**:
  - Parses generated `.gcode` text directly (or any `.gcode` file loaded via `Load .gcode File...`) to render pen-down ink paths, faint pen-up travel moves, page outline, and `(0, 0)` origin crosshair with a move-by-move scrubber.
  - Computes total path length, pen-down length, pen-up travel length, pen lift count, pen down count, estimated runtime (including `G4` dwells), coordinate range, and `M2` completion check.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore --verbosity normal`:
  - **Build:** `0 Warning(s)`, `0 Error(s)`
  - **Tests:** `14/14 Passed` (`GCodeGeneratorTests` + `GCodeSimulatorAndProfileTests`), including locale decimal invariance (`de-DE`), dry-run pen suppression, bounds-check line/char reporting, axis invert/swap, collinear reduction on `cursive.cmf`, calibration page bounds, and G-code simulator round-trip verification.
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Phases 2 & 3 — Pages, Presets, Variation, Import, & Character Filter
**Date:** 2026-12-19
**Status:** Built & unit-tested (NOT tested on physical hardware)

### Changes Implemented
- **Phase 2 — Pages, Presets, Pagination, & Variation**:
  - Added `Core/PagePreset.cs` (`PagePreset` & `PagePresetStore`) storing named presets as JSON under `presets/` separately from `machine_profile.json`, pre-seeded with `Default A4` and `A4 ruled notebook`, and persisted `LastPresetName` in `app_settings.json`.
  - Added `Core/HandwritingVariation.cs` for deterministic per-letter position, size, slant, and baseline jitter controlled by a variation slider (`0–100%`) and fixed integer seed.
  - Added `Core/TextLayoutEngine.cs` for automatic word-wrapping to printable page width (preserving source line/column metadata for bounds errors), ruled line pitch override, and multi-page pagination.
  - Extended `Core/GCodeGenerator.cs` with `GeneratePages(...)` supporting separate per-page `.gcode` files (`page1.gcode`, `page2.gcode`, ...) and a combined single-file export with `M0` paper-swap pauses and `G92 X0 Y0` reset between pages.
  - Extended `Core/GCodeSimulator.cs` to track `M0` `PagePauseCount`.
  - Updated `Form1.cs` & `Form1.Designer.cs` with page size presets (`A4`, `A5`, `Letter`, `Custom`), L/R/T/B margins, line gap/ruled pitch, preset Save/Delete controls, `Page 1 of N` navigation (`< Prev` / `Next >`), page outline/margin/ruled-line preview rendering, and variation slider + seed input.
- **Phase 3 — Document Import & Character Filter**:
  - Added NuGet packages `DocumentFormat.OpenXml` (`3.1.1`) and `PdfPig` (`0.1.16`).
  - Added `Core/DocumentImporter.cs` for `.txt`, `.docx`, and `.pdf` extraction via `File > Open` (`Ctrl+O`), with an explicit message for PDFs lacking an extractable text layer (no OCR yet).
  - Added `Core/CharacterFilter.cs` to always filter emojis, Greek letters, and characters unsupported by the selected Hershey font, reporting exact category counts.
  - Switched input control in `Form1` to `RichTextBox` to highlight skipped characters in red, display the skipped-character report label, and provide a `Remove Skipped` button.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore -v minimal`:
  - **Build:** `0 Warning(s)`, `0 Error(s)`
  - **Tests:** `21/21 Passed` (including new `Phase2And3Tests`: word-wrap & pagination, ruled line pitch, deterministic seeded handwriting variation, multi-page `M0` G-code simulation, preset JSON CRUD, character filter skip counts/categories, and `.txt`/`.docx`/missing-file import).
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Phases 4 & 5 — Live Preview, Tables, & Equations
**Date:** 2026-12-19
**Status:** Built & unit-tested (NOT tested on physical hardware)

### Changes Implemented
- **Phase 4 — Debounced Async Live Preview**:
  - Added a `300 ms` `System.Windows.Forms.Timer` in `Form1.cs` triggered by text edits, font changes, scale/variation sliders, seed, margins, page size, line gap/ruled pitch, letter spacing, magnification, and table/equation toggles.
  - Offloaded `TextLayoutEngine.LayoutText(...)` and bitmap rendering (`RenderPreviewBitmapOffscreen(...)`) to `Task.Run(...)` with a monotonic `_previewVersion` counter so stale renders are discarded and the UI remains responsive on long text.
  - Guarded `RichTextBox` skipped-character highlighting with `_applyingHighlight` to avoid `TextChanged` feedback loops.
- **Phase 5 — Optional Tables & Linear Equations**:
  - Extended `Core/DocumentImporter.cs` with `DocumentTable` extraction for `.docx` tables (anchored to their line index) while keeping PDF tables as plain text.
  - Added `Core/EquationParser.cs` supporting simple linear equations with superscripts/subscripts (`^`, `_`, `^(...)`, `_(...)`, and Unicode superscripts/subscripts), plus `[EQ]` marker substitution when disabled.
  - Extended `Core/TextLayoutEngine.cs` to draw DOCX table grid lines and wrapped cell text when `DrawTables` is enabled, and raised/lowered scaled script runs when `DrawEquations` is enabled. Greek letters remain strictly filtered in plain text, tables, and equations.
  - Added `Draw tables` and `Draw equations` checkboxes to `Form1` and persisted them in `app_settings.json` and `PagePreset` JSON files.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore -v minimal`: **0 Warning(s), 0 Error(s), 25/25 Passed** (added `Phase4And5Tests`: equation parser superscripts/subscripts & Greek filtering, Unicode scripts & `[EQ]` marker, layout rendering raised superscript vs. disabled marker, and DOCX table grid/cell extraction with Greek filtering).
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Cleanup & Documentation Pass
**Date:** 2026-12-19
**Status:** Complete — `0` warnings, `0` errors, `25/25` unit tests passed (NOT tested on physical hardware)

### Changes Implemented
- Removed **297** stale tracked upstream artifacts from git (`.vs/`, `3DWriter/bin/`, `3DWriter/obj/`, `3DWriter/publish/`, `3DWriter/3DWriter.csproj.user`, `3DWriter/3DWriter_TemporaryKey.pfx`, `3DWriter/App.config`, `3DWriter/Properties/Settings.settings`, `3DWriter/Properties/Settings.Designer.cs`). All font files under `3DWriter/fonts/` were left untouched.
- Removed obsolete `<Compile Remove>` / `<None Remove>` entries from `3DWriter/3DWriter.csproj`.
- Removed unused `using` directives in `Core/CharacterFilter.cs` and `Core/TextLayoutEngine.cs`.
- Updated `.gitignore` to ignore `publish/`, `presets/`, `machine_profile.json`, and `app_settings.json`.
- Refreshed `AGENT.md` and `README.md` to reflect the final clean repository layout, all 5 completed phases, commands, and safety checklist.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore -v minimal`: **0 Warning(s), 0 Error(s), 25/25 Passed**.
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Repo Hygiene & Remote Fix
**Date:** 2026-12-19
**Status:** Complete (no code changes; local & git hygiene only)

### Changes Implemented
- Deleted stale local `3DWriter/publish/`, `3DWriter/bin/Debug/app.publish/`, and `.vs/` directories so the outdated `1.4.0.0` ClickOnce `setup.exe` cannot be distributed by mistake.
- Renamed git remotes so plain `git push` always targets the fork:
  - `origin` → `https://github.com/MSN-2007/Writer-.git`
  - `upstream` → `https://github.com/boy1dr/3DWriter.git`
- Set `main` to track `origin/main` and deleted the stale local `master` branch (`2dbe7c1`).

### Remaining Risk
- **No physical hardware testing yet:** `M3 S300`, `M3 S650`, `G4 P0.3`, `240 x 300 mm` limits, and axis directions remain unverified placeholders. Always run with **Dry run** enabled first.

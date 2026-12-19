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

---

## Pre-Hardware Hardening & Audit Fixes
**Date:** 2026-12-19
**Status:** Built & unit-tested — `35/35` tests passed (NOT tested on physical hardware)

### Changes Implemented
1. **Axis Inversion & Swap Bounds (`Core/GCodeGenerator.cs`, `GCodeGeneratorTests.cs`)**:
   - Fixed `CheckBounds` and `GenerateFromPolylines` so `SwapXY` swaps machine limits (`240 x 300 mm`), and `InvertX` / `InvertY` validate negated machine coordinates against `[-MaxMachine, 0]` instead of `[0, MaxMachine]`.
   - Added dedicated `InvertX`-only, `InvertY`-only, `SwapXY`-only (landscape pass + portrait reject), and combined axis tests.
2. **Equation / Underscore Detection (`Core/EquationParser.cs`, `HardeningTests.cs`)**:
   - Replaced naive underscore check with `IsEquationOperatorAt(...)` so plain-text snake_case identifiers (`my_file_name`, `MAX_VALUE`, `test_1`, `a_b_c`) are never misparsed as subscripts or replaced by `[EQ]`, while math subscripts (`x_1`, `x_i`, `a_(n+1)`) continue to work.
3. **Imported Table Lifecycle & Multi-Line DOCX Anchors (`Form1.cs`, `Core/DocumentImporter.cs`, `Core/TextLayoutEngine.cs`)**:
   - Cleared `_importedTables` on manual text edits, `Remove Skipped`, and `Reset defaults`.
   - Flattened newlines in the plain-text preview line of DOCX tables while preserving `\n` inside `DocumentTable.Rows` cells so `AnchorLineIndex` stays exact for multi-line cells and multiple tables.
4. **Validation, Tall-Table Errors, & Simulator Warnings (`Form1.cs`, `Core/TextLayoutEngine.cs`, `Core/GCodeSimulator.cs`)**:
   - Added positive validation for `Font Scale` and effective line spacing (`> 0.5 mm`).
   - Added explicit `LayoutError` when a table row exceeds printable page height.
   - Added simulator warnings for unsupported commands (`G2`/`G3` arcs, `G20` inches, `G91` relative mode, `Z`-axis moves, unrecognized `M`-codes, and missing `M2`/`M30`).
5. **Config Hardening & Privacy (`Core/SafeConfigStorage.cs`, `Core/MachineProfile.cs`, `Core/AppSettings.cs`, `Core/PagePreset.cs`, `Form1.cs`)**:
   - Added `SafeConfigStorage` (portable next-to-exe root with `%LocalAppData%\3DWriter` fallback, atomic temp+replace writes, `.bak` backup recovery, and `.corrupt` preservation).
   - Added overwrite confirmation for existing JSON presets and multi-page `.gcode` exports (`page1.gcode`, ...).
   - Added `Settings > Remember Input Text on Exit` (default `false`) so imported/typed text is not silently persisted on disk.
6. **Version, License, & Docs Reconciliation**:
   - Aligned `AssemblyInfo.cs` and `version.txt` to `2.0.0.0`, updated `AboutBox1.cs` dual-license attribution (Apache 2.0 upstream + MIT fork), and kept the "no physical hardware testing" warning intact across docs and UI.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore -v minimal`: **0 Warning(s), 0 Error(s), 35/35 Passed**.
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Axis Inversion Guard, Simulator & Privacy Polish
**Date:** 2026-12-19
**Status:** Built & unit-tested (NOT tested on physical hardware)

### Changes Implemented
1. **Explicit Axis Inversion Guard (`Core/MachineProfile.cs`, `MachineProfileForm.cs`, `Core/GCodeGenerator.cs`)**:
   - Added `AllowNegativeTravel` (default `false`). Using `InvertX` or `InvertY` (which produces negative coordinates from `G92 X0 Y0`) is refused unless `AllowNegativeTravel` is explicitly enabled in Machine Profile, with a recommendation to fix motor direction via GRBL `$3`.
2. **Simulator `G4 S` & `M2`/`M30` Stop (`Core/GCodeSimulator.cs`, `README.md`)**:
   - Added `G4 S<seconds>` dwell support and stopped parsing at `M2`/`M30` (warning if commands follow `M2`/`M30`).
   - Updated `README.md` to accurately state support for plain linear GRBL `.gcode` files instead of "any `.gcode` file".
3. **Privacy Scrub on Load (`Core/AppSettings.cs`)**:
   - `LoadOrCreateDefault` now immediately re-saves `app_settings.json` to scrub any leaked `InputText` on disk when `RememberInputText` is `false`.
4. **Spacing Policy & Validation (`Form1.cs`, `Core/TextLayoutEngine.cs`, `Core/PagePreset.cs`, `Core/AppSettings.cs`)**:
   - Rejected negative line gaps (`< 0`) and clamped them in `Normalize()`.
   - Bounded letter spacing to `[-5.0, 50.0]` units (allowing mild negative kerning while rejecting extreme overlap) and clamped in `Normalize()`.
5. **Close-Time Save Safety & Docs (`Form1.cs`, `AGENT.md`, `README.md`)**:
   - Wrapped close-time `SaveSettings()` in `try/catch` so locked/read-only config files never crash exit.
   - Updated `AGENT.md` test count (`39/39`) and bounds wording, and documented Apache 2.0 (upstream) vs. MIT (fork) licensing clearly in `README.md`.
   - Note: UI interaction flows (table clearing on edit, preset/export overwrite confirmation dialogs, close-time save failure) remain verified by code review/manual UI testing rather than automated WinForms UI tests.

### Verification Results
- `dotnet test 3DWriter.sln --no-restore -v minimal`: **39/39 Passed, 0 Warning(s), 0 Error(s)**.
- **Hardware Status:** Not verified on physical plotter hardware.

---

## gstack Code-Review & DevEx-Review Pass
**Date:** 2026-12-19
**Status:** Verified (`39/39` tests passed, NOT tested on physical hardware)

### Findings Fixed
1. **Asymmetric Margins on Calibration Page (`Core/GCodeGenerator.cs`, `Form1.cs`, `GCodeGeneratorTests.cs`)**: Added `MarginRightMm` and `MarginBottomMm` to `GCodeGenerationOptions` so the calibration rectangle matches all four configured margins (e.g., `A4 ruled notebook`) instead of reusing Left/Top.
2. **Simulator `M0` Pause Display (`GCodeSimulatorForm.cs`)**: Displayed `Page pauses (M0)` in the simulator metrics panel.
3. **Re-entrancy Removal (`Form1.cs`)**: Replaced `Application.DoEvents()` in `render_stuff` with `statusStrip1.Refresh()` so live-preview timer ticks cannot re-enter mid-render.
4. **DevEx / Onboarding (`README.md`)**: Added a **Configuration Files** table documenting `machine_profile.json`, `app_settings.json`, and `presets/*.json` locations and `.bak` recovery.

---

## Multi-Agent Governance, CI, Contracts, & Test Hardening
**Date:** 2026-12-19
**Status:** Built & verified via `scripts/verify.ps1 -Release` (NOT tested on physical hardware)

### Changes Implemented
1. **Ownership & Governance**:
   - Added `AGENTS.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `.github/CODEOWNERS`, `.github/ISSUE_TEMPLATE/agent-task.yml`, `.github/PULL_REQUEST_TEMPLATE.md`.
2. **Architecture & Contract Docs**:
   - Added `docs/architecture.md`, `docs/gcode-dialect.md`, `docs/hardware-testing.md`, `docs/ui-smoke-checklist.md`, `docs/workstreams/README.md`, and JSON schemas in `docs/contracts/` (`machine_profile.schema.json`, `app_settings.schema.json`, `page_preset.schema.json`).
   - Added `SchemaVersion` (`1`) and schema-0 migration paths to `MachineProfile`, `AppSettings`, and `PagePreset`.
3. **CI & Reproducible Builds**:
   - Added `global.json` (`8.0.428`), `Directory.Build.props` (`Deterministic`, `TreatWarningsAsErrors` in CI, `RestorePackagesWithLockFile`, `RestoreLockedMode` in CI), `Directory.Packages.props` (Central Package Management + `coverlet.collector`), `packages.lock.json` for both projects, `.editorconfig`, `.gitattributes`, `.github/workflows/ci.yml`, `.github/workflows/nightly.yml`, and `scripts/verify.ps1`.
4. **Headless Service & Size Caps**:
   - Extracted `Core/PlotSessionService.cs` (`Execute`, `PlanExportFiles`) and wired `Form1.SaveGeneratedPages` to use it.
   - Added `DefaultMaxFileSizeBytes` (`20 MB`) cap to `Core/DocumentImporter.cs`.
5. **Expanded Automated Tests**:
   - Added `GoldenGCodeTests.cs`, `ImportFixtureTests.cs` (real PDF text layer, blank PDF, corrupt DOCX, size cap), and `FuzzAndBenchmarkTests.cs` (mixed Unicode/emoji/Greek/tabs/CRLF/long tokens, schema-0 migration, 250-line performance budget).

---

## Cross-Platform Support (Windows, Linux, macOS)
**Date:** 2026-12-19
**Status:** Built & verified locally (Windows) + CI matrix configured for `ubuntu-latest`, `macos-latest`, and `windows-latest`

### Changes Implemented
1. **Cross-Platform Desktop UI (`3DWriter.Avalonia`)**:
   - Enforced `CultureInfo.InvariantCulture` at startup in `3DWriter.Avalonia/Program.cs`.
   - Upgraded `3DWriter.Avalonia/MainWindow.cs` with `.txt`/`.docx`/`.pdf` document import (`DocumentImporter.ImportFile`), `DocumentTable` lifecycle clearing on edit, **Calibration Page**, **Simulate G-code** summary dialog, and multi-page export via `PlotSessionService.PlanExportFiles`.
2. **Cross-Platform CI & Release Matrix (`.github/workflows/ci.yml`, `release.yml`, `scripts/verify.ps1`)**:
   - Fixed Core coverage filter in `ci.yml` to `[_3DWriter.Core]_3DWriter.Core.*`.
   - Added `cross-platform` matrix job in `ci.yml` for `ubuntu-latest` and `macos-latest` building/testing `3DWriter.Core`, `3DWriter.Cli`, `3DWriter.Avalonia`, and `3DWriter.Tests`, plus running `3DWriter.Avalonia --selftest` and `3DWriter.Cli` smoke tests.
   - Extended `release.yml` to publish portable zips and `SHA256SUMS.txt` for Windows (`win-x64` WinForms + Avalonia + CLI), Linux (`linux-x64` Avalonia + CLI), and macOS (`osx-arm64` Avalonia + CLI).
   - Updated `scripts/verify.ps1` to support Windows, Linux, and macOS automatically.
3. **Docs (`README.md`)**:
   - Added cross-platform run instructions for `3DWriter.Avalonia`, `3DWriter.Cli`, and Windows `3DWriter`.

---

## Avalonia v2 Layout, Font Gallery, Dark/Light Theme, Pauses & UGS Integration
**Date:** 2026-12-19
**Status:** Built & verified via `scripts/verify.ps1 -Release -SkipFormat` (`73/73` tests passed, NOT tested on physical hardware)

### Changes Implemented
1. **Avalonia UI (`3DWriter.Avalonia/MainWindow.cs`, `PreviewControl.cs`, `FontGalleryWindow.cs`)**:
   - Rebuilt into the 3-column layout matching WinForms v1, wired preset selection + Save/Delete + `RuledLinePitchMm` + `AppSettings.LastPresetName`, added `Find (Ctrl+F)`, `Page Break` (`[PAGE BREAK]`), `Pause` (`[PAUSE]` / `[PAUSE N]`), `Font Gallery...`, `Dark Theme` / `Light Theme` toggle, `Send to UGS (Auto)`, and `Calibrate Pause/Break`.
2. **WinForms v1 (`3DWriter/Form1.cs`, `FontGalleryForm.cs`, `MachineProfileForm.cs`)**:
   - Added `Font Gallery...`, `Dark Theme` / `Light Theme` toggle, `Page Break`, `Insert Pause`, `Calibrate Pause/Break`, and `Send to UGS` toolbar buttons, plus `PauseCommand`, `PageBreakCommand`, and `UgsExecutablePath` in `MachineProfileForm`.
3. **Core & UGS (`Core/PlotTypes.cs`, `Core/TextLayoutEngine.cs`, `Core/GCodeGenerator.cs`, `Core/MachineProfile.cs`, `Core/UgsLauncher.cs`, `Core/AppSettings.cs`)**:
   - Added `[PAGE BREAK]`, `\f`, `[PAUSE]`, `[STOP]`, and `[PAUSE <seconds>]` markers, `GeneratePauseBreakCalibration`, and `UgsLauncher` (managed `jobs/` export + UGS launch).
4. **Tests & Multi-Agent Docs (`3DWriter.Tests/Phase2And3Tests.cs`, `README.md`, `AGENTS.md`, `AGENT.md`)**:
   - Added tests for explicit page breaks, `\f`, `[PAUSE]` / `[PAUSE 3.5]`, `GeneratePauseBreakCalibration`, and `UgsLauncher`; updated docs with the direct Document -> UGS workflow and `--filter` parallel test commands.
5. **UGS launch fix & tests**:
   - `SendToUgs` now launches a combined M0-paused job when the export is split into multiple pages, so UGS does not stop after page 1.
   - Added success-path and split-page tests using an injectable process launcher; suite is 73/73.
6. **UGS/pause fixes & regression tests**:
   - UGS now detects immediate child-process failure, rejects empty combined jobs, reports all split files, and no longer auto-falls back when a configured UGS path is missing.
   - Avalonia calibration exposes per-page layouts and can send the calibration itself; WinForms calibration updates preview/nav and can be simulated/sent without regenerating the document.
   - Simulator counts M1 as a page pause; combined headers use the custom page-break command; suite is 73/73.

---

## Post-Review UGS/Pause/Find Hardening
**Date:** 2026-12-19
**Status:** Built & verified via `scripts/verify.ps1 -Release -SkipFormat` (`73/73` Debug/Release tests, NOT tested on physical hardware)

### Changes Implemented
1. **UGS launch hardening (`Core/UgsLauncher.cs`, tests)**:
   - Waits up to 500 ms for the child process; a non-zero exit becomes a failure with stderr/exit code, while a still-running GUI counts as launched.
   - Rejects split jobs whose combined G-code is empty before launching.
   - Split sends now report the combined job plus all per-page files and use a message that distinguishes them.
   - A non-empty configured UGS path that does not exist no longer falls back to auto-discovery; only an empty path auto-discovers.
   - `SendToUgs` catches prepare/write/launch errors and returns a failure `UgsLaunchResult` instead of throwing (including when `jobsDir` is a file).
   - Added regression tests for immediate non-zero exit, empty combined, jobs-dir-is-a-file, split/all-files reporting, and the success path.
2. **Calibration/UI (`3DWriter.Avalonia/MainWindow.cs`, `3DWriter/Form1.cs`, `Core/PlotTypes.cs`, `Core/GCodeGenerator.cs`)**:
   - `GCodeGenerationResult.Pages` carries per-page layouts from `GeneratePauseBreakCalibration`.
   - Avalonia uses real per-page calibration previews and sends the calibration without regenerating the document (`_isCalibration`).
   - WinForms updates calibration preview/nav, tracks `_calibrationLoaded`, and has Simulate/Send use the calibration; failures use a warning/failure title, and calibration jobs get timestamped prefixes.
   - Calibration margins default NaN to the offset values instead of producing an infinite printable width.
3. **Pause/simulator consistency**:
   - Simulator counts `M1` as a page pause; UI labels read `M0/M1`.
   - Combined G-code headers use the custom `PageBreakCommand`.
4. **Find (`3DWriter.Avalonia/MainWindow.cs`)**:
   - Selection now covers the full match (`SelectionEnd = match + query length`), and next/prev restarts from the caret when the user moves it.
5. **Docs/tests**:
   - Added a `CHANGELOG.md` entry; updated `AGENT.md`, `AGENTS.md`, and this log.
   - Suite is 73/73.

### Verification Results
- Debug and Release builds: 0 warnings, 0 errors.
- `dotnet test 3DWriter.sln --no-build`: 73/73 passed.
- `pwsh scripts/verify.ps1 -Release -SkipFormat`: all checks passed.
- Commit: `b59cb6c` (`Fix UGS launch failures, calibration pages, and find selection`).
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Direct GRBL Serial Streaming, CLI `write`/`stream`/`ports`, Diagnostic Bundle & Installer Script
**Date:** 2026-12-19
**Status:** Built & verified via `scripts/verify.ps1 -Release -SkipFormat` (`76/76` Debug/Release tests, NOT tested on physical hardware)

### Changes Implemented
1. **Direct Serial GRBL Streaming (`Core/GrblStreamer.cs`, `Core/MachineProfile.cs`)**:
   - Added `System.IO.Ports` (`8.0.0`) via Central Package Management and regenerated lockfiles.
   - Implemented `IGrblTransport`, `SerialGrblTransport`, and `GrblStreamer.Stream` with `ok`/`error:`/`ALARM:` flow control, `M0` Hold detection + `~` resume, and `!` + `0x18` + pen-up abort.
   - Added **Stream to Machine** dialogs in both WinForms (`3DWriter/Form1.cs`) and Avalonia (`3DWriter.Avalonia/MainWindow.cs`).
2. **CLI One-Step Commands (`3DWriter.Cli/Program.cs`)**:
   - Added `write <input.pdf|.docx|.txt> [--send-ugs | --port <COM3> --baud 115200]`, `stream <file.gcode> --port <COM3>`, and `ports`.
3. **Diagnostic Bundle & Installer (`Core/DiagnosticLog.cs`, `scripts/installer.iss`)**:
   - Added `DiagnosticLog.ExportDiagnosticBundle(...)` and Inno Setup script `scripts/installer.iss`.
4. **Tests & Docs (`3DWriter.Tests/GrblStreamerAndDiagnosticsTests.cs`, `AGENT.md`, `AGENTS.md`, `README.md`, `logs.md`)**:
   - Added fake-transport serial streaming & diagnostic bundle tests; suite is `76/76`.

### Verification Results
- `pwsh scripts/verify.ps1 -Release -SkipFormat`: Debug & Release builds 0 warnings / 0 errors, `76/76` tests passed in both configurations, `3DWriter.Avalonia --selftest` and `3DWriter.Cli info` passed, `git diff --check` passed.
- Commit: `f3e7f5c` (code/tests/installer), followed by doc updates.
- **Hardware Status:** Not verified on physical plotter hardware.

---

## Inline Font Dropdown Previews, Avalonia Visual Simulator, Set/Reset Home, `web-app` Branch & Initial `COM5` Bench Test
**Date:** 2026-12-19 / 2026-12-20
**Status:** Built & verified (`78/78` tests passed); initial `COM5` serial stream verified with `test.gcode`, full pen-on-paper calibration pending

### Changes Implemented
1. **Inline Font Dropdown Previews (`Core/HersheyFont.cs`, `3DWriter/Form1.cs`, `3DWriter.Avalonia/MainWindow.cs`)**:
   - Added `HersheyFont.GetPreviewSentence(...)` and rendered live grouped **Simple fonts** / **Complex fonts** Hershey sentence previews directly inside both WinForms (`OwnerDrawVariable`) and Avalonia (`ItemTemplate`) font dropdowns (`8c9401b`).
2. **Avalonia Visual G-Code Simulator (`3DWriter.Avalonia/GCodeSimulatorWindow.cs`)**:
   - Replaced the text-only simulation dialog with an interactive visual simulator featuring page canvas, pen-down/pen-up paths, live pen head dot, Play/Pause, scrubber, metrics panel, and `Load .gcode...` (`b9c8f2c`).
3. **Set Home & Reset Home (`Core/GCodeGenerator.cs`, `Form1.cs`, `MainWindow.cs`, `3DWriter.Web`)**:
   - Added safe `GenerateSetHomeGCode` (`G92 X0 Y0`) and `GenerateResetHomeGCode` (`G0 X0 Y0` + `G92.1`) without `G28`, plus **Set Home** / **Reset Home** buttons across WinForms, Avalonia (`fb931cf`), and `3DWriter.Web` (`d8bb097` on `web-app` branch).
4. **Web App (`web-app` branch — `3DWriter.Web`)**:
   - Created `web-app` branch with ASP.NET Core Minimal API + browser UI (`index.html`/`styles.css`/`app.js`) for `.txt`/`.docx`/`.pdf` import, inline visual font dropdown, `[PAGE BREAK]`/`[PAUSE]`, live SVG preview, interactive simulator, and `.gcode` download (`04a5ccd`, `d8bb097`).
5. **Initial Live Hardware Bench Test on `COM5` (`Core/GrblStreamer.cs`, `test.gcode`, `README.md`)**:
   - Probed `COM5` @ `115200`: detected stock `Grbl 1.1h` (`[VER:1.1h.20190830:]`, `[OPT:V,15,128]`, `$100=$101=250`, `$22=0`).
   - Caught & fixed Arduino Uno DTR reset timing bug by adding `WaitForGrblBoot()` in `SerialGrblTransport`, added `test.gcode`, and streamed all `27/27` lines cleanly to `COM5` (`fb01e0f`).
   - Added Arduino Uno + CNC Shield v3 + A4988 + SG90 (`Z+` / `D11`) circuit diagram (`da10f5f`) and main app document-to-handwriting workflow (`896d1e6`) to `README.md`.
   - **Hardware Status:** Serial streaming & GRBL `ok` handshaking verified on `COM5`; physical pen-on-paper writing, steps/mm (`$100/$101`), CoreXY (`C`), and 50 Hz SG90 servo firmware (`GRBL-Servo`) are still pending user calibration.

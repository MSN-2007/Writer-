# AGENT.md

## Project Overview
This repository is a clean `.NET 8.0` fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) modified into a **GRBL Pen-Plotter Handwriting Generator** targeting an Arduino Uno + CNC shield + A4988 core-XY style pen plotter with an SG90 servo pen lift.

All 5 planned phases plus cross-platform Avalonia/CLI support, inline Hershey Font dropdown previews, Avalonia visual G-Code Simulator (`GCodeSimulatorWindow`), Dark/Light theme, `[PAUSE]`/`[PAGE BREAK]` markers, **Set Home** / **Reset Home**, UGS auto-launch/calibration, and direct GRBL serial streaming (with Arduino DTR boot-wait) are implemented and verified by automated core-level unit tests (`78/78` passing). Initial bench serial streaming on `COM5` (`Grbl 1.1h`) succeeded with `test.gcode`, **but full physical pen-on-paper plotting and SG90/CoreXY calibration are NOT verified yet.** A browser-based `3DWriter.Web` app also lives on the `web-app` branch. UI flows remain verified by code review / manual UI testing rather than automated UI tests.

## Repository Structure
- `3DWriter.sln`: Root solution referencing the app and test project.
- `nuget.config`: Project-local NuGet feed configuration (`nuget.org`).
- `3DWriter/3DWriter.csproj`: `.NET 8.0` Windows Forms app (`net8.0-windows`, `SupportedOSPlatformVersion=7.0`).
  - Dependencies: `DocumentFormat.OpenXml` (`3.1.1`), `PdfPig` (`0.1.16`).
- `3DWriter/Core/`: Pure, UI-independent plotting and document engine:
  - `SafeConfigStorage.cs` — Resolves writable storage root (next to exe when writable, falling back to `%LocalAppData%\3DWriter`), performs atomic temp+replace writes with `.bak` backups, and preserves `.corrupt` files on malformed JSON recovery.
  - `MachineProfile.cs` — `machine_profile.json` persistence (`240 x 300 mm` default max area, `210 x 297 mm` A4 default, `M3 S300` / `M3 S650` unverified placeholder pen commands, `G4 P0.3` dwell, `InvertX` / `InvertY` / `SwapXY`, `AllowNegativeTravel` defaulting to `false`, speeds, collinear tolerance).
  - `AppSettings.cs` — `app_settings.json` persistence (last preset/font/scale/margins/speeds, variation slider/seed, `DrawTables`, `DrawEquations`, `SingleFileWithM0`, `DryRun`, `RememberInputText` defaulting to `false` for privacy, `UnverifiedWarningShown`).
  - `PagePreset.cs` — Named JSON page presets under `presets/` (`Default A4`, `A4 ruled notebook`, etc.), separate from `machine_profile.json`.
  - `HersheyFont.cs` — `CultureInfo.InvariantCulture` loader for `.cmf` fonts under `3DWriter/fonts/` and segment-to-polyline chaining. **Never modify files under `3DWriter/fonts/`.**
  - `StrokeSimplifier.cs` — Ramer-Douglas-Peucker collinear point merging to cut tiny `G1` moves.
  - `HandwritingVariation.cs` — Seeded per-letter position, size, slant, and baseline jitter.
  - `EquationParser.cs` — Parses simple linear equations (superscripts/subscripts via `^`, `_`, `^(...)`, `_(...)`, and Unicode scripts), filters Greek letters, and supplies `[EQ]` marker fallback.
  - `TextLayoutEngine.cs` — Word-wrapping, ruled line pitch, DOCX table grid/cell rendering, equation run placement, pagination, and source line/column metadata preservation.
  - `CharacterFilter.cs` — Always-on filter stripping emojis, Greek letters, and characters unsupported by the active Hershey font with exact span/category reporting.
  - `DocumentImporter.cs` — `.txt`, `.docx` (paragraphs + structured `DocumentTable`s), and `.pdf` (text layer only; flags image-only PDFs) importer.
  - `GCodeGenerator.cs` — Page & machine bounds checker (reports offending line & char), axis transform (`InvertX`, `InvertY`, `SwapXY`), GRBL-only G-code emitter (`G21`, `G90`, `G92 X0 Y0`, pen command + `G4 P<sec>`, `G0`, `G1`, `PauseCommand`/`PageBreakCommand`, `M2`), `GenerateCalibrationPage`, `GeneratePauseBreakCalibration`, `GenerateSetHomeGCode`, and `GenerateResetHomeGCode`.
  - `UgsLauncher.cs` — Saves managed `.gcode` jobs under `jobs/`, launches Universal G-code Sender (`UgsExecutablePath` or auto-detected; `.exe`/`.jar`/`.app`), and sends a combined M0 job for split multi-page exports. Detects immediate child-process failure, rejects empty combined jobs, reports all generated files, and returns failures instead of throwing for jobs-directory/write errors. A non-empty configured UGS path that does not exist does not fall back to auto-discovery.
  - `GrblStreamer.cs` — Direct USB serial GRBL 1.1 streamer (`System.IO.Ports` `8.0.0`) with `IGrblTransport` / `SerialGrblTransport` (including `WaitForGrblBoot()` for Arduino Uno DTR reset), `ok` / `error:` / `ALARM:` flow control, `M0` Hold detection + `~` resume, and `!` + `0x18` + safe pen-up abort.
  - `DiagnosticLog.cs` — Size-capped rotating `diagnostic.log` plus `ExportDiagnosticBundle(...)` zip export (`system_info.txt`, logs, profile, settings, presets).
  - `GCodeSimulator.cs` — Standalone `.gcode` text parser computing segments, pen-down/pen-up lengths, pen lifts, `M0`/`M1` page pauses, coordinate extents, estimated time, and `M2` check.
- `3DWriter/` (Forms):
  - `Form1.cs` / `Form1.Designer.cs` — Main 3-column WinForms UI with `300 ms` debounced async live preview (`Task.Run` + version cancellation), `RichTextBox` red skip highlighting, pagination, presets, variation slider/seed, `File > Open`, and `Draw tables` / `Draw equations` toggles.
  - `MachineProfileForm.cs` — Modal editor for `machine_profile.json`.
  - `GCodeSimulatorForm.cs` — Interactive visual G-code simulator with scrubber and metrics panel.
  - `AboutBox1.cs` — Fork notice and safety disclaimer.
- `3DWriter.Avalonia/` — Cross-platform Avalonia UI (`net8.0`) for Windows/Linux/macOS:
  - `MainWindow.cs` — 3-column preview/edit UI with inline Hershey font dropdown previews, find/highlight, page-break/pause markers, Set/Reset Home, font gallery, dark/light theme, pause/break calibration (per-page preview), visual simulator, export, Stream to Machine, and Send to UGS.
  - `PreviewControl.cs` / `FontGalleryWindow.cs` / `GCodeSimulatorWindow.cs` — Preview rendering, font picker, and interactive visual G-Code simulator with Play/Pause and scrubber.
- `3DWriter.Tests/`: xUnit test suite (`78` core-level tests; run fast subsets in parallel with `--filter` or all with `pwsh scripts/verify.ps1 -Release -SkipFormat`):
  - `GCodeGeneratorTests.cs` — Header/footer, pen commands & dwell, dry run, `mm/s -> mm/min`, `de-DE` dot decimal invariance, bounds errors (line/char), `InvertX`-only / `InvertY`-only / `SwapXY`-only / combined axis transforms & bounds, collinear merging, calibration page.
  - `GCodeSimulatorAndProfileTests.cs` — Full round-trip simulator bounds verification, exact length/lift/dwell timing math, `MachineProfile` JSON round-trip.
  - `Phase2And3Tests.cs` — Word-wrap & pagination, ruled line pitch, deterministic seeded variation, multi-page `M0` G-code, preset JSON CRUD, character filter counts/categories, `.txt`/`.docx`/missing-file import, pause/break calibration pages and custom commands, M1 simulator pauses, UGS save/launch/combined/empty/error paths, and find/regression coverage.
  - `Phase4And5Tests.cs` — Equation superscripts/subscripts & Greek filtering, Unicode scripts, `[EQ]` marker fallback, raised superscript geometry, DOCX table grid/cell rendering & Greek filtering.
  - `HardeningTests.cs` — Plain-text underscore preservation, valid math subscripts, multi-line DOCX cell anchor accuracy across multiple tables, tall-table layout error, simulator unsupported-feature warnings (`G4 S`, stop at `M2`/`M30`), `AllowNegativeTravel` guard, `.bak` backup recovery, `app_settings.json` privacy scrub on load, and negative line-gap / letter-spacing validation & clamping.
  - `GoldenGCodeTests.cs` — End-to-end `PlotSessionService`/simulator differential test, export file planning, calibration/dry-run structure.
  - `ImportFixtureTests.cs` — Real PDF text layer, no-text-layer PDF, malformed file and import size cap.
  - `FuzzAndBenchmarkTests.cs` — Mixed Unicode/fuzz input bounds, schema migration from old configs, large multi-page performance budget.
  - `GrblStreamerAndDiagnosticsTests.cs` — Direct GRBL serial streaming via `IGrblTransport` fake (`ok`, `M0` Hold + `~` resume, `error:20` safe abort) and `DiagnosticLog.ExportDiagnosticBundle` zip verification.

## Build & Verification Commands
```powershell
dotnet restore 3DWriter.sln
dotnet build 3DWriter.sln --no-restore
dotnet test 3DWriter.sln --no-restore -v minimal
# After collecting coverage (e.g. --collect:XPlat Code Coverage):
pwsh scripts/check-coverage.ps1 -ResultsPath TestResults -MinLineCoverage 0.80
dotnet run --project 3DWriter\3DWriter.csproj
```

## Engineering Rules
1. **No Hardware Claims**: Never claim physical hardware has been tested. Keep all machine-specific defaults user-editable and labeled as unverified placeholders.
2. **Invariant Culture**: Always parse and format numbers with `CultureInfo.InvariantCulture` (`.` decimal separator, never `,`).
3. **Strict Bounds Safety**: Always refuse to emit G-code when any point leaves the page or machine travel area (`240 x 300 mm` default, swapped when `SwapXY` is enabled; `[0, Max]` for normal axes and `[-Max, 0]` for inverted axes), or when `InvertX`/`InvertY` would produce negative coordinates without `AllowNegativeTravel = true`. Report the exact offending line and character.
4. **Font Data Integrity**: Never modify any files under `3DWriter/fonts/`.
5. **Repo Hygiene**: Do not commit `.vs/`, `bin/`, `obj/`, `publish/`, `*.user`, `*.pfx`, `presets/`, `machine_profile.json`, or `app_settings.json`.
6. **Testing**: Keep `dotnet test 3DWriter.sln` passing with `0` warnings and `0` errors after every change.

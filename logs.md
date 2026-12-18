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

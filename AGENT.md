# AGENT.md

## Project Overview
This repository is a fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) modified into a **GRBL Pen-Plotter Handwriting Generator** targeting an Arduino Uno + CNC shield + A4988 core-XY style pen plotter with an SG90 servo pen lift.

## Architecture
- **Target Framework**: `.NET 8.0` (`net8.0-windows`, Windows Forms)
- **Solution**: `3DWriter.sln`
  - `3DWriter/3DWriter.csproj`: WinForms application & `Core/` engine (`DocumentFormat.OpenXml`, `PdfPig`)
  - `3DWriter.Tests/3DWriter.Tests.csproj`: xUnit automated tests
- **Core Modules (`3DWriter/Core/`)**:
  - `MachineProfile.cs`: Persists `machine_profile.json` next to the executable (max area `240x300 mm`, default A4 `210x297 mm`, Pen Up/Down commands, dwell seconds, axis invert/swap, collinear tolerance).
  - `AppSettings.cs`: Persists `app_settings.json` next to the executable (UI state, last preset/font/scale/margins/speeds, variation slider & seed, first-run warning flag).
  - `PagePreset.cs`: Manages named JSON page presets in `presets/` (`Default A4`, `A4 ruled notebook`, etc.) separately from `machine_profile.json`.
  - `HersheyFont.cs`: Loads Hershey `.cmf` font files from `fonts/` using `CultureInfo.InvariantCulture` and chains segments into polylines. **Never modify files under `fonts/`.**
  - `StrokeSimplifier.cs`: Ramer-Douglas-Peucker collinear point merging to reduce tiny `G1` moves.
  - `HandwritingVariation.cs`: Deterministic per-letter jitter in position, size, slant, and baseline using a fixed seed.
  - `TextLayoutEngine.cs`: Word-wraps text to the printable page width, handles ruled line pitch, draws optional DOCX table grids/cells, integrates `EquationParser`, splits into pages automatically, and preserves source line/column metadata.
  - `EquationParser.cs`: Parses simple linear equations (superscripts/subscripts via `^`/`_`/Unicode scripts) while keeping Greek letters strictly filtered; replaces equations with `[EQ]` marker when disabled.
  - `CharacterFilter.cs`: Always-on filter that removes emojis, Greek letters, and characters unsupported by the selected Hershey font, returning exact spans and counts.
  - `DocumentImporter.cs`: Imports `.txt`, `.docx` (`DocumentFormat.OpenXml`), and `.pdf` (`PdfPig`) into the editable input box, flagging PDFs with no text layer.
  - `GCodeGenerator.cs`: Bounds-checks against page and machine area (reporting offending line/character), applies axis mapping (`InvertX`, `InvertY`, `SwapXY`), and emits GRBL-only G-code (`G21`, `G90`, `G92 X0 Y0`, pen commands + `G4 P<sec>`, `G0`, `G1`, `M0` page pauses, `M2`).
  - `GCodeSimulator.cs`: Standalone G-code parser that reads generated `.gcode` text directly, tracks position, pen state, path lengths, pen lifts, `M0` page pauses, and estimated time.
- **UI Forms (`3DWriter/`)**:
  - `Form1.cs`: Main 3-column WinForms interface with `RichTextBox` skipped-character highlighting, page navigation (`Page 1 of N`), presets, variation slider/seed, and `File > Open`.
  - `MachineProfileForm.cs`: Modal editor for machine profile JSON settings.
  - `GCodeSimulatorForm.cs`: Interactive visual G-code simulator & metrics viewer.

## Engineering Rules
1. **No Hardware Assumptions**: Never assume real hardware has been tested or invent machine-verified claims. All machine-specific defaults (`M3 S300`, `M3 S650`, `G4 P0.3`, axis directions) must remain user-editable settings labeled as unverified placeholders.
2. **Invariant Culture**: Always parse and format numbers with `CultureInfo.InvariantCulture` (decimal point `.`, never comma `,`).
3. **Strict Bounds Safety**: Always refuse to generate G-code if any point falls outside the page area or the machine travel area (`240 x 300 mm` default), reporting the exact line and character.
4. **Font Data Integrity**: Do not modify any files in `3DWriter/fonts/`.
5. **Testing**: Run `dotnet test 3DWriter.sln` after any change and verify all unit tests pass, including the G-code simulator round-trip bounds check.
6. **Phased Delivery**: Build one phase at a time, commit cleanly with clear messages, update `logs.md`, and stop for user confirmation between phases.

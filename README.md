# 3DWriter — GRBL Pen-Plotter Fork

A `.NET 8.0` fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) adapted to generate **GRBL-compatible `.gcode`** for a DIY core-XY pen-plotter handwriting machine (Arduino Uno + CNC Shield + A4988 + SG90 servo pen lift, controlled via Universal G-code Sender).

Runs on **Windows, Linux, and macOS** via the cross-platform Avalonia GUI (`3DWriter.Avalonia`) and CLI (`3DWriter.Cli`), plus the classic Windows Forms desktop UI (`3DWriter`) on Windows.

> **Important Notice:** Bench serial streaming to `COM5` (`Grbl 1.1h`, `[OPT:V,15,128]`) has been verified with [test.gcode](test.gcode) (`27/27` lines streamed cleanly), **but full pen-on-paper calibration has NOT been completed yet**. All machine defaults (`M3 S300` pen up, `M3 S650` pen down, `G4 P0.3` dwell, steps/mm, and axis directions) remain **unverified placeholders** — stock GRBL 1.1h lacks 50 Hz SG90 servo PWM and CoreXY (`C`). Always inspect output in the built-in **G-Code Simulator** and test with **Dry run** enabled before putting a pen on paper.

---

## How a Document Becomes Handwritten Notes (Main App Workflow)

```text
  .pdf / .docx / .txt (or typed text + [PAGE BREAK] / [PAUSE] markers)
        │
        ▼  1. DocumentImporter (PdfPig for .pdf, OpenXML for .docx, UTF-8 for .txt; 20 MB cap)
  Editable text + extracted DOCX tables in the editor
        │
        ▼  2. CharacterFilter (strips emojis, Greek letters, unsupported glyphs; reports & highlights)
  Clean font-compatible text (preserves line breaks, \f, [PAGE BREAK], [PAUSE])
        │
        ▼  3. TextLayoutEngine + HersheyFont (.cmf single-stroke vector glyphs)
  Word-wrapped, paginated vector strokes (margins, ruled pitch, equations, tables, seeded handwriting jitter)
        │
        ▼  4. StrokeSimplifier (Ramer-Douglas-Peucker collinear point merging)
  Smooth, compact stroke polylines + live multi-page preview
        │
        ▼  5. GCodeGenerator (bounds check, Invert/Swap axes, mm/s -> mm/min, InvariantCulture)
  GRBL G-code (G21, G90, G92 X0 Y0, G0/G1, Pen Up/Down + G4 P dwell, M0/G4 pauses, M2)
        │
        ├──► 6a. GCodeSimulator (parses .gcode text directly to verify paths, lifts, pauses, & time)
        ├──► 6b. Send to UGS (UgsLauncher saves managed job under jobs/ and opens UGS)
        └──► 6c. Stream to Machine (GrblStreamer streams over USB serial: ok/error/M0 Hold + ~ resume)
        │
        ▼  7. GRBL + Arduino Uno + CNC Shield + SG90 Servo Pen Plotter
  Handwritten notes on paper (page by page, pausing at [PAUSE] / [PAGE BREAK])
```

1. **Import (`DocumentImporter.cs`):** Opens `.txt` directly, extracts paragraphs and table grids from `.docx` (`DocumentFormat.OpenXml`), or extracts text layers from `.pdf` (`PdfPig`; flags image-only PDFs since no OCR is built in). Extracted text loads into the editor so you can edit or insert `[PAGE BREAK]` / `[PAUSE]` / `[PAUSE N]` markers.
2. **Filter (`CharacterFilter.cs`):** Checks every character against the chosen Hershey `.cmf` font, strips emojis, Greek letters, and unsupported glyphs, and reports/highlights skipped characters so nothing fails silently.
3. **Vector Font & Handwriting Layout (`HersheyFont.cs`, `TextLayoutEngine.cs`, `HandwritingVariation.cs`):** Converts each character into single-stroke vector polylines (not filled outlines), wraps lines to your margins, aligns to `RuledLinePitchMm` if set, renders optional DOCX tables and linear equations (`^`/`_`), applies deterministic seeded handwriting jitter, and splits into pages automatically (or at `[PAGE BREAK]`/`\f`).
4. **Stroke Simplification & Live Preview (`StrokeSimplifier.cs`):** Merges nearly collinear points to reduce tiny stepper moves and renders each page live in the preview pane (`Form1` / `3DWriter.Avalonia`).
5. **Bounds Check & GRBL G-Code Generation (`GCodeGenerator.cs`):** Transforms coordinates (`InvertX`, `InvertY`, `SwapXY`), refuses any move outside page or machine limits (reporting the exact offending line/character), converts `mm/sec` to `mm/min` (`F`), and emits GRBL-only G-code (`G21`, `G90`, `G92 X0 Y0`, configurable `PenUpCommand`/`PenDownCommand` + `G4 P<wait>`, `PauseCommand`/`PageBreakCommand`, and `M2`).
6. **Simulate & Send to Machine (`GCodeSimulator.cs`, `UgsLauncher.cs`, `GrblStreamer.cs`):** Verify the actual `.gcode` text in the visual **G-Code Simulator**, then either export `.gcode`, click **Send to UGS**, or click **Stream to Machine** over USB serial (always run **Dry run** first on unverified hardware).

---

## Quick start

Run these commands from the repository root. `.NET 8.0 SDK` is required.

### Start the CLI application

```bash
# Show CLI info and the paths it uses
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- info

# Print CLI usage (no arguments)
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj

# Generate a dry-run G-code file
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- generate --text "Hello GRBL" --dry-run --output out.gcode

# One-step document -> managed job -> UGS or direct serial port
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- write input.pdf --dry-run --send-ugs
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- ports
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- stream out.gcode --port COM3 --baud 115200

# Simulate a G-code file
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- simulate out.gcode
```

### Direct Workflow (Document -> Settings/Pauses -> UGS)

You don't need to manually save or manage `.gcode` files to plot:
1. **Open** a `.pdf`, `.docx`, or `.txt` file (or type text directly).
2. **Choose or save a Preset** (page size, margins, font via **Font Gallery...**, scale, ruled line pitch).
3. **Add pauses or page breaks** using **Page Break** (`[PAGE BREAK]`) or **Insert Pause** (`[PAUSE]` for `M0` stop until Resume in UGS, or `[PAUSE 5]` for `G4 P5`).
4. **Calibrate Pause/Break** via **Calibrate Pause/Break** (preview, simulate, or send directly to UGS with **Dry run** enabled first; customize `PauseCommand`, `PageBreakCommand`, and `UgsExecutablePath` in **Machine Profile...**).
5. Click **Send to UGS** (launches Universal G-code Sender with the managed job loaded) **or** click **Stream to Machine** to stream directly over USB serial (`ok` / `error:` / `M0` Hold + `~` resume). Multi-page exports are sent as a combined M0-paused job so the plotter pauses cleanly between pages.

### Start the GUI application

The cross-platform Avalonia GUI is the GUI to use on Windows, Linux, and macOS:

```bash
dotnet run --project 3DWriter.Avalonia/3DWriter.Avalonia.csproj
```

After building, you can also run the built GUI directly:

```powershell
# Windows (Debug build)
.\3DWriter.Avalonia\bin\Debug\net8.0\3DWriter.Avalonia.exe
```

```bash
# Linux / macOS (Debug build)
dotnet 3DWriter.Avalonia/bin/Debug/net8.0/3DWriter.Avalonia.dll
```

For a headless self-test that exercises the real generation path without opening a window:

```bash
dotnet run --project 3DWriter.Avalonia/3DWriter.Avalonia.csproj -- --selftest
```

The classic Windows Forms UI (`3DWriter`) is Windows-only and is not the cross-platform GUI:

```powershell
dotnet run --project 3DWriter\3DWriter.csproj
```

### Themes

The Avalonia GUI includes a light/dark toggle in the top-right of the font bar. The selected theme is saved in `app_settings.json` and restored on the next launch. The toggle label shows the theme you are switching to.

---

## Features

### 1. GRBL G-Code Generation & Machine Profile
- **.NET 8 WinForms** retaining the original 3-column layout, with legacy .NET Framework 4.5.2 / ClickOnce artifacts removed.
- **Storage, Backup, & Privacy**: Settings (`machine_profile.json`, `app_settings.json`, `presets/`) live next to the executable (falling back to `%LocalAppData%\3DWriter` if the app folder is read-only), use atomic writes with `.bak` recovery, and do **not** persist typed/imported document text on disk unless `Settings > Remember Input Text on Exit` is enabled.
- **GRBL-Only Output**:
  - Top-left paper origin (`G92 X0 Y0`), writing top-left to bottom-right
  - Header: `G21`, `G90`, `G92 X0 Y0`, initial pen up + dwell
  - Footer: pen up + dwell, `G0 X0 Y0`, `M2`
  - Feed rates entered in `mm/sec` and emitted as `mm/min` (`F`) with `CultureInfo.InvariantCulture` (`.` decimal separator, never `,`)
  - Collinear point merging (Ramer-Douglas-Peucker) to reduce tiny `G1` moves
  - Strict bounds checking against both page and machine area (`[0, Max]` for normal axes, `[-Max, 0]` when `InvertX`/`InvertY` is used with `AllowNegativeTravel = true`, swapped when `SwapXY` is enabled; refuses to generate and reports offending line & character)
  - **Dry run** mode (pen is never lowered) and **Calibration Page** button (origin cross, margin rectangle, and test text line)
- **Built-in G-Code Simulator**: Parses generated `.gcode` text directly (or loads plain linear GRBL `.gcode` files supporting `G0`/`G1`, `G4 P/S`, `G90`/`G92`, `M0`/`M2`/`M30`; arcs and 3D-printer/laser commands are flagged as warnings, and parsing stops at `M2`/`M30`) to display pen-down ink paths vs. faint pen-up travel moves, step through moves with a scrubber, and show total length, pen-down length, pen-lift count, `M0` page pauses, and estimated runtime.

### 2. Pages, Presets, Pagination, & Variation
- **Page Settings**: `A4`, `A5`, `Letter`, or `Custom` size; independent `L / R / T / B` margins; line gap or fixed ruled line pitch (for ruled notebook paper); font, scale, and letter spacing.
- **JSON Presets (`presets/*.json`)**: Separate from `machine_profile.json`. Ships with `Default A4` and `A4 ruled notebook`, supports Save/Delete, and remembers the last preset used.
- **Word-Wrap & Pagination**: Automatically wraps text to printable width and splits across pages.
- **Multi-Page Preview & Export**: Shows page outline, dashed margins, optional ruled line guides, and `Page 1 of N` with `< Prev` / `Next >`. Export writes separate files (`page1.gcode`, `page2.gcode`, ...) or one combined `.gcode` file with `M0` paper-swap pauses.
- **Seeded Handwriting Variation**: Slider (`0–100%`) with fixed integer seed for reproducible per-letter jitter in position, size, slant, and baseline.

### 3. Document Import & Character Filter
- **File > Open (`Ctrl+O`)**: Imports `.txt`, `.docx` (`DocumentFormat.OpenXml`), and `.pdf` (`PdfPig`) into the editable text box. Shows a clear message if a PDF has no extractable text layer (no OCR yet).
- **Always-On Character Filter**: Removes emojis, Greek letters, and characters unsupported by the selected Hershey font. Displays a category report (e.g., `5 characters skipped (emoji: 1, Greek: 3, unsupported: 1)`), highlights skipped characters in red, and offers a **Remove Skipped** button.

### 4. Debounced Live Preview
- Automatically re-renders the preview ~`300 ms` after text or settings change on a background thread (`Task.Run`) with stale-render cancellation so long text never freezes the UI.

### 5. Optional Tables & Equations
- **Draw tables**: For imported `.docx` tables, draws grid lines and writes wrapped cell text inside each cell (with pagination). PDF tables are treated as plain text.
- **Draw equations**: Supports simple linear equations with superscripts and subscripts (`^`, `_`, `^(...)`, `_(...)`, and Unicode scripts like `²`, `₂`). When turned off, replaces equation tokens with `[EQ]`.
- Greek letters stay filtered everywhere (plain text, tables, and equations).

---

## Build, Test, & Run (Windows, Linux, macOS)
Requires **.NET 8.0 SDK**.

### Cross-Platform Desktop GUI (`3DWriter.Avalonia` — Windows, Linux, macOS)
```bash
dotnet run --project 3DWriter.Avalonia/3DWriter.Avalonia.csproj
```

### Cross-Platform CLI (`3DWriter.Cli` — Windows, Linux, macOS)
```bash
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- generate --text "Hello GRBL" --dry-run --output out.gcode
dotnet run --project 3DWriter.Cli/3DWriter.Cli.csproj -- simulate out.gcode
```

### Windows Forms Desktop (`3DWriter` — Windows only)
```powershell
dotnet run --project 3DWriter\3DWriter.csproj
```

### Run Tests & Verification
```powershell
pwsh scripts/verify.ps1 -Release
```

Releases are built by [.github/workflows/release.yml](.github/workflows/release.yml) on `v*` tags, producing portable `.zip` archives and `SHA256SUMS.txt` for Windows (`win-x64` WinForms, Avalonia, CLI), Linux (`linux-x64` Avalonia, CLI), and macOS (`osx-arm64` Avalonia, CLI). See [docs/release.md](docs/release.md) if present or [CHANGELOG.md](CHANGELOG.md) for release notes.

---

## Configuration Files
| File / Folder | Purpose | Location |
|---------------|---------|----------|
| `machine_profile.json` | Machine dimensions, servo commands, dwell, axis flags (`SchemaVersion: 1`) | Next to executable (falls back to OS local app data if read-only) |
| `app_settings.json` | Last UI settings, last preset, privacy toggle (`RememberInputText`) | Same writable folder (`.bak` backup on every save) |
| `presets/*.json` | Saved page presets (`Default A4`, `A4 ruled notebook`, custom) | `presets/` in the same writable folder |
| `diagnostic.log` | Capped rotating log for save/import/layout errors | Same writable folder |

*(OS fallback locations: `%LocalAppData%\3DWriter\` on Windows, `~/.local/share/3DWriter/` on Linux, `~/Library/Application Support/3DWriter/` on macOS.)*

---

## Hardware Wiring & Circuit Diagram

Target hardware: **Arduino Uno + CNC Shield v3 + 2× A4988 Stepper Drivers + 2× NEMA-17 Steppers + SG90 Servo Pen Lift + 12V DC PSU**.

```text
                      ┌──────────────────────────────────────────────────┐
   PC (USB 115200) ──►│  Arduino Uno  +  CNC Shield v3 (stacked)         │
                      │                                                  │
   12V 2A–5A DC ─────►│  12V–36V Screw Terminal (+ / -)                  │
   (Motor Power)      │                                                  │
                      │  ┌──────────────┐          ┌──────────────┐      │
                      │  │ X-Axis A4988 │          │ Y-Axis A4988 │      │
                      │  │ (EN/DIR/STEP)│          │ (EN/DIR/STEP)│      │
                      │  │ MS1/MS2/MS3  │          │ MS1/MS2/MS3  │      │
                      │  │ [1/16: all 3]│          │ [1/16: all 3]│      │
                      │  └──────┬───────┘          └──────┬───────┘      │
                      │   2B 2A 1A 1B               2B 2A 1A 1B          │
                      │    │  │  │  │                │  │  │  │          │
                      │    ▼  ▼  ▼  ▼                ▼  ▼  ▼  ▼          │
                      │  [Stepper X / A]           [Stepper Y / B]       │
                      │  (NEMA-17, 4-wire)         (NEMA-17, 4-wire)     │
                      │                                                  │
                      │  Z+ Endstop / SpnEn (Arduino D11 PWM) ───► Signal (Orange/Yellow)
                      │  5V Header (or ext 5V buck, shared GND) ─► VCC    (Red)     ┌──────┐
                      │  GND Header ─────────────────────────────► GND    (Brown)   │ SG90 │
                      └─────────────────────────────────────────────────────────────┤Servo │
                                                                                    └──────┘
```

### Pinout & Jumper Reference
| Component | CNC Shield v3 Header | Arduino Uno Pin | Notes |
|-----------|----------------------|-----------------|-------|
| **X / Motor A** | `X` A4988 socket (`2B 2A 1A 1B`) | `D2` (STEP), `D5` (DIR), `D8` (EN) | Align A4988 `EN` pin with shield `EN` silkscreen! |
| **Y / Motor B** | `Y` A4988 socket (`2B 2A 1A 1B`) | `D3` (STEP), `D6` (DIR), `D8` (EN) | Do **not** plug/unplug steppers while 12V is powered! |
| **Microstepping** | `M0 / M1 / M2` under X & Y drivers | — | All 3 jumpers installed = `1/16` microstepping (`~80 steps/mm` on GT2 20T) |
| **SG90 Servo Signal** | `Z+` (GRBL 1.1+ PWM) or `SpnEn` | `D11` (PWM) | Requires **GRBL-Servo** firmware (50 Hz PWM); stock GRBL 1.1h uses ~980 Hz |
| **SG90 Servo Power** | `5V` & `GND` (or external 5V regulator) | `5V` / `GND` | Share `GND` with Arduino if using an external 5V supply |
| **Motor Power** | Blue `12–36V` terminal block | VIN (isolated) | 12V DC, ≥ 2A; check polarity (`+` / `-`) before powering on |

> **Safety & Firmware Notes:**
> - **A4988 orientation & Vref:** Always match the `EN` pin on the A4988 module to the `EN` marking on the CNC Shield v3, and tune the A4988 current limit potentiometer (`Vref`) before running.
> - **Firmware check (`$I`):** Stock GRBL 1.1h (`[OPT:V,15,128]`) does **not** include CoreXY kinematics (`C`) or 50 Hz servo PWM. For a CoreXY belt layout + SG90 servo on D11, flash a GRBL-Servo build with `#define COREXY` enabled (or keep stock GRBL only for Cartesian X/Y without a 50 Hz servo).

---

## First-Time Hardware Testing Checklist (Dry Run First)
1. Enable **Dry run** (`pen is always up`).
2. Place the pen clear above the paper's **top-left corner** and send `G92 X0 Y0` in UGS (or run the **Calibration Page**).
3. Verify `+X` moves **right** and `+Y` moves **down** the page; if not, adjust `Inv X` / `Inv Y` / `Swap` in **Machine Profile...**.
4. Test your servo's actual **Pen Up** and **Pen Down** commands in the UGS console, enter them in **Machine Profile...**, and only then uncheck **Dry run**.

---

## Working with Multiple Agents

- Start from a scoped issue ([.github/ISSUE_TEMPLATE/agent-task.yml](.github/ISSUE_TEMPLATE/agent-task.yml)): one task = one branch/worktree. See [AGENTS.md](AGENTS.md), [CONTRIBUTING.md](CONTRIBUTING.md), and [docs/workstreams/README.md](docs/workstreams/README.md).
- `3DWriter.Core` (`3DWriter/Core/*.cs`) is the cross-platform parallelizable layer; WinForms/Avalonia UI should stay thin and call `PlotSessionService`.
- Do not modify `3DWriter/fonts/**`, generated `.Designer.cs`/`.resx`, or CI/lockfiles without the lead's approval.
- Use `git worktree add ../3DWriter-<task> -b agent/<task-id> main`, push the branch, and open a PR. One integrator merges after CI.
- Before a PR: `pwsh scripts/verify.ps1 -Release`. CI ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs on `windows-latest`, `ubuntu-latest`, and `macos-latest` and enforces `>= 80%` line and branch coverage on `_3DWriter.Core`.
- Do not push directly to `main`, disable/skip tests, or claim hardware testing without a recorded dry run ([docs/hardware-testing.md](docs/hardware-testing.md)).

---

## Version & License
- **Version:** `2.0.0.0` (`.NET 8.0` GRBL Pen-Plotter Fork)
- **Upstream code:** [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) by Chris Mitchell — licensed under the **Apache License 2.0** (see [LICENSE-APACHE-2.0.txt](LICENSE-APACHE-2.0.txt) and [NOTICE](NOTICE)).
- **Fork modifications & additions:** Licensed under the **MIT License** — see [LICENSE](LICENSE).
- **Hershey fonts:** Permissive distribution notice by Dr. A. V. Hershey / James Hurt / Jari Komppa (see headers in `3DWriter/fonts/*.h`).

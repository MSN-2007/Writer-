# 3DWriter — GRBL Pen-Plotter Fork

A fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) adapted to generate **GRBL-compatible `.gcode`** for a DIY core-XY pen-plotter handwriting machine (Arduino Uno + CNC Shield + A4988 + SG90 servo pen lift, controlled via Universal G-code Sender).

> **Important Notice:** No physical hardware testing has been performed with this build. All machine defaults (`M3 S300` pen up, `M3 S650` pen down, `G4 P0.3` dwell, and axis directions) are **unverified placeholders**. Always inspect output in the built-in **G-Code Simulator** and test with **Dry run** enabled before putting a pen on paper.

---

## Features (Phase 1)
- **.NET 8 WinForms** migration while preserving the original 3-column layout.
- **Machine Profile (`machine_profile.json`)**: Human-readable JSON settings next to the executable for:
  - Max machine area (`240 x 300 mm` default) and default paper size (`A4: 210 x 297 mm`)
  - Custom Pen Up / Pen Down command strings and dwell wait (`G4 P<seconds>`, default `0.3`)
  - Axis mapping checkboxes (`Invert X`, `Invert Y`, `Swap X/Y`)
  - Default travel/draw speeds and collinear merge tolerance
- **GRBL-Only G-Code Output**:
  - Top-left paper origin (`G92 X0 Y0`) writing top-left to bottom-right
  - Header: `G21`, `G90`, `G92 X0 Y0`, initial pen up + dwell
  - Footer: pen up + dwell, `G0 X0 Y0`, `M2`
  - Removed 3D-printer `G28` homing, Z-axis moves, heaters, fans, and laser M-codes
  - Feed rates entered in `mm/sec` and emitted as `mm/min` (`F`)
  - `CultureInfo.InvariantCulture` formatting (`.`, never `,`)
  - Collinear point merging (Ramer-Douglas-Peucker) to reduce tiny moves
  - Strict bounds checking against both page and machine dimensions (reports offending line & character and refuses to emit unsafe G-code)
  - Dry run mode (pen is never lowered)
- **Built-in G-Code Simulator**: Parses generated `.gcode` text directly (not internal stroke arrays) to visualize pen-down ink paths vs. pen-up travel moves, step through moves, and compute total length, pen-down length, pen-lift count, and estimated runtime.
- **Calibration Page**: Generates an origin corner cross at `(0, 0)`, a margin rectangle, and a test line of text.

---

## Build & Run
Requires **.NET 8.0 SDK** on Windows:

```powershell
dotnet build 3DWriter.sln
dotnet test 3DWriter.sln
dotnet run --project 3DWriter\3DWriter.csproj
```

---

## Roadmap
- **Phase 1 (Complete):** .NET 8 build, Machine Profile JSON, GRBL G-code generator, collinear merging, bounds check, calibration page, G-code simulator, unit tests.
- **Phase 2:** Page sizes/margins/ruled line spacing, JSON page presets, automatic word-wrap & pagination, multi-page preview & export (`page1.gcode...` or single file with `M0`), seeded handwriting variation.
- **Phase 3:** `.txt`, `.docx`, and `.pdf` import + always-on character filter with skip report and highlighting.
- **Phase 4:** Debounced live preview without UI freeze.
- **Phase 5:** Optional DOCX table drawing and linear equation support.

---

## Credits & License
- Upstream project: [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) (Chris Mitchell, Apache 2.0 License)
- Hershey fonts: Dr. A. V. Hershey / James Hurt / Jari Komppa (see headers in `3DWriter/fonts/*.h`)
- Fork repository additions: see [LICENSE](LICENSE)

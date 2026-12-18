# 3DWriter — GRBL Pen-Plotter Fork

A fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) adapted to generate **GRBL-compatible `.gcode`** for a DIY core-XY pen-plotter handwriting machine (Arduino Uno + CNC Shield + A4988 + SG90 servo pen lift, controlled via Universal G-code Sender).

> **Important Notice:** No physical hardware testing has been performed with this build. All machine defaults (`M3 S300` pen up, `M3 S650` pen down, `G4 P0.3` dwell, and axis directions) are **unverified placeholders**. Always inspect output in the built-in **G-Code Simulator** and test with **Dry run** enabled before putting a pen on paper.

---

## Features (Phases 1–5)
### Phase 1: Build, GRBL Output, Simulator
- **.NET 8 WinForms** migration while preserving the original 3-column layout.
- **Machine Profile (`machine_profile.json`)**: Human-readable JSON settings next to the executable for max machine area (`240 x 300 mm`), default paper size (`A4: 210 x 297 mm`), custom Pen Up / Pen Down commands, dwell (`G4 P<seconds>`, default `0.3`), axis mapping (`Invert X`, `Invert Y`, `Swap X/Y`), default speeds, and collinear merge tolerance.
- **GRBL-Only G-Code Output**:
  - Top-left paper origin (`G92 X0 Y0`) writing top-left to bottom-right
  - Header: `G21`, `G90`, `G92 X0 Y0`, initial pen up + dwell
  - Footer: pen up + dwell, `G0 X0 Y0`, `M2`
  - Feed rates entered in `mm/sec` and emitted as `mm/min` (`F`) with `CultureInfo.InvariantCulture` (`.`, never `,`)
  - Collinear point merging (Ramer-Douglas-Peucker) and strict bounds checking (reports offending line & character)
  - Dry run mode (pen is never lowered) and **Calibration Page** button
- **Built-in G-Code Simulator**: Parses generated `.gcode` text directly to visualize ink paths vs. travel moves, scrub moves, and compute path lengths, pen lifts, `M0` pauses, and estimated runtime.

### Phase 2: Pages and Presets
- **Page Settings**: A4, A5, Letter, or Custom size; independent Left/Right/Top/Bottom margins; line gap or fixed ruled line pitch (for ruled notebook paper); font, scale, and letter spacing.
- **JSON Presets (`presets/*.json`)**: Separate from `machine_profile.json`. Ships with `Default A4` and `A4 ruled notebook`, supports Save/Delete, and remembers the last preset used.
- **Word-Wrap & Pagination**: Automatically wraps text to the printable page width and splits across pages.
- **Multi-Page Preview & Export**: Preview shows page outline, dashed margins, optional ruled lines, and `Page 1 of N` with `< Prev` / `Next >` buttons. Export writes one `.gcode` per page (`page1.gcode`, `page2.gcode`, ...) or a single file with `M0` pauses between pages for paper swapping.
- **Seeded Handwriting Variation**: Slider for per-letter jitter in position, size, slant, and baseline with a fixed seed so re-renders are reproducible.

### Phase 3: Import and Character Filter
- **File > Open (`Ctrl+O`)**: Imports `.txt`, `.docx` (`DocumentFormat.OpenXml`), and `.pdf` (`PdfPig`) into the editable input box. Clear message shown if a PDF has no extractable text layer (no OCR yet).
- **Always-On Character Filter**: Removes emojis, Greek letters, and any character unsupported by the selected Hershey font. Displays a summary count (e.g. `5 characters skipped (emoji: 1, Greek: 3, unsupported: 1)`), highlights skipped characters in red inside the editor, and provides a `Remove Skipped` button.

### Phase 4: Live Preview
- **Debounced Background Rendering**: Re-renders the preview automatically as text or settings change, debounced at ~`300 ms` on a background thread (`Task.Run`) with stale-render cancellation so long text never freezes the UI.

### Phase 5: Tables and Equations (Optional Toggles)
- **Draw tables**: For imported `.docx` tables, draws grid lines and writes cell text inside each cell (with pagination). PDF tables remain plain text.
- **Draw equations**: Supports simple linear equations with superscripts and subscripts (`^`, `_`, parenthesized groups, and Unicode scripts). When turned off, replaces equation tokens with an `[EQ]` marker.
- **Greek letters remain filtered everywhere** (in plain text, table cells, and equations).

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
- **Phase 2 (Complete):** Page sizes/margins/ruled line spacing, JSON page presets, automatic word-wrap & pagination, multi-page preview & export (`page1.gcode...` or single file with `M0`), seeded handwriting variation.
- **Phase 3 (Complete):** `.txt`, `.docx`, and `.pdf` import + always-on character filter with skip report and highlighting.
- **Phase 4 (Complete):** Debounced live preview (~300 ms) without freezing the UI on long text.
- **Phase 5 (Complete):** Optional DOCX table grid drawing and simple linear equation superscripts/subscripts (`[EQ]` marker when off).

---

## Credits & License
- Upstream project: [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) (Chris Mitchell, Apache 2.0 License)
- Hershey fonts: Dr. A. V. Hershey / James Hurt / Jari Komppa (see headers in `3DWriter/fonts/*.h`)
- Fork repository additions: see [LICENSE](LICENSE)

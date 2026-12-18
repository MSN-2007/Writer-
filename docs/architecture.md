# Architecture Overview

## Components
- **`3DWriter.Core` (`3DWriter/Core/`)** — UI-independent domain & G-code engine:
  - `MachineProfile`: Machine envelope (`MaxMachineWidthMm`, `MaxMachineDepthMm`), servo commands, dwell, axis flags (`InvertX`, `InvertY`, `SwapXY`, `AllowNegativeTravel`), default speeds, collinear tolerance, `SchemaVersion`.
  - `AppSettings`: UI preferences, last preset, privacy opt-in (`RememberInputText`), `SchemaVersion`.
  - `PagePreset` / `PagePresetStore`: Named JSON presets under `presets/`, `SchemaVersion`.
  - `SafeConfigStorage`: Writable root resolution (portable next-to-exe or `%LocalAppData%\3DWriter\` fallback), atomic temp+replace writes, `.bak` backups, `.corrupt` preservation.
  - `HersheyFont`: `.cmf` parser (`CultureInfo.InvariantCulture`) and segment-to-polyline chaining.
  - `DocumentImporter`: Size-capped `.txt`, `.docx` (paragraphs + structured `DocumentTable`s), and `.pdf` (text-layer only) importer.
  - `CharacterFilter`: Strips emojis, Greek letters, and unsupported font glyphs with span/category reporting.
  - `EquationParser`: Linear equation superscript/subscript parser (`^`, `_`, Unicode scripts) and `[EQ]` fallback.
  - `HandwritingVariation`: Seeded deterministic per-letter position, size, slant, and baseline jitter.
  - `StrokeSimplifier`: Ramer-Douglas-Peucker collinear point reduction.
  - `TextLayoutEngine`: Word-wrapping, ruled line pitch, DOCX table grid/cell rendering, equation runs, pagination, and layout validation.
  - `PlotSessionService`: Headless orchestration of filter → layout → multi-page G-code generation and export file planning.
  - `GCodeGenerator`: Page & machine bounds validation, axis mapping, and GRBL G-code emission.
  - `GCodeSimulator`: Independent `.gcode` text parser calculating segments, lengths, lifts, `M0` pauses, estimated runtime, and unsupported-command warnings.
- **WinForms UI (`3DWriter/`)**:
  - `Form1`: Thin shell binding controls, `300 ms` debounced async preview (`Task.Run` + monotonic `_previewVersion`), `RichTextBox` highlighting, and dialogs.
  - `MachineProfileForm`: Modal editor for `machine_profile.json`.
  - `GCodeSimulatorForm`: Visual `.gcode` path viewer and scrubber.

## Threading & Async Model
- `Form1` debounces live preview changes with a `300 ms` `System.Windows.Forms.Timer`.
- Each tick snapshots immutable/cloned inputs, increments `_previewVersion`, and runs `TextLayoutEngine.LayoutText` + offscreen `Bitmap` rendering on a `Task.Run` worker thread.
- When `Task.Run` returns on the UI thread, stale results (`version != Volatile.Read(ref _previewVersion)`) are disposed and discarded.
- `Application.DoEvents()` is avoided to prevent timer/event re-entrancy.

## Error & Result Contracts
- `DocumentImportResult`: `{ Success, ExtractedText, Tables, HasTextLayer, Message }`
- `CharacterFilterResult`: `{ FilteredText, SkippedSpans, SkippedCount, EmojiCount, GreekCount, UnsupportedCount, ReportMessage }`
- `PagedLayoutResult`: `{ Pages, OriginalPointCount, SimplifiedPointCount, EffectiveLinePitchMm, LayoutError, HasError }`
- `GCodeGenerationResult` / `MultiPageGCodeResult`: `{ Success, GCode / PageOutputs / CombinedGCodeWithM0, BoundsError, OriginalPointCount, SimplifiedPointCount }`
- `BoundsCheckError`: `{ LineNumber, ColumnNumber, Character, ElementDescription, PageX, PageY, Reason }`

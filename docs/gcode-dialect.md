# GRBL G-Code Dialect Specification

## Target Firmware
- GRBL-compatible firmware (e.g., GRBL 1.1 on Arduino Uno + CNC Shield) driven via Universal G-code Sender (UGS).
- No 3D-printer homing (`G28`), Z-axis moves, heaters, fans, or laser M-codes (`M452`, `M106`, `M107`, `M18`, etc.) are emitted.

## Coordinate System & Origin
- **Units**: Millimeters (`G21`).
- **Positioning**: Absolute (`G90`).
- **Origin**: `G92 X0 Y0` at the paper's **top-left corner**.
- **Writing direction**: Top-left (`0, 0`) to bottom-right (`PageWidthMm, PageHeightMm`).

## Header & Footer
### Header
```gcode
G21
G90
G92 X0 Y0
<PenUpCommand>
G4 P<PenMoveWaitSeconds>
```
### Footer
```gcode
<PenUpCommand>
G4 P<PenMoveWaitSeconds>
G0 X0 Y0 F<TravelFeedMmPerMin>
M2
```
*(Dwell `G4 P...` is omitted when `PenMoveWaitSeconds == 0`.)*

## Motion & Pen Commands
- **Feed rates**: UI inputs in `mm/sec` are converted to `mm/min` (`Math.Max(1, Math.Round(speed * 60))`).
- **Number formatting**: Always `CultureInfo.InvariantCulture` (`.` decimal separator, never `,`).
- **Rapid travel**: `G0 X... Y... F<TravelFeed>` with pen up.
- **Draw stroke**: `G1 X... Y... F<DrawFeed>` with pen down (suppressed in **Dry run** mode).
- **Pen commands**: User-configurable strings (unverified placeholders: `M3 S300` up, `M3 S650` down, `G4 P0.3` dwell).

## Multi-Page `M0` Pause Mode
When exporting multiple pages into a single `.gcode` file with `SingleFileWithM0 = true`, between page `k` and page `k+1`:
```gcode
<PenUpCommand>
G4 P<PenMoveWaitSeconds>
G0 X0 Y0 F<TravelFeed>
; Swap paper for Page <k+1> of <N>, then resume
M0
G92 X0 Y0
<PenUpCommand>
G4 P<PenMoveWaitSeconds>
```

## Axis Mapping, Swap, & Negative Travel Rules
1. `InvertX`: negates `X` (`-x`).
2. `InvertY`: negates `Y` (`-y`).
3. `SwapXY`: swaps `(tx, ty)` to `(ty, tx)`, and swaps machine limits (`MaxMachineDepthMm` for page width, `MaxMachineWidthMm` for page height).
4. **Safety guard (`AllowNegativeTravel`)**: Because `InvertX`/`InvertY` produce negative coordinates from `G92 X0 Y0`, generation is **refused** unless `AllowNegativeTravel = true` in `MachineProfile`. When enabled, machine bounds are checked against `[-Max, 0]` on inverted axes and `[0, Max]` on normal axes.

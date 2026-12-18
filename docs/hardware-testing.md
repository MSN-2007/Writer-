# Hardware Testing & Dry-Run Checklist

> **CRITICAL RULE:** No hardware verification claim is permitted anywhere in docs, PRs, or release notes until a real machine has been physically tested and observed.

## Pre-Flight Checklist (Dry Run First)
1. **Verify Firmware Settings (`$$` in UGS)**:
   - Confirm `$100` / `$101` steps/mm with a 10 mm manual jog and a ruler.
   - Confirm Core-XY kinematics: single `+X` jog moves straight horizontally; single `+Y` jog moves straight vertically.
   - Confirm soft limits (`$20`) and rail travel match your `MaxMachineWidthMm` / `MaxMachineDepthMm` (`240 x 300 mm` default).
2. **Test Servo Commands Manually (Pen Clear of Paper)**:
   - In UGS Console, test `M5`, `M3 S0`, `M3 S300`, `M3 S650` in small steps to find exact **Pen Up** and **Pen Down** values.
   - Enter those values in **Settings > Machine Profile...** (`machine_profile.json`).
3. **Run Calibration Page with Dry Run Checked**:
   - Ensure **Dry run (`pen is always up`)** is **checked**.
   - Position the pen holder clear above the paper's **top-left corner**.
   - Click **Calibration Page**, inspect in **Simulate GCode**, save `.gcode`, and send via UGS.
   - Confirm `+X` moves right, `+Y` moves down the page, and the pen never lowers.
   - If an axis is reversed, prefer fixing `$3` in GRBL; only use `InvertX`/`InvertY` + `AllowNegativeTravel` if you have physical clearance in `-X`/`-Y`.
4. **First Ink Run**:
   - Only after the Dry Run tracks the paper margins cleanly, uncheck **Dry run** and re-run **Calibration Page** on scrap paper.

## Hardware Profile Template (`machine_profile.json`)
```json
{
  "SchemaVersion": 1,
  "ProfileName": "My GRBL Plotter",
  "MaxMachineWidthMm": 240,
  "MaxMachineDepthMm": 300,
  "DefaultPageWidthMm": 210,
  "DefaultPageHeightMm": 297,
  "PenUpCommand": "M3 S300",
  "PenDownCommand": "M3 S650",
  "PenMoveWaitSeconds": 0.3,
  "InvertX": false,
  "InvertY": false,
  "SwapXY": false,
  "AllowNegativeTravel": false,
  "DefaultTravelSpeedMmPerSec": 120,
  "DefaultDrawSpeedMmPerSec": 50,
  "CollinearToleranceMm": 0.05
}
```

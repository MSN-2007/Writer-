; 3DWriter Hardware Test — Steppers (X/Y) + SG90 Servo (Z+ / D11)
; SAFETY: Keep pen clear of paper and frame before running!
; Units: mm (G21), Absolute (G90), Origin at current position (G92 X0 Y0)

G21
G90
G92 X0 Y0

; --- 1. SERVO TEST (Z+ / D11) ---
M3 S300
G4 P1
M3 S650
G4 P1
M3 S1000
G4 P1
M3 S300
G4 P0.5

; --- 2. STEPPER TEST (10 mm square at slow F400 mm/min) ---
; Measure +X and +Y with a ruler to check steps/mm ($100, $101) and straight vs diagonal motion
G1 X10 Y0 F400
G4 P0.5
G1 X10 Y10 F400
G4 P0.5
G1 X0 Y10 F400
G4 P0.5
G1 X0 Y0 F400
G4 P0.5

; --- 3. COMBINED PEN DOWN + 5 mm STROKE + PEN UP ---
M3 S650
G4 P0.5
G1 X5 Y0 F400
M3 S300
G4 P0.5
G0 X0 Y0 F400

; --- 4. SAFE FINISH ---
M5
M2

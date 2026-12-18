# Agent A — Platform / CI + Core G-Code, Bounds, & Profile

## Owned Files
- `.github/**`
- `Directory.Build.props`, `Directory.Packages.props`, `global.json`
- `scripts/verify.ps1`, `scripts/check-coverage.ps1`, `scripts/release-pack.ps1`
- `3DWriter/Core/MachineProfile.cs`
- `3DWriter/Core/GCodeGenerator.cs`
- `3DWriter.Tests/GCodeGeneratorTests.cs`
- `3DWriter.Tests/GoldenGCodeTests.cs`

## Forbidden Files
- `3DWriter/Core/TextLayoutEngine.cs`, `3DWriter/Core/EquationParser.cs`, `3DWriter/Core/DocumentImporter.cs`, `3DWriter/Core/CharacterFilter.cs`, `3DWriter/Core/HandwritingVariation.cs`
- `3DWriter/Core/SafeConfigStorage.cs`, `3DWriter/Core/AppSettings.cs`, `3DWriter/Core/PagePreset.cs`, `3DWriter/Core/GCodeSimulator.cs`
- `3DWriter/Form1.cs`, `3DWriter/Form1.Designer.cs`
- `3DWriter/fonts/**`

## Non-Goals
- DOCX/PDF parsing, table layout, or equation rendering
- `Form1.cs` UI layout or WinForms designer changes
- Config storage migrations or privacy scrubbing

## Dependencies
- None (first in the merge order: `Agent A -> Agent C -> Agent B -> Integrator`).
- Must keep `MachineProfile` JSON contract compatible with `docs/contracts/machine_profile.schema.json`.

## Test Plan
- Restore with locked dependencies: `dotnet restore 3DWriter.sln --locked-mode`
- Run full CI verification locally: `pwsh scripts/verify.ps1`
- Run G-code and golden tests specifically:
  `dotnet test 3DWriter.sln --no-restore --filter "FullyQualifiedName~GCodeGeneratorTests|FullyQualifiedName~GoldenGCodeTests"`
- Verify Cobertura coverage gate (`>= 80%` line and branch coverage on `[3DWriter]_3DWriter.Core.*`).

## Acceptance Criteria
- Locked restore succeeds with zero lockfile drift.
- `CI=true` build produces zero warnings.
- Axis inversion (`AllowNegativeTravel`, `InvertX`/`InvertY`), `SwapXY` bounds checking, and golden G-code tests are green.
- CI, CodeQL, Dependabot, and tagged release workflows validate cleanly.

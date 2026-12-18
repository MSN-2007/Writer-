# Integrator / Lead

## Owned Files
- `3DWriter/Form1.cs`, `3DWriter/Form1.Designer.cs`
- `3DWriter/Core/PlotSessionService.cs`, `3DWriter/Core/DiagnosticLog.cs`
- `3DWriter.Tests/SessionAndDiagnosticTests.cs`
- `CHANGELOG.md`, `version.txt`, `3DWriter/AssemblyInfo.cs` (or project version metadata)
- `README.md`, `AGENTS.md`, `docs/**`

## Forbidden Files
- `3DWriter/fonts/**` (treat shipped `.cmf` font assets as immutable unless explicitly scheduled)
- Bypassing workstream ownership on `Core/GCodeGenerator.cs`, `Core/DocumentImporter.cs`, or `Core/SafeConfigStorage.cs` without coordinating a contract PR

## Non-Goals
- Re-implementing core G-code, layout, or storage logic inside `Form1.cs` (keep `Form1.cs` thin and delegate to `PlotSessionService` / `Core/`)
- Claiming physical GRBL hardware validation before running `docs/hardware-testing.md` on real hardware

## Dependencies
- Merges last (`Agent A -> Agent C -> Agent B -> Integrator / UI & Packaging`).
- Resolves any cross-workstream contract PRs (`docs/contracts/*.schema.json`) before downstream branches rebase.

## Test Plan
- Run full verification and release build:
  `pwsh scripts/verify.ps1 -Release`
- Run full test suite (including `SessionAndDiagnosticTests` and `FuzzAndBenchmarkTests`):
  `dotnet test 3DWriter.sln --no-restore -v minimal`
- Execute manual UI smoke checklist (`docs/ui-smoke-checklist.md`) before tagging a release.

## Acceptance Criteria
- Merge order (`Agent A -> Agent C -> Agent B -> Integrator`) completed cleanly with zero conflicts.
- `pwsh scripts/verify.ps1 -Release` passes (locked restore, zero warnings, `>= 80%` Core line & branch coverage, portable zip + `SHA256SUMS.txt` verified).
- `CHANGELOG.md` and `docs/` accurately reflect implemented behavior and clearly state whether physical hardware testing is pending.

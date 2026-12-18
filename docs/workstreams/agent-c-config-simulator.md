# Agent C — Config, Privacy, Migrations, & Simulator

## Owned Files
- `3DWriter/Core/SafeConfigStorage.cs`
- `3DWriter/Core/AppSettings.cs`
- `3DWriter/Core/PagePreset.cs`
- `3DWriter/Core/GCodeSimulator.cs`
- `3DWriter.Tests/HardeningTests.cs`
- `3DWriter.Tests/GCodeSimulatorAndProfileTests.cs`

## Forbidden Files
- `.github/**`, `Directory.*.props`, `global.json`, `scripts/**`
- `3DWriter/Core/GCodeGenerator.cs`, `3DWriter/Core/TextLayoutEngine.cs`, `3DWriter/Core/DocumentImporter.cs`
- `3DWriter/Form1.cs`, `3DWriter/Form1.Designer.cs`
- `3DWriter/fonts/**`

## Non-Goals
- `Form1.Designer.cs` or UI control layout
- Document import, word-wrap, or equation parsing
- CI workflow authoring

## Dependencies
- Merges after **Agent A** (`Agent A -> Agent C -> Agent B -> Integrator`).
- Coordinates `MachineProfile` / `AppSettings` / `PagePreset` JSON schemas with `docs/contracts/*.schema.json`.

## Test Plan
- Run hardening and simulator test suites:
  `dotnet test 3DWriter.sln --no-restore --filter "FullyQualifiedName~HardeningTests|FullyQualifiedName~GCodeSimulatorAndProfileTests"`
- Verify atomic writes, `.bak` recovery, `.corrupt` preservation, `%LocalAppData%\3DWriter` writable root fallback, `RememberInputText` privacy scrubbing, schema version migrations (including legacy 1.6-style configs), and simulator differential / `G4 S` / `M2` checks.

## Acceptance Criteria
- Schema migrations and `.bak`/`.corrupt` recovery pass all edge cases.
- Privacy scrub clears persisted input text when `RememberInputText` is `false`.
- Simulator differential tests and `G4 S` / `M2` / bounds checks are green.

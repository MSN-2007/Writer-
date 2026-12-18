# Parallel Workstreams & Merge Order

Start with **2–3 focused agents** (not 8) using separate git worktrees (`git worktree add ../3DWriter-<task> -b agent/<task-id> main`).

## Workstream Split
### Agent A — Platform / CI + Core G-Code, Bounds, & Profile
- **Owned files**: `.github/**`, `Directory.*.props`, `global.json`, `scripts/`, `Core/MachineProfile.cs`, `Core/GCodeGenerator.cs`, `GCodeGeneratorTests.cs`, `GoldenGCodeTests.cs`
- **Non-goals**: DOCX/PDF parsing, `Form1.cs` layout
- **Acceptance**: Locked restore, `CI=true` zero warnings, axis/bounds/golden tests green.

### Agent B — Layout, Equations, & Document Import
- **Owned files**: `Core/TextLayoutEngine.cs`, `Core/EquationParser.cs`, `Core/DocumentImporter.cs`, `Core/CharacterFilter.cs`, `Core/HandwritingVariation.cs`, `ImportFixtureTests.cs`, `Phase4And5Tests.cs`
- **Non-goals**: G-code emission, config persistence
- **Acceptance**: Real PDF/DOCX fixtures pass, size caps enforced, Greek filtered everywhere.

### Agent C — Config, Privacy, Migrations, & Simulator
- **Owned files**: `Core/SafeConfigStorage.cs`, `Core/AppSettings.cs`, `Core/PagePreset.cs`, `Core/GCodeSimulator.cs`, `HardeningTests.cs`, `GCodeSimulatorAndProfileTests.cs`
- **Non-goals**: `Form1.Designer.cs`
- **Acceptance**: Schema migration, `.bak`/`.corrupt` recovery, privacy scrub, simulator differential & `G4 S` / `M2` tests green.

### Integrator / Lead
- **Owned files**: `Form1.cs`, `Form1.Designer.cs`, `CHANGELOG.md`, `version.txt`, `AssemblyInfo.cs`, `README.md`, `AGENTS.md`
- **Responsibilities**: Merge order (`Agent A -> Agent C -> Agent B -> UI/Packaging`), resolve contract PRs, run full `pwsh scripts/verify.ps1 -Release`, tag releases.

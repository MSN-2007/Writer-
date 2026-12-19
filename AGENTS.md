# AGENTS.md — Multi-Agent & Contributor Guide

This repository is a `.NET 8.0` Windows Forms fork of [boy1dr/3DWriter](https://github.com/boy1dr/3DWriter) adapted into a **GRBL Pen-Plotter Handwriting Generator**.

## 1. Repository Map & Data Flow
```
  Input (.txt/.docx/.pdf or TextBox, with optional [PAGE BREAK] / [PAUSE] / [PAUSE N] markers)
    └─> DocumentImporter (size-capped, plain text + DOCX DocumentTables)
          └─> CharacterFilter (removes emojis, Greek letters, unsupported glyphs; preserves \f)
                └─> PlotSessionService / TextLayoutEngine (word-wrap, equations, tables, pagination, pauses)
                      ├─> Preview (WinForms Form1 / Avalonia PreviewControl + FontGallery)
                      └─> GCodeGenerator (bounds check, AllowNegativeTravel, collinear merge, GRBL emit)
                            ├─> UgsLauncher (managed jobs/ export; combined multi-page jobs; launches UGS)
                            ├─> GrblStreamer (direct serial COM/USB streaming, ok/error/M0 Hold + ~ resume)
                            └─> .gcode file(s) ──> GCodeSimulator (independent .gcode parser & metrics)
```

- `3DWriter/Core/`: **Pure, UI-independent** plotting, layout, import, config, and simulation engine. Must never reference `System.Windows.Forms` UI controls or dialogs.
- `3DWriter/`: Thin WinForms shell (`Form1.cs`, `MachineProfileForm.cs`, `GCodeSimulatorForm.cs`, `AboutBox1.cs`).
- `3DWriter.Tests/`: xUnit core, golden G-code, differential simulator, import fixture, config migration, and fuzz/benchmark tests.
- `docs/`: Architecture, JSON schema contracts, GRBL dialect spec, workstream briefs, hardware dry-run checklist, UI smoke checklist.
- `scripts/verify.ps1`: Local pre-PR verification script.
- `scripts/check-coverage.ps1`: Enforces the >=80% Core line-coverage gate.
- `scripts/release-pack.ps1`: Verifies a publish folder and packages it into a zip.
- `docs/release.md`: Release/tag/checksum process and packaging constraints.

## 2. Exact Build, Test, & Format Commands
```powershell
dotnet restore 3DWriter.sln --locked-mode
dotnet build 3DWriter.sln --no-restore --configuration Debug
dotnet test 3DWriter.sln --no-build --configuration Debug --verbosity minimal
# Fast targeted test runs for parallel agents:
dotnet test 3DWriter.sln --no-build --filter "FullyQualifiedName~Phase2And3Tests"
dotnet test 3DWriter.sln --no-build --filter "FullyQualifiedName~GCodeGeneratorTests"
dotnet format 3DWriter.sln --no-restore --verify-no-changes
pwsh scripts/verify.ps1 -Release -SkipFormat
# After collecting coverage:
pwsh scripts/check-coverage.ps1 -ResultsPath TestResults -MinLineCoverage 0.80
```

## 3. Core vs. UI Boundaries
- All business logic, bounds validation, pagination, G-code emission, G-code simulation, config persistence, and export orchestration belong in `3DWriter/Core/` (including `PlotSessionService`).
- `Form1.cs` only binds controls, runs debounced preview scheduling, shows dialogs, and delegates work to `3DWriter/Core/`.

## 4. Owned & Forbidden Files
| Category | Files | Rule |
|----------|-------|------|
| **Immutable** | `3DWriter/fonts/**` | **NEVER modify.** |
| **Single-Owner UI** | `Form1.cs`, `Form1.Designer.cs`, `Form1.resx` | Only one owner/PR at a time after core APIs settle. |
| **Single-Owner Core** | `GCodeGenerator.cs`, `MachineProfile.cs`, `AppSettings.cs` | Contract-first changes only (update schema, callers, tests together). |
| **Governance & Lockfiles** | `.github/**`, `Directory.*.props`, `global.json`, `**/packages.lock.json` | Platform/Integrator owner only. |
| **Uncommitted State** | `machine_profile.json`, `app_settings.json`, `presets/`, `bin/`, `obj/` | Gitignored; never commit. |

## 5. Parallel Agent Workflow & Integrator Role
- **One task = one issue = one branch & git worktree**:
  ```powershell
  git worktree add ../3DWriter-<task> -b agent/<task-id> main
  ```
- **Never push directly to `main`**: Open a PR using `.github/PULL_REQUEST_TEMPLATE.md` targeting `main`.
- **Integrator / Lead Role**: Merges approved PRs in dependency order, resolves cross-workstream conflicts, runs full CI (`Debug` + `Release` + coverage), and manages `version.txt`, `AssemblyInfo.cs`, `CHANGELOG.md`, and release tags.

## 6. Current Feature State (2026-12-20)
- Automated suite: **78/78 passing** (Debug/Release), with `pwsh scripts/verify.ps1 -Release -SkipFormat` green.
- Hardware bench status: Connected to `COM5` (`Grbl 1.1h`, `[OPT:V,15,128]`), fixed Arduino DTR boot-wait in `SerialGrblTransport`, and streamed `test.gcode` (`27/27` lines) + servo sweep (`M3 S0..S1000`, `M5`) cleanly. Physical pen-on-paper calibration and GRBL-Servo/CoreXY firmware verification are still pending.
- UI & Web: Both WinForms (`3DWriter`) and Avalonia (`3DWriter.Avalonia`) include inline Hershey Font dropdown sentence previews, visual G-Code Simulators (`GCodeSimulatorForm` / `GCodeSimulatorWindow`), **Set Home** (`G92 X0 Y0`) / **Reset Home** (`G0 X0 Y0` + `G92.1`), Dark/Light theme, and **Stream to Machine**. A browser-based `3DWriter.Web` app is maintained on the `web-app` branch.
- Direct Serial Streaming: `GrblStreamer` (`System.IO.Ports` `8.0.0`) streams G-code directly over USB serial (`WaitForGrblBoot`, `ok`/`error:`/`ALARM:`, `M0` Hold + `~` resume, `!`/`0x18` + pen-up abort) from WinForms **Stream to Machine**, Avalonia **Stream to Machine (Serial)**, and `3DWriter.Cli stream` / `write --port`.
- CLI: `3DWriter.Cli` supports `write <file.pdf|.docx|.txt> [--send-ugs | --port <COM3>]`, `stream`, `ports`, `generate`, `simulate`, `fonts`, `info`.
- Diagnostics & Packaging: `DiagnosticLog.ExportDiagnosticBundle` creates diagnostic `.zip` bundles; `scripts/installer.iss` provides Inno Setup Windows installer packaging; `.github/workflows/codeql.yml` configures C# CodeQL analysis.
- UGS: managed `jobs/` exports, `.exe`/`.jar`/`.app` launch, combined M0 job for split exports, immediate child-failure detection, empty-combined rejection, all generated files reported, no fallback when a configured UGS path is missing, and failure results instead of thrown exceptions for jobs-directory/write errors.
- Pause/Break: `[PAUSE]`/`[PAUSE N]`/`[STOP]`/`[PAGE BREAK]`; per-page calibration layouts; Avalonia can send the calibration; WinForms calibration updates preview/nav and can be simulated/sent without regenerating the document; simulator counts M1 as a page pause; combined headers use the custom page-break command.
- Find: highlights the selected match, uses the query length for the selection, and restarts from the caret when the user moves it.
- Docs/commits: latest hardening is `b59cb6c` (`Fix UGS launch failures, calibration pages, and find selection`); prior multi-page UGS fix is `57bf145`.

## 7. Definition of Done & Safety Rules
1. `pwsh scripts/verify.ps1` passes (`0` warnings, `0` errors, formatting clean, `git diff --check` clean).
2. Automated tests added/updated for every behavior change (core coverage target >= 80%).
3. `CultureInfo.InvariantCulture` used for all numeric parsing/formatting (`.` decimal separator, never `,`).
4. **No Hardware Claims**: Never claim real hardware has been tested unless a physical dry run & plot have actually been executed. Keep machine defaults labeled as unverified placeholders.
5. **No Secrets**: Never commit tokens, credentials, or private user documents.

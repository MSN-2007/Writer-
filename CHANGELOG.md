# Changelog

All notable changes to this GRBL Pen-Plotter fork of `3DWriter` are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]
### Added
- **Release & CI Automation**:
  - Tagged `.github/workflows/release.yml` (`v*` tags) with `--locked-mode` restore, Release test execution, framework-dependent `win-x64` portable zip packaging, `SHA256SUMS.txt` generation, and GitHub Release publishing.
  - Updated `.github/workflows/ci.yml` to enforce `>= 80%` line and branch coverage on `[3DWriter]_3DWriter.Core.*` from Cobertura XML.
  - Added `.github/workflows/codeql.yml` (`csharp` static analysis) and `.github/dependabot.yml` (`nuget` and `github-actions` updates).
- **Observability & Headless Testability**:
  - Added `Core/DiagnosticLog.cs` for capped/rotating `diagnostic.log` output under `SafeConfigStorage.WritableRoot` and wired it into `Form1.SaveSettings`.
  - Extracted table-clear-on-edit, preset-overwrite, and export-conflict checks into `PlotSessionService` with headless unit tests in `3DWriter.Tests/SessionAndDiagnosticTests.cs` (including a legacy 1.6-style config migration fixture).
- **Governance & Workstream Documentation**:
  - Split `docs/workstreams/README.md` into dedicated per-workstream briefs (`agent-a-gcode-ci.md`, `agent-b-layout-import.md`, `agent-c-config-simulator.md`, `integrator.md`) covering owned/forbidden files, non-goals, dependencies, test plans, and acceptance criteria.
- **Direct UGS & Pause/Break Workflow**:
  - Added `UgsLauncher` with managed `jobs/` exports, auto-discovery/configured UGS paths, `.exe`/`.jar`/`.app` launch, combined multi-page jobs, immediate-failure detection, and clear failure messages.
  - Added `[PAUSE]`/`[PAUSE N]`/`[STOP]`/`[PAGE BREAK]` support, pause/break calibration pages, per-page calibration previews, and calibration-aware Simulate/Send in both UIs.
  - Fixed find highlighting/selection and caret-aware next/previous navigation; dark-theme persistence; M1 page-pause simulation; custom page-break command headers.

### Status
- **Physical hardware testing is still pending**: all GRBL plotting, pen-lift dwell, and bounds checks have been verified via unit, golden, and simulator tests only; on-machine validation per `docs/hardware-testing.md` remains to be run on physical GRBL hardware.

## [2.0.0.0] - 2026-12-19
### Added
- **Phase 1**: Migrated to `.NET 8.0` WinForms, added `MachineProfile` JSON persistence, GRBL-only G-code generator (`G21`, `G90`, `G92 X0 Y0`, configurable Pen Up/Down + `G4` dwell, `M2`), collinear stroke simplification, strict bounds checking, Calibration Page, and built-in G-Code Simulator.
- **Phase 2**: Page sizes (`A4`, `A5`, `Letter`, `Custom`), L/R/T/B margins, ruled line pitch, JSON page presets (`presets/`), word-wrap & pagination, per-page and `M0` combined export, and seeded handwriting variation.
- **Phase 3**: `.txt`, `.docx`, and `.pdf` document import (`DocumentFormat.OpenXml`, `PdfPig`) and always-on character filter with red highlighting and skip report.
- **Phase 4**: `300 ms` debounced async live preview (`Task.Run` with stale-render cancellation).
- **Phase 5**: Optional DOCX table grid/cell rendering and linear equation superscripts/subscripts (`[EQ]` marker when disabled).
- **Hardening & Governance**:
  - `AllowNegativeTravel` explicit guard for axis inversion (`InvertX`/`InvertY`), `SwapXY` machine bounds enforcement.
  - `SafeConfigStorage` atomic writes, `.bak` recovery, `.corrupt` preservation, writable root fallback (`%LocalAppData%\3DWriter`), and `RememberInputText` privacy default (`false` with load-time scrub).
  - `SchemaVersion` tracking in `MachineProfile`, `AppSettings`, and `PagePreset`.
  - `PlotSessionService` headless orchestration extracted from `Form1`.
  - Import file size cap (`20 MB` default) in `DocumentImporter`.
  - `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `packages.lock.json`, `.github/workflows/ci.yml`, `.github/workflows/nightly.yml`, `CODEOWNERS`, issue/PR templates, `scripts/verify.ps1`, `scripts/check-coverage.ps1`, and `docs/`.
  - Core coverage gate (`scripts/check-coverage.ps1`, 80% minimum) runs in CI after the coverage collection.
  - Tagged `release.yml` packaging: `win-x64` framework-dependent portable zip, publish verification (`3DWriter.exe`, DLL, runtime config, `.cmf` fonts), SHA-256, GitHub release, and `scripts/release-pack.ps1`; `docs/release.md` documents the process and the self-contained alternative.
- **Licensing**: Added `LICENSE-APACHE-2.0.txt` and `NOTICE` for upstream `boy1dr/3DWriter` attribution alongside MIT `LICENSE` for fork additions.

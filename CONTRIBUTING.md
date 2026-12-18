# Contributing to 3DWriter (GRBL Pen-Plotter Fork)

Thank you for contributing! Please follow these guidelines to keep the codebase safe, deterministic, and easy to review.

## Workflow
1. **Start from an Issue**: Every change maps to a scoped issue (`.github/ISSUE_TEMPLATE/agent-task.yml`) listing allowed files, forbidden files, acceptance criteria, and required tests.
2. **Use an Isolated Branch / Worktree**:
   ```powershell
   git worktree add ../3DWriter-<task> -b agent/<task-id> main
   ```
   Do not commit directly to `main`.
3. **Respect Boundaries**:
   - Keep `3DWriter/Core/` free of WinForms UI dependencies (`System.Windows.Forms`).
   - Do not modify `3DWriter/fonts/**`.
   - Do not modify `packages.lock.json`, `Directory.*.props`, or `.github/**` unless your task explicitly owns platform/dependency changes.
4. **Contract-First Shared Changes**:
   - Any change to `MachineProfile`, `AppSettings`, `PagePreset`, or `GCodeGenerationOptions` must update `docs/contracts/*.schema.json`, `SchemaVersion` migration logic, all callers, and unit tests in the same PR.
5. **Run Local Verification Before Opening a PR**:
   ```powershell
   pwsh scripts/verify.ps1 -Release
   ```
   If you collected coverage, also run the Core gate:
   ```powershell
   pwsh scripts/check-coverage.ps1 -ResultsPath TestResults -MinLineCoverage 0.80
   ```
6. **Open a Small, Scoped PR**:
   - Target `<= 400` lines changed where practical.
   - Fill out `.github/PULL_REQUEST_TEMPLATE.md`.
   - Wait for CI (`windows-latest`) and `@CODEOWNERS` / Integrator review.

## Target Engineering Metrics
- **CI Duration**: `< 5–8 minutes`
- **Unit Test Runtime**: `< 30 seconds`
- **PR Size**: `<= 400 lines` (excluding generated lockfiles/fixtures)
- **Flaky-Test Rate**: `0%`
- **Core Coverage Gate**: `>= 80%` line/branch coverage on `3DWriter.Core`

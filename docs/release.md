# Release Process

This document describes how to cut a 3DWriter release. The release workflow is
packaging and publishing only: it does **not** prove that the hardware, pen, servo,
or G-code is physically correct. A separate dry run is required before any
"hardware tested" claim.

## Prerequisites

- .NET 8.0 SDK (see `global.json`).
- Clean working tree and green local verification:

  ```powershell
  pwsh scripts/verify.ps1 -Release
  ```

- If you collected coverage, the Core gate must pass:

  ```powershell
  pwsh scripts/check-coverage.ps1 -ResultsPath TestResults -MinLineCoverage 0.80
  ```

- Update `CHANGELOG.md` and the application version before tagging. Keep the
  "no hardware testing" statement accurate.
- Decide the deployment model. The default release is **framework-dependent**
  (`win-x64`, .NET 8 Desktop Runtime required). If the target machines do not have
  that runtime, publish a self-contained build instead (see below) or add a separate
  artifact; do not silently change the default without documenting it.

## Cut a Release

1. Update `CHANGELOG.md` and the version. Commit the release commit on `main`.
2. Run `pwsh scripts/verify.ps1 -Release` and confirm 48/48 tests (or the current
   suite count) pass with 0 warnings/0 errors.
3. Create and push an annotated tag matching the workflow trigger:

   ```powershell
   git tag -a v2.0.1 -m "Release 2.0.1"
   git push origin main
   git push origin v2.0.1
   ```

4. The `Release` workflow (`.github/workflows/release.yml`) will:
   - restore with lockfiles, build Release, and run the Release tests;
   - publish a Windows framework-dependent portable build (no extra RID; keeps
   `packages.lock.json` stable);
   - verify `3DWriter.exe`, `3DWriter.dll`, `3DWriter.runtimeconfig.json`, and at least one `.cmf` font;
   - zip the portable folder and compute a SHA-256;
   - upload a workflow artifact and create a GitHub release with the checksum and a
     clear "packaging does not prove hardware readiness" disclaimer.
5. Download the release zip and inspect it on a clean Windows machine. Confirm the
   executable runs and the fonts folder is present. This is a packaging smoke test,
   not a hardware test.

## Self-Contained Alternative

For machines without the .NET 8 Desktop Runtime, publish self-contained instead:

```powershell
dotnet publish 3DWriter/3DWriter.csproj -c Release -r win-x64 --self-contained true -o artifacts/portable-selfcontained
```

This is larger (roughly 178 MB locally with symbols/debug files in the output
folder) and should be documented as a separate artifact if used. This is the one
place an explicit RID is required; it can update `packages.lock.json` locally, so
revert the lockfile if you only need a local artifact. Test it on a clean Windows
machine before relying on it.

## Local Packaging Check

```powershell
dotnet publish 3DWriter/3DWriter.csproj -c Release --self-contained false -o artifacts/portable
pwsh scripts/release-pack.ps1 -PublishPath artifacts/portable -OutputPath artifacts/3DWriter-local-win-x64.zip
```

The script fails if the executable, runtime config, or `.cmf` fonts are missing, so a
bad publish cannot be zipped silently.

Verified locally: the no-RID framework-dependent publish exits 0, produces
`3DWriter.exe` plus 32 `.cmf` font files, and leaves `packages.lock.json`
unchanged.

## Post-Release / Rollback

- Record the actual hardware dry run separately in `docs/hardware-testing.md`. Do not
  mark the release "hardware tested" until that record exists.
- If a release must be withdrawn, delete the GitHub release and tag, fix the issue on
  `main`, and cut a new tag (never move a published tag silently).
- Keep the old zip/artifact until the replacement is verified.
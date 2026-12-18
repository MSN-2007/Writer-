# Agent B — Layout, Equations, & Document Import

## Owned Files
- `3DWriter/Core/TextLayoutEngine.cs`
- `3DWriter/Core/EquationParser.cs`
- `3DWriter/Core/DocumentImporter.cs`
- `3DWriter/Core/CharacterFilter.cs`
- `3DWriter/Core/HandwritingVariation.cs`
- `3DWriter.Tests/ImportFixtureTests.cs`
- `3DWriter.Tests/Phase2And3Tests.cs`
- `3DWriter.Tests/Phase4And5Tests.cs`

## Forbidden Files
- `.github/**`, `Directory.*.props`, `global.json`, `scripts/**`
- `3DWriter/Core/GCodeGenerator.cs`, `3DWriter/Core/MachineProfile.cs`, `3DWriter/Core/GCodeSimulator.cs`
- `3DWriter/Core/SafeConfigStorage.cs`, `3DWriter/Core/AppSettings.cs`, `3DWriter/Core/PagePreset.cs`
- `3DWriter/Form1.cs`, `3DWriter/Form1.Designer.cs`
- `3DWriter/fonts/**`

## Non-Goals
- GRBL G-code emission or machine bounds enforcement
- Config persistence, schema migrations, or privacy scrubbing
- WinForms UI wiring or `Form1.Designer.cs` edits

## Dependencies
- Merges after **Agent A** and **Agent C** (`Agent A -> Agent C -> Agent B -> Integrator`).
- Consumes `PagePreset` and `AppSettings` contracts from Agent C without modifying their schemas.

## Test Plan
- Run import and layout/equation test suites:
  `dotnet test 3DWriter.sln --no-restore --filter "FullyQualifiedName~ImportFixtureTests|FullyQualifiedName~Phase2And3Tests|FullyQualifiedName~Phase4And5Tests"`
- Verify real `.txt`, `.docx`, and `.pdf` fixture imports, 20 MB file size cap enforcement, table cell layout, and `[EQ]` / superscript / subscript rendering.

## Acceptance Criteria
- Real PDF/DOCX/TXT fixtures pass deterministically.
- Import file size caps are enforced cleanly without unbounded memory growth.
- Unsupported/Greek characters are filtered consistently across plain text, tables, and equations.
- All layout, pagination, and handwriting variation tests are green.

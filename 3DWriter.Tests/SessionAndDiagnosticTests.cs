using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class SessionAndDiagnosticTests
    {
        [Theory]
        [InlineData(true, 1, true)]
        [InlineData(true, 3, true)]
        [InlineData(true, 0, false)]
        [InlineData(false, 2, false)]
        [InlineData(false, 0, false)]
        public void ShouldClearImportedTablesOnEdit_ReturnsExpectedDecision(
            bool isTextInputEdited,
            int importedTableCount,
            bool expected)
        {
            Assert.Equal(expected, PlotSessionService.ShouldClearImportedTablesOnEdit(isTextInputEdited, importedTableCount));
        }

        [Fact]
        public void WouldOverwritePreset_DetectsExistingAndMissingPresets()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_presets_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                PagePresetStore.EnsureDefaultPresets(tempDir);

                Assert.False(PlotSessionService.WouldOverwritePreset(null, tempDir));
                Assert.False(PlotSessionService.WouldOverwritePreset("   ", tempDir));
                Assert.False(PlotSessionService.WouldOverwritePreset("Brand New Preset", tempDir));

                PagePresetStore.SavePreset(new PagePreset
                {
                    PresetName = "Custom A5",
                    PageWidthMm = 148,
                    PageHeightMm = 210
                }, tempDir);

                Assert.True(PlotSessionService.WouldOverwritePreset("Custom A5", tempDir));
                Assert.True(PlotSessionService.WouldOverwritePreset("  custom a5  ", tempDir));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void FindExportConflicts_ReturnsOnlyExistingFileNames()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_export_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string page1 = Path.Combine(tempDir, "job1.gcode");
                string page2 = Path.Combine(tempDir, "job2.gcode");
                string page3 = Path.Combine(tempDir, "job3.gcode");

                File.WriteAllText(page1, "G0 X0 Y0");
                File.WriteAllText(page3, "G0 X1 Y1");

                var planned = new List<(string FilePath, string Content)>
                {
                    (page1, "new1"),
                    (page2, "new2"),
                    (page3, "new3")
                };

                IReadOnlyList<string> conflicts = PlotSessionService.FindExportConflicts(planned);
                Assert.Equal(2, conflicts.Count);
                Assert.Equal("job1.gcode", conflicts[0]);
                Assert.Equal("job3.gcode", conflicts[1]);

                IReadOnlyList<string> noConflicts = PlotSessionService.FindExportConflicts(new[] { (page2, "new2") });
                Assert.Empty(noConflicts);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void DiagnosticLog_WritesRotatesAndNeverThrowsOnInvalidPath()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_diag_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string logPath = Path.Combine(tempDir, DiagnosticLog.LogFileName);

                DiagnosticLog.LogError(
                    "SaveSettings",
                    "Failed to save settings on close.",
                    new InvalidOperationException("Disk full simulation"),
                    logPath,
                    maxBytes: 256);

                Assert.True(File.Exists(logPath));
                string firstContent = File.ReadAllText(logPath);
                Assert.Contains("[ERROR] [SaveSettings]", firstContent);
                Assert.Contains("Failed to save settings on close.", firstContent);
                Assert.Contains("Disk full simulation", firstContent);

                // Trigger rotation by exceeding the 256-byte cap
                DiagnosticLog.LogError(
                    "Import",
                    new string('X', 300),
                    null,
                    logPath,
                    maxBytes: 256);

                string rotatedPath = logPath + ".1";
                Assert.True(File.Exists(rotatedPath));
                Assert.True(File.Exists(logPath));
                Assert.Contains("SaveSettings", File.ReadAllText(rotatedPath));
                Assert.Contains("[Import]", File.ReadAllText(logPath));

                // Passing a file path whose parent is an existing regular file must not throw
                string blockingFile = Path.Combine(tempDir, "not_a_directory");
                File.WriteAllText(blockingFile, "lock");
                string invalidLogPath = Path.Combine(blockingFile, DiagnosticLog.LogFileName);
                Exception? recorded = Record.Exception(() =>
                    DiagnosticLog.LogError("Layout", "Should not throw", new Exception("boom"), invalidLogPath));
                Assert.Null(recorded);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AppSettings_Legacy16ConfigMigrationFixture_NormalizesAndScrubsLegacyConfig()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_mig_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string settingsPath = Path.Combine(tempDir, "app_settings.json");

                // Legacy 1.6-style config: no SchemaVersion, missing newer layout/preset fields,
                // out-of-range PreviewMultiplier, and leftover InputText without RememberInputText.
                const string legacyJson = """
                {
                  "DefaultFont": "scripts",
                  "PageWidthMm": 215.9,
                  "PageHeightMm": 279.4,
                  "OffsetXMm": 15.0,
                  "OffsetYMm": 25.0,
                  "TravelSpeedMmPerSec": 100.0,
                  "DrawSpeedMmPerSec": 45.0,
                  "FontScale": 0.25,
                  "PreviewMultiplier": 99,
                  "InputText": "Legacy 1.6 private draft"
                }
                """;
                File.WriteAllText(settingsPath, legacyJson);

                MachineProfile profile = new MachineProfile();
                AppSettings migrated = AppSettings.LoadOrCreateDefault(profile, settingsPath);

                Assert.Equal(AppSettings.CurrentSchemaVersion, migrated.SchemaVersion);
                Assert.Equal("scripts", migrated.DefaultFont);
                Assert.Equal("Default A4", migrated.LastPresetName);
                Assert.Equal(215.9, migrated.PageWidthMm);
                Assert.Equal(279.4, migrated.PageHeightMm);
                Assert.Equal(15.0, migrated.OffsetXMm);
                Assert.Equal(25.0, migrated.OffsetYMm);
                Assert.Equal(0.25, migrated.FontScale);
                Assert.Equal(2, migrated.PreviewMultiplier);
                Assert.False(migrated.RememberInputText);
                Assert.Equal("Welcome to 3DWriter!", migrated.InputText);

                // Verify migrated file persisted on disk with SchemaVersion=1 and scrubbed InputText
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                Assert.Equal(AppSettings.CurrentSchemaVersion, doc.RootElement.GetProperty("SchemaVersion").GetInt32());
                Assert.Equal(string.Empty, doc.RootElement.GetProperty("InputText").GetString());
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void DiagnosticLog_HandlesNullCategoryMessageThrownExceptionAndNoRotation()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_diag_edge_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string logPath = Path.Combine(tempDir, DiagnosticLog.LogFileName);

                Exception thrown;
                try
                {
                    throw new IOException("Simulated IO failure");
                }
                catch (Exception ex)
                {
                    thrown = ex;
                }

                DiagnosticLog.LogError("  ", null!, thrown, logPath, maxBytes: 0);
                DiagnosticLog.LogError("Layout", "Second entry without rotation", null, logPath, maxBytes: 0);

                string content = File.ReadAllText(logPath);
                Assert.Contains("[General]", content);
                Assert.Contains("Simulated IO failure", content);
                Assert.Contains("Second entry without rotation", content);
                Assert.False(File.Exists(logPath + ".1"));
                Assert.EndsWith(DiagnosticLog.LogFileName, DiagnosticLog.DefaultLogPath);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void PlotSessionService_ValidatesArgumentsAndHandlesLayoutErrorAndExportPlanning()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            HersheyFont font = HersheyFont.LoadByName(fontsDir, "cursive");
            var preset = new PagePreset();
            var options = new GCodeGenerationOptions();

            Assert.Throws<ArgumentNullException>(() => PlotSessionService.Execute("hi", null!, preset, options));
            Assert.Throws<ArgumentNullException>(() => PlotSessionService.Execute("hi", font, null!, options));
            Assert.Throws<ArgumentNullException>(() => PlotSessionService.Execute("hi", font, preset, null!));

            // Layout error path: tiny page cannot fit text
            var tinyPreset = new PagePreset
            {
                PageWidthMm = 5,
                PageHeightMm = 5,
                MarginLeftMm = 4,
                MarginRightMm = 4,
                MarginTopMm = 4,
                MarginBottomMm = 4,
                FontScale = 0.5
            };
            PlotSessionResult errorResult = PlotSessionService.Execute("Overflow", font, tinyPreset, options);
            Assert.True(errorResult.LayoutResult.HasError);
            Assert.False(errorResult.GCodeResult.Success);
            Assert.NotNull(errorResult.GCodeResult.BoundsError);

            // Null rawText path
            PlotSessionResult emptyTextResult = PlotSessionService.Execute(null!, font, preset, options);
            Assert.True(emptyTextResult.GCodeResult.Success);

            // PlanExportFiles branches
            Assert.Throws<ArgumentException>(() => PlotSessionService.PlanExportFiles(" ", new MultiPageGCodeResult(), false));
            Assert.Throws<ArgumentNullException>(() => PlotSessionService.PlanExportFiles("out.gcode", null!, false));
            Assert.Throws<ArgumentNullException>(() => PlotSessionService.FindExportConflicts(null!));

            Assert.Empty(PlotSessionService.PlanExportFiles("out.gcode", new MultiPageGCodeResult(), false));

            var singlePage = new MultiPageGCodeResult
            {
                PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = "G0 X0 Y0" } }
            };
            var singlePlanned = PlotSessionService.PlanExportFiles(@"C:\tmp\out.gcode", singlePage, false);
            Assert.Single(singlePlanned);

            var multiPage = new MultiPageGCodeResult
            {
                PageOutputs = new[]
                {
                    new PageGCodeOutput { PageNumber = 1, GCode = "P1" },
                    new PageGCodeOutput { PageNumber = 2, GCode = "P2" }
                },
                CombinedGCodeWithM0 = "P1\nM0\nP2"
            };
            var combinedPlanned = PlotSessionService.PlanExportFiles(@"C:\tmp\out.gcode", multiPage, true);
            Assert.Single(combinedPlanned);
            Assert.Equal("P1\nM0\nP2", combinedPlanned[0].Content);

            var splitPlanned = PlotSessionService.PlanExportFiles(@"C:\tmp\out.gcode", multiPage, false);
            Assert.Equal(2, splitPlanned.Count);
            Assert.Empty(PlotSessionService.FindExportConflicts(new[] { (" ", "x") }));
        }

        [Fact]
        public void AppSettings_And_PagePreset_And_SafeConfigStorage_CoverNormalizationAndBackupRecovery()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_norm_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                MachineProfile profile = new MachineProfile();
                string missingPath = Path.Combine(tempDir, "new_settings.json");
                AppSettings created = AppSettings.LoadOrCreateDefault(profile, missingPath);
                Assert.True(File.Exists(missingPath));
                Assert.Equal(AppSettings.CurrentSchemaVersion, created.SchemaVersion);

                // Normalize out-of-range values
                created.SchemaVersion = 0;
                created.DefaultFont = " ";
                created.LastPresetName = "";
                created.PageWidthMm = -1;
                created.PageHeightMm = 0;
                created.OffsetXMm = -5;
                created.OffsetYMm = -5;
                created.MarginRightMm = -1;
                created.MarginBottomMm = -1;
                created.TravelSpeedMmPerSec = 0;
                created.DrawSpeedMmPerSec = -10;
                created.FontScale = 0;
                created.LineSpacingUnits = -2;
                created.RuledLinePitchMm = -1;
                created.PreviewMultiplier = 3;
                created.RememberInputText = true;
                created.InputText = null!;
                created.Normalize(profile);

                Assert.Equal(AppSettings.CurrentSchemaVersion, created.SchemaVersion);
                Assert.Equal("cursive", created.DefaultFont);
                Assert.Equal("Default A4", created.LastPresetName);
                Assert.Equal(profile.DefaultPageWidthMm, created.PageWidthMm);
                Assert.Equal(0, created.OffsetXMm);
                Assert.Equal(2, created.PreviewMultiplier);
                Assert.Equal("Welcome to 3DWriter!", created.InputText);

                created.Save(missingPath);
                AppSettings reloaded = AppSettings.LoadOrCreateDefault(profile, missingPath);
                Assert.True(reloaded.RememberInputText);

                // PagePreset.Normalize branches
                var badPreset = new PagePreset
                {
                    SchemaVersion = 0,
                    PresetName = " ",
                    PageSizeName = "",
                    PageWidthMm = 0,
                    PageHeightMm = -1,
                    MarginLeftMm = -1,
                    MarginRightMm = -1,
                    MarginTopMm = -1,
                    MarginBottomMm = -1,
                    FontName = "",
                    FontScale = 0,
                    LineSpacingMm = -1,
                    RuledLinePitchMm = -1
                };
                badPreset.Normalize();
                Assert.Equal(PagePreset.CurrentSchemaVersion, badPreset.SchemaVersion);
                Assert.Equal("Default A4", badPreset.PresetName);
                Assert.Equal("Custom", badPreset.PageSizeName);
                Assert.Equal(210.0, badPreset.PageWidthMm);

                // SafeConfigStorage backup recovery & corrupt preservation
                string target = Path.Combine(tempDir, "recover.json");
                File.WriteAllText(target, "{ invalid json");
                File.WriteAllText(target + ".bak", JsonSerializer.Serialize(new PagePreset { PresetName = "Recovered" }));

                PagePreset? recovered = SafeConfigStorage.LoadJsonWithBackup<PagePreset>(
                    target,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    out bool recoveredFromBackup);

                Assert.True(recoveredFromBackup);
                Assert.NotNull(recovered);
                Assert.Equal("Recovered", recovered!.PresetName);
                Assert.True(File.Exists(target + ".corrupt"));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}

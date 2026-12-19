using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class Phase2And3Tests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        [Fact]
        public void TextLayoutEngine_WordWrapsAndPaginatesAutomatically()
        {
            HersheyFont font = LoadCursiveFont();
            var preset = new PagePreset
            {
                PageWidthMm = 120,
                PageHeightMm = 90,
                MarginLeftMm = 10,
                MarginRightMm = 10,
                MarginTopMm = 10,
                MarginBottomMm = 10,
                FontScale = 0.2,
                LineSpacingMm = 4.0,
                RuledLinePitchMm = 0.0,
                HandwritingVariationPercent = 0,
                VariationSeed = 42
            };

            string text = string.Join("\n", Enumerable.Range(1, 14).Select(i => $"Line {i} with some words that wrap neatly"));
            PagedLayoutResult layout = TextLayoutEngine.LayoutText(text, font, preset, 0.05);

            Assert.True(layout.Pages.Count >= 2, $"Expected multiple pages, got {layout.Pages.Count}");
            Assert.All(layout.Pages, page =>
            {
                Assert.True(page.LineCount > 0);
                foreach (PlotPolyline poly in page.Polylines)
                {
                    foreach (PlotPoint pt in poly.Points)
                    {
                        Assert.InRange(pt.X, preset.MarginLeftMm - 0.1, preset.PageWidthMm - preset.MarginRightMm + 0.1);
                        Assert.InRange(pt.Y, preset.MarginTopMm - 0.1, preset.PageHeightMm - preset.MarginBottomMm + 0.1);
                    }
                }
            });
        }

        [Fact]
        public void TextLayoutEngine_RuledLinePitch_OverridesDefaultLineSpacing()
        {
            HersheyFont font = LoadCursiveFont();
            var preset = new PagePreset
            {
                FontScale = 0.16,
                LineSpacingMm = 1.0,
                RuledLinePitchMm = 8.0
            };

            double pitch = TextLayoutEngine.ComputeEffectiveLinePitchMm(font, preset);
            Assert.Equal(8.0, pitch, 5);
        }

        [Fact]
        public void TextLayoutEngine_HandwritingVariation_IsDeterministicWithSameSeed()
        {
            HersheyFont font = LoadCursiveFont();
            var presetA = new PagePreset
            {
                PageWidthMm = 210,
                PageHeightMm = 297,
                MarginLeftMm = 20,
                MarginRightMm = 20,
                MarginTopMm = 20,
                MarginBottomMm = 20,
                FontScale = 0.2,
                HandwritingVariationPercent = 40,
                VariationSeed = 12345
            };

            var presetB = presetA.Clone();
            var presetDifferentSeed = presetA.Clone();
            presetDifferentSeed.VariationSeed = 99999;

            PagedLayoutResult runA = TextLayoutEngine.LayoutText("Hello world", font, presetA, 0.05);
            PagedLayoutResult runB = TextLayoutEngine.LayoutText("Hello world", font, presetB, 0.05);
            PagedLayoutResult runDiff = TextLayoutEngine.LayoutText("Hello world", font, presetDifferentSeed, 0.05);

            var ptsA = runA.Pages[0].Polylines.SelectMany(p => p.Points).ToList();
            var ptsB = runB.Pages[0].Polylines.SelectMany(p => p.Points).ToList();
            var ptsDiff = runDiff.Pages[0].Polylines.SelectMany(p => p.Points).ToList();

            Assert.Equal(ptsA.Count, ptsB.Count);
            for (int i = 0; i < ptsA.Count; i++)
            {
                Assert.Equal(ptsA[i].X, ptsB[i].X, 8);
                Assert.Equal(ptsA[i].Y, ptsB[i].Y, 8);
            }

            bool anyDifferent = ptsA.Zip(ptsDiff, (a, b) => Math.Abs(a.X - b.X) > 1e-4 || Math.Abs(a.Y - b.Y) > 1e-4).Any(x => x);
            Assert.True(anyDifferent, "Expected different seed to produce different handwriting jitter.");
        }

        [Fact]
        public void GCodeGenerator_MultiPage_ProducesSeparatePagesAndCombinedM0Pause()
        {
            HersheyFont font = LoadCursiveFont();
            var preset = new PagePreset
            {
                PageWidthMm = 120,
                PageHeightMm = 70,
                MarginLeftMm = 10,
                MarginRightMm = 10,
                MarginTopMm = 10,
                MarginBottomMm = 10,
                FontScale = 0.2,
                RuledLinePitchMm = 12.0,
                SingleFileWithM0 = true
            };

            var opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile(),
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                FontScale = preset.FontScale,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 40,
                DryRun = false,
                FontName = "cursive"
            };

            string text = "Page 1 line 1\nPage 1 line 2\nPage 1 line 3\nPage 1 line 4\nPage 2 line 1\nPage 2 line 2\nPage 2 line 3\nPage 2 line 4";
            PagedLayoutResult layout = TextLayoutEngine.LayoutText(text, font, preset, 0.05);
            Assert.True(layout.Pages.Count >= 2);

            MultiPageGCodeResult multi = GCodeGenerator.GeneratePages(layout, opts, buildCombinedWithM0: true);
            Assert.True(multi.Success, multi.BoundsError?.ToString());
            Assert.Equal(layout.Pages.Count, multi.PageOutputs.Count);

            GCodeSimulationResult combinedSim = GCodeSimulator.Simulate(
                multi.CombinedGCodeWithM0,
                opts.Profile.PenUpCommand,
                opts.Profile.PenDownCommand);

            Assert.True(combinedSim.EndedWithProgramEnd);
            Assert.Equal(layout.Pages.Count - 1, combinedSim.PagePauseCount);

            foreach (GCodeSegment seg in combinedSim.Segments)
            {
                Assert.InRange(seg.X1, 0, preset.PageWidthMm);
                Assert.InRange(seg.Y1, 0, preset.PageHeightMm);
                Assert.InRange(seg.X2, 0, preset.PageWidthMm);
                Assert.InRange(seg.Y2, 0, preset.PageHeightMm);
            }
        }

        [Fact]
        public void PagePresetStore_SavesListsLoadsAndDeletesJsonPresets()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_presets_" + Guid.NewGuid().ToString("N"));
            try
            {
                var preset = new PagePreset
                {
                    PresetName = "Test Ruled Sheet",
                    PageSizeName = "A4",
                    PageWidthMm = 210,
                    PageHeightMm = 297,
                    MarginLeftMm = 25,
                    MarginRightMm = 15,
                    MarginTopMm = 24,
                    MarginBottomMm = 20,
                    FontName = "futural",
                    FontScale = 0.16,
                    RuledLinePitchMm = 8.0,
                    HandwritingVariationPercent = 30,
                    VariationSeed = 777
                };

                PagePresetStore.SavePreset(preset, tempDir);
                var names = PagePresetStore.ListPresetNames(tempDir);
                Assert.Contains("Test Ruled Sheet", names);

                PagePreset? loaded = PagePresetStore.LoadPreset("Test Ruled Sheet", tempDir);
                Assert.NotNull(loaded);
                Assert.Equal(25, loaded!.MarginLeftMm);
                Assert.Equal(8.0, loaded.RuledLinePitchMm);
                Assert.Equal(30, loaded.HandwritingVariationPercent);
                Assert.Equal(777, loaded.VariationSeed);

                Assert.True(PagePresetStore.DeletePreset("Test Ruled Sheet", tempDir));
                Assert.Null(PagePresetStore.LoadPreset("Test Ruled Sheet", tempDir));
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void CharacterFilter_RemovesEmojisGreekAndUnsupportedChars_AndReportsCounts()
        {
            HersheyFont font = LoadCursiveFont();
            string input = "Hello 😀 αβγ € world!";

            CharacterFilterResult res = CharacterFilter.Filter(input, font);

            Assert.Equal("Hello    world!", res.FilteredText);
            Assert.Equal(1, res.EmojiCount);
            Assert.Equal(3, res.GreekCount);
            Assert.Equal(1, res.UnsupportedCount);
            Assert.Equal(5, res.SkippedCount);
            Assert.Contains("5 characters skipped", res.ReportMessage);
            Assert.Contains("emoji: 1", res.ReportMessage);
            Assert.Contains("Greek: 3", res.ReportMessage);
            Assert.Contains("unsupported: 1", res.ReportMessage);
        }

        [Fact]
        public void DocumentImporter_ImportsTxtAndDocx_AndHandlesMissingFile()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_import_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string txtPath = Path.Combine(tempDir, "note.txt");
                File.WriteAllText(txtPath, "Line 1\nLine 2");
                DocumentImportResult txtRes = DocumentImporter.ImportFile(txtPath);
                Assert.True(txtRes.Success);
                Assert.Contains("Line 1", txtRes.ExtractedText);
                Assert.Contains("Line 2", txtRes.ExtractedText);

                string docxPath = Path.Combine(tempDir, "sample.docx");
                using (WordprocessingDocument doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
                {
                    MainDocumentPart main = doc.AddMainDocumentPart();
                    main.Document = new Document(new Body(
                        new Paragraph(new Run(new Text("Hello from DOCX"))),
                        new Paragraph(new Run(new Text("Second paragraph")))));
                }

                DocumentImportResult docxRes = DocumentImporter.ImportFile(docxPath);
                Assert.True(docxRes.Success);
                Assert.Contains("Hello from DOCX", docxRes.ExtractedText);
                Assert.Contains("Second paragraph", docxRes.ExtractedText);

                DocumentImportResult missingRes = DocumentImporter.ImportFile(Path.Combine(tempDir, "nope.pdf"));
                Assert.False(missingRes.Success);
                Assert.NotEmpty(missingRes.Message);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void ExplicitPageBreakMarker_StartsContentOnNextPage()
        {
            HersheyFont font = LoadCursiveFont();
            PagePreset preset = new PagePreset();

            PagedLayoutResult layout = TextLayoutEngine.LayoutText(
                "Program 1\n[PAGE BREAK]\nProgram 2",
                font,
                preset,
                0.03);

            Assert.False(layout.HasError);
            Assert.Equal(2, layout.Pages.Count);
            Assert.NotEmpty(layout.Pages[0].Polylines);
            Assert.NotEmpty(layout.Pages[1].Polylines);
        }

        [Fact]
        public void FormFeed_PreservedByCharacterFilter_AndStartsNextPage()
        {
            HersheyFont font = LoadCursiveFont();
            CharacterFilterResult filtered = CharacterFilter.Filter("One\fTwo", font);
            Assert.Equal(0, filtered.SkippedCount);
            Assert.Equal("One\fTwo", filtered.FilteredText);

            PagedLayoutResult layout = TextLayoutEngine.LayoutText(
                filtered.FilteredText,
                font,
                new PagePreset(),
                0.03);

            Assert.False(layout.HasError);
            Assert.Equal(2, layout.Pages.Count);
        }

        [Fact]
        public void UserPauseMarkers_EmitM0AndTimedDwellInGCode()
        {
            HersheyFont font = LoadCursiveFont();
            var profile = new MachineProfile();
            var preset = new PagePreset();
            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                DryRun = false
            };

            MultiPageGCodeResult res = PlotSessionService.Execute(
                "Line A\n[PAUSE]\nLine B\n[PAUSE 3.5]\nLine C",
                font,
                preset,
                options).GCodeResult;

            Assert.True(res.Success);
            Assert.Single(res.PageOutputs);
            string gcode = res.PageOutputs[0].GCode;
            Assert.Contains("M0 ; User stop/pause", gcode);
            Assert.Contains("G4 P3.5 ; User pause", gcode);
        }

        [Fact]
        public void PauseBreakCalibration_EmitsConfiguredPauseAndBreakCommands()
        {
            HersheyFont font = LoadCursiveFont();
            var profile = new MachineProfile
            {
                PauseCommand = "G4 P4",
                PageBreakCommand = "M0"
            };
            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                DryRun = true
            };

            GCodeGenerationResult cal = GCodeGenerator.GeneratePauseBreakCalibration(font, options);
            Assert.True(cal.Success);
            Assert.Contains("G4 P4 ; User stop/pause", cal.GCode);
            Assert.Contains("M0", cal.GCode);
        }

        [Fact]
        public void PauseBreakCalibration_UsesCustomPageBreakCommandAndExposesPages()
        {
            HersheyFont font = LoadCursiveFont();
            var profile = new MachineProfile
            {
                PauseCommand = "G4 P4",
                PageBreakCommand = "M1"
            };
            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                DryRun = true
            };

            GCodeGenerationResult cal = GCodeGenerator.GeneratePauseBreakCalibration(font, options);
            Assert.True(cal.Success);
            Assert.Equal(2, cal.Pages.Count);
            Assert.All(cal.Pages, page => Assert.NotEmpty(page.Polylines));
            Assert.Contains("M1 pause between pages", cal.GCode);
            Assert.Contains("M1", cal.GCode);
        }

        [Fact]
        public void GCodeSimulator_CountsM1AsPagePause()
        {
            GCodeSimulationResult sim = GCodeSimulator.Simulate(
                "G21\nG92 X0 Y0\nM0\nM1\nM2",
                "M3 S300",
                "M3 S650");

            Assert.Equal(2, sim.PagePauseCount);
            Assert.DoesNotContain(sim.Warnings, w => w.Contains("Unrecognized M1"));
        }

        [Fact]
        public void UgsLauncher_SavesManagedJobAndReportsMissingExecutable()
        {
            HersheyFont font = LoadCursiveFont();
            var options = new GCodeGenerationOptions { Profile = new MachineProfile(), DryRun = true };
            MultiPageGCodeResult gcode = PlotSessionService.Execute("Hello UGS", font, new PagePreset(), options).GCodeResult;
            Assert.True(gcode.Success);

            string tempJobs = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                UgsLaunchResult launch = UgsLauncher.SendToUgs(
                    gcode,
                    singleFileWithM0: true,
                    configuredUgsPath: Path.Combine(tempJobs, "nonexistent_ugs.exe"),
                    jobsDir: tempJobs,
                    jobPrefix: "test_job");

                Assert.NotEmpty(launch.GeneratedFiles);
                Assert.True(File.Exists(launch.JobFilePath));
                Assert.Contains("G92 X0 Y0", File.ReadAllText(launch.JobFilePath));
                Assert.Contains("Hello UGS", File.ReadAllText(launch.JobFilePath));
                Assert.False(launch.Success);
            }
            finally
            {
                if (Directory.Exists(tempJobs))
                    Directory.Delete(tempJobs, true);
            }
        }

        [Fact]
        public void UgsLauncher_LaunchWithGCode_SuccessPathUsesResolvedExecutable()
        {
            string temp = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_launch_test_" + Guid.NewGuid().ToString("N"));
            string gcode = Path.Combine(temp, "job.gcode");
            string fakeUgs = Path.Combine(temp, "fake-ugs.exe");
            Directory.CreateDirectory(temp);
            File.WriteAllText(gcode, "G21\nG92 X0 Y0\n");
            File.WriteAllText(fakeUgs, string.Empty);
            try
            {
                ProcessStartInfo? captured = null;
                UgsLaunchResult result = UgsLauncher.LaunchWithGCode(
                    gcode,
                    fakeUgs,
                    new[] { gcode },
                    psi =>
                    {
                        captured = psi;
                        return true;
                    });

                Assert.True(result.Success);
                Assert.Equal(fakeUgs, result.ExecutablePath);
                Assert.NotNull(captured);
                Assert.Equal(fakeUgs, captured!.FileName);
                Assert.Contains(gcode, captured.Arguments);
                Assert.Contains("Sent 1", result.Message);
            }
            finally
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, true);
            }
        }

        [Fact]
        public void UgsLauncher_SplitMultiPageSendsCombinedJobToUgs()
        {
            var gcode = new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = new[]
                {
                    new PageGCodeOutput { PageNumber = 1, GCode = "G21\nG92 X0 Y0\nG1 X10 Y10\n" },
                    new PageGCodeOutput { PageNumber = 2, GCode = "G1 X20 Y20\n" }
                },
                CombinedGCodeWithM0 = "G21\nG92 X0 Y0\nG1 X10 Y10\nM0\nG1 X20 Y20\n"
            };

            string temp = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_split_test_" + Guid.NewGuid().ToString("N"));
            string fakeUgs = Path.Combine(temp, "fake-ugs.exe");
            Directory.CreateDirectory(temp);
            File.WriteAllText(fakeUgs, string.Empty);
            try
            {
                ProcessStartInfo? captured = null;
                UgsLaunchResult result = UgsLauncher.SendToUgs(
                    gcode,
                    singleFileWithM0: false,
                    configuredUgsPath: fakeUgs,
                    jobsDir: temp,
                    jobPrefix: "split_job",
                    launchProcess: psi =>
                    {
                        captured = psi;
                        return true;
                    });

                Assert.True(result.Success);
                Assert.EndsWith("_combined.gcode", result.JobFilePath);
                Assert.Equal(3, result.GeneratedFiles.Count);
                Assert.True(File.Exists(result.JobFilePath));
                Assert.Equal(gcode.CombinedGCodeWithM0, File.ReadAllText(result.JobFilePath));
                Assert.Contains("M0", File.ReadAllText(result.JobFilePath));
                Assert.Contains("G1 X10 Y10", File.ReadAllText(result.JobFilePath));
                Assert.Contains("G1 X20 Y20", File.ReadAllText(result.JobFilePath));
                Assert.Contains("combined", result.Message);
                Assert.Contains("page file(s)", result.Message);
                Assert.NotNull(captured);
                Assert.Contains(result.JobFilePath, captured!.Arguments);
            }
            finally
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, true);
            }
        }

        [Fact]
        public void UgsLauncher_SplitMultiPageRejectsEmptyCombinedGCode()
        {
            var gcode = new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = new[]
                {
                    new PageGCodeOutput { PageNumber = 1, GCode = "G21\nG92 X0 Y0\n" },
                    new PageGCodeOutput { PageNumber = 2, GCode = "G1 X20 Y20\n" }
                },
                CombinedGCodeWithM0 = string.Empty
            };

            string temp = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_empty_combined_" + Guid.NewGuid().ToString("N"));
            string fakeUgs = Path.Combine(temp, "fake-ugs.exe");
            Directory.CreateDirectory(temp);
            File.WriteAllText(fakeUgs, string.Empty);
            try
            {
                bool launched = false;
                UgsLaunchResult result = UgsLauncher.SendToUgs(
                    gcode,
                    singleFileWithM0: false,
                    configuredUgsPath: fakeUgs,
                    jobsDir: temp,
                    jobPrefix: "empty_job",
                    launchProcess: _ =>
                    {
                        launched = true;
                        return true;
                    });

                Assert.False(result.Success);
                Assert.False(launched);
                Assert.Contains("combined G-code is empty", result.Message);
                Assert.Equal(2, result.GeneratedFiles.Count);
            }
            finally
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, true);
            }
        }

        [Fact]
        public void UgsLauncher_SendToUgs_ReturnsFailureWhenJobsDirIsAFile()
        {
            var gcode = new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = new[]
                {
                    new PageGCodeOutput { PageNumber = 1, GCode = "G21\nG92 X0 Y0\n" }
                },
                CombinedGCodeWithM0 = "G21\nG92 X0 Y0\n"
            };

            string temp = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_jobsdir_test_" + Guid.NewGuid().ToString("N"));
            string jobsFile = Path.Combine(temp, "jobs.txt");
            Directory.CreateDirectory(temp);
            File.WriteAllText(jobsFile, "not a directory");
            try
            {
                UgsLaunchResult result = UgsLauncher.SendToUgs(
                    gcode,
                    singleFileWithM0: true,
                    configuredUgsPath: Path.Combine(temp, "fake-ugs.exe"),
                    jobsDir: jobsFile,
                    jobPrefix: "bad_jobs_dir");

                Assert.False(result.Success);
                Assert.Contains("Could not prepare or send", result.Message);
            }
            finally
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, true);
            }
        }

        [Fact]
        public void UgsLauncher_LaunchWithGCode_FailsWhenProcessExitsNonZero()
        {
            if (!OperatingSystem.IsWindows())
                return;

            string temp = Path.Combine(Path.GetTempPath(), "3dwriter_ugs_exit_test_" + Guid.NewGuid().ToString("N"));
            string gcode = Path.Combine(temp, "job.gcode");
            Directory.CreateDirectory(temp);
            File.WriteAllText(gcode, "G21\nG92 X0 Y0\n");
            try
            {
                string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                Process? starter = Process.Start(new ProcessStartInfo(cmd)
                {
                    Arguments = "/c exit 3",
                    UseShellExecute = false,
                    RedirectStandardError = true
                });
                Assert.NotNull(starter);
                UgsLaunchResult result = UgsLauncher.LaunchWithGCode(
                    gcode,
                    cmd,
                    new[] { gcode },
                    startProcess: _ => starter);

                Assert.False(result.Success);
                Assert.Contains("exited immediately", result.Message);
            }
            finally
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, true);
            }
        }
    }
}

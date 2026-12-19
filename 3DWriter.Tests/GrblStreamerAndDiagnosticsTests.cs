using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class GrblStreamerAndDiagnosticsTests
    {
        private sealed class FakeGrblTransport : IGrblTransport
        {
            private readonly Queue<string?> _replies = new Queue<string?>();
            private readonly Func<string, IEnumerable<string?>>? _onLine;

            public List<string> SentLines { get; } = new List<string>();
            public List<byte> RealtimeBytes { get; } = new List<byte>();

            public FakeGrblTransport(Func<string, IEnumerable<string?>>? onLine = null)
            {
                _onLine = onLine;
            }

            public void WriteLine(string line)
            {
                SentLines.Add(line);
                if (_onLine != null)
                {
                    foreach (string? r in _onLine(line))
                        _replies.Enqueue(r);
                }
                else
                {
                    _replies.Enqueue("ok");
                }
            }

            public void WriteRealtime(byte b)
            {
                RealtimeBytes.Add(b);
                if (b == (byte)'?')
                {
                    if (SentLines.Count > 0 && GrblStreamer.IsProgramPause(SentLines[SentLines.Count - 1]))
                        _replies.Enqueue("<Hold|MPos:0,0,0>");
                    else
                        _replies.Enqueue("<Idle|MPos:0,0,0>");
                }
            }

            public string? ReadLine(int timeoutMs)
            {
                return _replies.Count > 0 ? _replies.Dequeue() : null;
            }

            public void Dispose() { }
        }

        [Fact]
        public void GrblStreamer_StreamsLinesAndHandlesM0PauseResume()
        {
            var transport = new FakeGrblTransport();
            string gcode = "; comment\nG21\nG90\nM0 ; User stop/pause\nG0 X10 Y10\nM2\n";
            int pauseCount = 0;

            GrblStreamResult res = GrblStreamer.Stream(
                transport,
                gcode,
                onPause: _ => { pauseCount++; return true; },
                safePenUpLine: "M3 S300");

            Assert.True(res.Success);
            Assert.Equal(5, res.LinesSent);
            Assert.Equal(1, pauseCount);
            Assert.Contains((byte)'~', transport.RealtimeBytes);
            Assert.Equal(new[] { "G21", "G90", "M0", "G0 X10 Y10", "M2" }, transport.SentLines);
        }

        [Fact]
        public void GrblStreamer_AbortsSafelyOnErrorOrPauseCancel()
        {
            var errTransport = new FakeGrblTransport(line =>
                line.StartsWith("G1", StringComparison.Ordinal) ? new[] { "error:20" } : new[] { "ok" });

            GrblStreamResult errRes = GrblStreamer.Stream(
                errTransport,
                "G21\nG1 X5 Y5 F1000\nM2",
                safePenUpLine: "M3 S300");

            Assert.False(errRes.Success);
            Assert.Contains("error:20", errRes.Error);
            Assert.Contains((byte)'!', errTransport.RealtimeBytes);
            Assert.Contains((byte)0x18, errTransport.RealtimeBytes);
            Assert.Contains("M3 S300", errTransport.SentLines);
        }

        [Fact]
        public void DiagnosticLog_ExportDiagnosticBundle_CreatesZipWithExpectedFiles()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_bundle_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                DiagnosticLog.LogError("Test", "Sample error", logPath: Path.Combine(tempDir, DiagnosticLog.LogFileName));
                new MachineProfile().Save(Path.Combine(tempDir, "machine_profile.json"));
                PagePresetStore.EnsureDefaultPresets(Path.Combine(tempDir, "presets"));

                string zipPath = DiagnosticLog.ExportDiagnosticBundle(
                    Path.Combine(tempDir, "bundle.zip"),
                    writableRoot: tempDir);

                Assert.True(File.Exists(zipPath));
                using ZipArchive archive = ZipFile.OpenRead(zipPath);
                Assert.Contains(archive.Entries, e => e.FullName == "system_info.txt");
                Assert.Contains(archive.Entries, e => e.FullName == "diagnostic.log");
                Assert.Contains(archive.Entries, e => e.FullName == "machine_profile.json");
                Assert.Contains(archive.Entries, e => e.FullName.StartsWith("presets/", StringComparison.OrdinalIgnoreCase) || e.FullName.StartsWith("presets\\", StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void HersheyFont_GetPreviewSentence_ProducesDrawableGlyphsForEveryBundledFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            string[] files = Directory.GetFiles(fontsDir, "*.cmf");
            Assert.NotEmpty(files);

            foreach (string file in files)
            {
                HersheyFont font = HersheyFont.LoadFromFile(file);
                string sample = font.GetPreviewSentence();
                Assert.False(string.IsNullOrWhiteSpace(sample));

                int drawableCount = 0;
                foreach (char c in sample)
                {
                    if (c != ' ' && font.TryGetGlyph(c, out HersheyGlyph g) && g.Segments.Count > 0)
                        drawableCount++;
                }
                Assert.True(drawableCount > 0, $"Font '{font.Name}' produced 0 drawable preview glyphs.");
            }
        }

        [Fact]
        public void GCodeGenerator_SetHomeAndResetHome_EmitExpectedSafeGrblCommands()
        {
            var profile = new MachineProfile
            {
                PenUpCommand = "M3 S300",
                PenMoveWaitSeconds = 0.3,
                DefaultTravelSpeedMmPerSec = 100.0
            };

            string setHome = GCodeGenerator.GenerateSetHomeGCode(profile);
            Assert.Contains("G21", setHome);
            Assert.Contains("G90", setHome);
            Assert.Contains("M3 S300", setHome);
            Assert.Contains("G4 P0.3", setHome);
            Assert.Contains("G92 X0 Y0", setHome);
            Assert.Contains("M2", setHome);
            Assert.DoesNotContain("G28", setHome);

            string resetHome = GCodeGenerator.GenerateResetHomeGCode(profile);
            Assert.Contains("M3 S300", resetHome);
            Assert.Contains("G0 X0 Y0 F6000", resetHome);
            Assert.Contains("G92.1", resetHome);
            Assert.Contains("M2", resetHome);
            Assert.DoesNotContain("G28", resetHome);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using _3DWriter.Core;

namespace _3DWriter.Cli
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 0;
            }

            try
            {
                return args[0].ToLowerInvariant() switch
                {
                    "generate" => Generate(args),
                    "simulate" => Simulate(args),
                    "fonts" => Fonts(),
                    "info" => Info(),
                    _ => UnknownCommand(args[0])
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"error: {ex.Message}");
                return 1;
            }
        }

        private static int Generate(string[] args)
        {
            string? text = null;
            string? textFile = null;
            string fontName = "cursive";
            string presetName = "Default A4";
            string output = "output.gcode";
            bool dryRun = false;
            bool singleFile = false;

            for (int i = 1; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--text":
                        text = RequireValue(args, ref i);
                        break;
                    case "--text-file":
                        textFile = RequireValue(args, ref i);
                        break;
                    case "--font":
                        fontName = RequireValue(args, ref i);
                        break;
                    case "--preset":
                        presetName = RequireValue(args, ref i);
                        break;
                    case "--output":
                        output = RequireValue(args, ref i);
                        break;
                    case "--dry-run":
                        dryRun = true;
                        break;
                    case "--single-file":
                        singleFile = true;
                        break;
                    default:
                        throw new ArgumentException($"Unknown generate option: {args[i]}");
                }
            }

            text ??= textFile is null
                ? null
                : File.ReadAllText(textFile);
            if (text is null)
                throw new ArgumentException("Provide --text or --text-file.");

            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            HersheyFont font = HersheyFont.LoadByName(fontsDir, fontName);
            PagePreset preset = PagePresetStore.LoadPreset(presetName)
                ?? throw new ArgumentException($"Preset not found: {presetName}");
            MachineProfile profile = MachineProfile.LoadOrCreateDefault();

            if (singleFile)
                preset.SingleFileWithM0 = true;

            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                MarginRightMm = preset.MarginRightMm,
                MarginBottomMm = preset.MarginBottomMm,
                FontScale = preset.FontScale,
                LineSpacingUnits = preset.LineSpacingMm,
                LetterSpacingUnits = preset.LetterSpacingUnits,
                TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec,
                DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec,
                DryRun = dryRun,
                FontName = preset.FontName,
                AppVersion = "2.0.0.0"
            };

            PlotSessionResult result = PlotSessionService.Execute(text, font, preset, options);
            if (!result.GCodeResult.Success)
            {
                Console.Error.WriteLine($"generation failed: {result.GCodeResult.BoundsError}");
                return 2;
            }

            IReadOnlyList<(string FilePath, string Content)> files = PlotSessionService.PlanExportFiles(
                output,
                result.GCodeResult,
                preset.SingleFileWithM0);

            foreach ((string path, string content) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(path, content);
                Console.WriteLine($"wrote {path} ({content.Length} chars)");
            }

            Console.WriteLine($"pages: {result.GCodeResult.PageOutputs.Count}, points: {result.GCodeResult.SimplifiedPointCount}");
            if (dryRun)
                Console.WriteLine("dry run: pen-down commands were suppressed/marked as dry run");
            return 0;
        }

        private static int Simulate(string[] args)
        {
            if (args.Length < 2)
                throw new ArgumentException("Usage: 3DWriter.Cli simulate <file.gcode>");

            string path = args[1];
            string gcode = File.ReadAllText(path);
            MachineProfile profile = MachineProfile.LoadOrCreateDefault();
            GCodeSimulationResult result = GCodeSimulator.Simulate(
                gcode,
                profile.PenUpCommand,
                profile.PenDownCommand);

            Console.WriteLine($"file: {path}");
            Console.WriteLine($"segments: {result.Segments.Count}");
            Console.WriteLine($"path length: {result.TotalPathLengthMm:0.##} mm");
            Console.WriteLine($"pen down: {result.PenDownLengthMm:0.##} mm, pen up: {result.PenUpLengthMm:0.##} mm");
            Console.WriteLine($"lifts: {result.PenLiftCount}, pen-downs: {result.PenDownCount}, page pauses: {result.PagePauseCount}");
            Console.WriteLine($"estimated time: {result.EstimatedTimeSeconds:0.##} s");
            Console.WriteLine($"extent: X [{result.MinX:0.##}, {result.MaxX:0.##}], Y [{result.MinY:0.##}, {result.MaxY:0.##}]");
            Console.WriteLine($"ended with M2/M30: {result.EndedWithProgramEnd}");

            if (result.Warnings.Count > 0)
            {
                Console.WriteLine("warnings:");
                foreach (string warning in result.Warnings)
                    Console.WriteLine($"  - {warning}");
                return 3;
            }

            return 0;
        }

        private static int Fonts()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            if (!Directory.Exists(fontsDir))
            {
                Console.Error.WriteLine($"fonts folder not found: {fontsDir}");
                return 1;
            }

            foreach (string file in Directory.GetFiles(fontsDir, "*.cmf"))
                Console.WriteLine(Path.GetFileNameWithoutExtension(file));
            return 0;
        }

        private static int Info()
        {
            Console.WriteLine("3DWriter.Cli");
            Console.WriteLine($"target framework: net8.0");
            Console.WriteLine($"core: _3DWriter.Core");
            Console.WriteLine($"machine profile: {MachineProfile.DefaultFilePath}");
            Console.WriteLine($"presets: {PagePresetStore.DefaultPresetsDir}");
            return 0;
        }

        private static int UnknownCommand(string command)
        {
            Console.Error.WriteLine($"unknown command: {command}");
            PrintUsage();
            return 1;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("3DWriter.Cli - cross-platform headless 3DWriter engine");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  3DWriter.Cli generate --text-file <input.txt> [--font <name>] [--preset <name>] [--output <file.gcode>] [--dry-run] [--single-file]");
            Console.WriteLine("  3DWriter.Cli simulate <file.gcode>");
            Console.WriteLine("  3DWriter.Cli fonts");
            Console.WriteLine("  3DWriter.Cli info");
        }

        private static string RequireValue(string[] args, ref int index)
        {
            if (index + 1 >= args.Length)
                throw new ArgumentException($"Missing value for {args[index]}");
            return args[++index];
        }
    }
}
using System;
using System.Collections.Generic;
using System.IO;

namespace _3DWriter.Core
{
    public sealed class PlotSessionResult
    {
        public CharacterFilterResult FilterResult { get; init; } = new CharacterFilterResult();
        public PagedLayoutResult LayoutResult { get; init; } = new PagedLayoutResult();
        public MultiPageGCodeResult GCodeResult { get; init; } = new MultiPageGCodeResult();
    }

    public static class PlotSessionService
    {
        /// <summary>
        /// Headless pipeline: Filter -> Layout (with optional tables/equations) -> Multi-page GRBL G-code.
        /// </summary>
        public static PlotSessionResult Execute(
            string rawText,
            HersheyFont font,
            PagePreset preset,
            GCodeGenerationOptions options,
            IReadOnlyList<DocumentTable>? importedTables = null)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (preset == null) throw new ArgumentNullException(nameof(preset));
            if (options == null) throw new ArgumentNullException(nameof(options));

            CharacterFilterResult filterResult = CharacterFilter.Filter(rawText ?? string.Empty, font);

            PagedLayoutResult layout = TextLayoutEngine.LayoutText(
                filterResult.FilteredText,
                font,
                preset,
                options.Profile.CollinearToleranceMm,
                importedTables);

            if (layout.HasError)
            {
                return new PlotSessionResult
                {
                    FilterResult = filterResult,
                    LayoutResult = layout,
                    GCodeResult = new MultiPageGCodeResult
                    {
                        Success = false,
                        BoundsError = layout.LayoutError,
                        OriginalPointCount = layout.OriginalPointCount,
                        SimplifiedPointCount = layout.SimplifiedPointCount
                    }
                };
            }

            MultiPageGCodeResult gcode = GCodeGenerator.GeneratePages(
                layout,
                options,
                preset.SingleFileWithM0 || layout.Pages.Count > 1,
                filterResult.FilteredText);

            return new PlotSessionResult
            {
                FilterResult = filterResult,
                LayoutResult = layout,
                GCodeResult = gcode
            };
        }

        /// <summary>
        /// Plans output file paths and detects existing-file conflicts before writing.
        /// </summary>
        public static IReadOnlyList<(string FilePath, string Content)> PlanExportFiles(
            string baseSavePath,
            MultiPageGCodeResult multiResult,
            bool singleFileWithM0)
        {
            if (string.IsNullOrWhiteSpace(baseSavePath))
                throw new ArgumentException("Save path cannot be empty.", nameof(baseSavePath));
            if (multiResult == null)
                throw new ArgumentNullException(nameof(multiResult));

            int count = multiResult.PageOutputs.Count;
            if (count == 0)
                return Array.Empty<(string, string)>();

            if (count == 1)
                return new[] { (baseSavePath, multiResult.PageOutputs[0].GCode) };

            if (singleFileWithM0)
                return new[] { (baseSavePath, multiResult.CombinedGCodeWithM0) };

            string dir = Path.GetDirectoryName(baseSavePath) ?? AppContext.BaseDirectory;
            string baseName = Path.GetFileNameWithoutExtension(baseSavePath);
            var planned = new List<(string, string)>(count);

            foreach (PageGCodeOutput page in multiResult.PageOutputs)
            {
                string pagePath = Path.Combine(dir, $"{baseName}{page.PageNumber}.gcode");
                planned.Add((pagePath, page.GCode));
            }

            return planned;
        }
    }
}

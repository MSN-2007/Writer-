using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace _3DWriter.Core
{
    public class PagePreset
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string PresetName { get; set; } = "Default A4";
        public string PageSizeName { get; set; } = "A4";
        public double PageWidthMm { get; set; } = 210.0;
        public double PageHeightMm { get; set; } = 297.0;
        public double MarginLeftMm { get; set; } = 20.0;
        public double MarginRightMm { get; set; } = 20.0;
        public double MarginTopMm { get; set; } = 20.0;
        public double MarginBottomMm { get; set; } = 20.0;

        public string FontName { get; set; } = "cursive";
        public double FontScale { get; set; } = 0.2;
        public double LineSpacingMm { get; set; } = 2.0;
        public double RuledLinePitchMm { get; set; } = 0.0; // 0 = auto (charHeight + LineSpacingMm); >0 = fixed pitch for ruled paper
        public double LetterSpacingUnits { get; set; } = 0.0;

        public int HandwritingVariationPercent { get; set; } = 0;
        public int VariationSeed { get; set; } = 42;
        public bool SingleFileWithM0 { get; set; } = false;
        public bool DrawTables { get; set; } = false;
        public bool DrawEquations { get; set; } = false;

        public PagePreset Clone()
        {
            return new PagePreset
            {
                SchemaVersion = SchemaVersion,
                PresetName = PresetName,
                PageSizeName = PageSizeName,
                PageWidthMm = PageWidthMm,
                PageHeightMm = PageHeightMm,
                MarginLeftMm = MarginLeftMm,
                MarginRightMm = MarginRightMm,
                MarginTopMm = MarginTopMm,
                MarginBottomMm = MarginBottomMm,
                FontName = FontName,
                FontScale = FontScale,
                LineSpacingMm = LineSpacingMm,
                RuledLinePitchMm = RuledLinePitchMm,
                LetterSpacingUnits = LetterSpacingUnits,
                HandwritingVariationPercent = HandwritingVariationPercent,
                VariationSeed = VariationSeed,
                SingleFileWithM0 = SingleFileWithM0,
                DrawTables = DrawTables,
                DrawEquations = DrawEquations
            };
        }

        public void Normalize()
        {
            if (SchemaVersion < CurrentSchemaVersion)
                SchemaVersion = CurrentSchemaVersion;
            if (string.IsNullOrWhiteSpace(PresetName)) PresetName = "Default A4";
            if (string.IsNullOrWhiteSpace(PageSizeName)) PageSizeName = "Custom";
            if (PageWidthMm <= 0) PageWidthMm = 210.0;
            if (PageHeightMm <= 0) PageHeightMm = 297.0;
            if (MarginLeftMm < 0) MarginLeftMm = 0;
            if (MarginRightMm < 0) MarginRightMm = 0;
            if (MarginTopMm < 0) MarginTopMm = 0;
            if (MarginBottomMm < 0) MarginBottomMm = 0;
            if (string.IsNullOrWhiteSpace(FontName)) FontName = "cursive";
            if (FontScale <= 0) FontScale = 0.2;
            if (LineSpacingMm < 0) LineSpacingMm = 0.0;
            if (RuledLinePitchMm < 0) RuledLinePitchMm = 0;
            LetterSpacingUnits = Math.Clamp(LetterSpacingUnits, -5.0, 50.0);
            HandwritingVariationPercent = Math.Clamp(HandwritingVariationPercent, 0, 100);
        }
    }

    public static class PagePresetStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string DefaultPresetsDir =>
            Path.Combine(SafeConfigStorage.WritableRoot, "presets");

        public static void EnsureDefaultPresets(string? presetsDir = null)
        {
            string dir = presetsDir ?? DefaultPresetsDir;
            Directory.CreateDirectory(dir);

            string[] existing = Directory.GetFiles(dir, "*.json");
            if (existing.Length > 0)
                return;

            SavePreset(new PagePreset
            {
                PresetName = "Default A4",
                PageSizeName = "A4",
                PageWidthMm = 210.0,
                PageHeightMm = 297.0,
                MarginLeftMm = 20.0,
                MarginRightMm = 20.0,
                MarginTopMm = 20.0,
                MarginBottomMm = 20.0,
                FontName = "cursive",
                FontScale = 0.2,
                LineSpacingMm = 2.0,
                RuledLinePitchMm = 0.0,
                LetterSpacingUnits = 0.0,
                HandwritingVariationPercent = 0,
                VariationSeed = 42
            }, dir);

            SavePreset(new PagePreset
            {
                PresetName = "A4 ruled notebook",
                PageSizeName = "A4",
                PageWidthMm = 210.0,
                PageHeightMm = 297.0,
                MarginLeftMm = 25.0,
                MarginRightMm = 15.0,
                MarginTopMm = 24.0,
                MarginBottomMm = 20.0,
                FontName = "cursive",
                FontScale = 0.16,
                LineSpacingMm = 0.0,
                RuledLinePitchMm = 8.0,
                LetterSpacingUnits = 0.5,
                HandwritingVariationPercent = 25,
                VariationSeed = 42
            }, dir);
        }

        public static List<string> ListPresetNames(string? presetsDir = null)
        {
            string dir = presetsDir ?? DefaultPresetsDir;
            EnsureDefaultPresets(dir);

            List<string> names = new List<string>();
            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                try
                {
                    PagePreset? p = JsonSerializer.Deserialize<PagePreset>(File.ReadAllText(file), JsonOptions);
                    names.Add(!string.IsNullOrWhiteSpace(p?.PresetName)
                        ? p.PresetName
                        : Path.GetFileNameWithoutExtension(file));
                }
                catch
                {
                    names.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        public static PagePreset? LoadPreset(string presetName, string? presetsDir = null)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return null;

            string dir = presetsDir ?? DefaultPresetsDir;
            EnsureDefaultPresets(dir);

            string directPath = GetPresetPath(presetName, dir);
            if (File.Exists(directPath))
            {
                return TryReadPreset(directPath);
            }

            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                PagePreset? candidate = TryReadPreset(file);
                if (candidate != null && string.Equals(candidate.PresetName, presetName, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }

            return null;
        }

        public static void SavePreset(PagePreset preset, string? presetsDir = null)
        {
            preset.Normalize();
            string dir = presetsDir ?? DefaultPresetsDir;
            Directory.CreateDirectory(dir);

            string path = GetPresetPath(preset.PresetName, dir);
            string json = JsonSerializer.Serialize(preset, JsonOptions);
            SafeConfigStorage.AtomicWriteWithBackup(path, json);
        }

        public static bool DeletePreset(string presetName, string? presetsDir = null)
        {
            string dir = presetsDir ?? DefaultPresetsDir;
            string path = GetPresetPath(presetName, dir);
            if (File.Exists(path))
            {
                File.Delete(path);
                return true;
            }
            return false;
        }

        public static string GetPresetPath(string presetName, string? presetsDir = null)
        {
            string dir = presetsDir ?? DefaultPresetsDir;
            string safe = presetName.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                safe = safe.Replace(invalid, '_');
            }
            if (string.IsNullOrWhiteSpace(safe))
                safe = "Preset";

            return Path.Combine(dir, safe + ".json");
        }

        private static PagePreset? TryReadPreset(string path)
        {
            PagePreset? loaded = SafeConfigStorage.LoadJsonWithBackup<PagePreset>(path, JsonOptions, out _);
            loaded?.Normalize();
            return loaded;
        }
    }
}

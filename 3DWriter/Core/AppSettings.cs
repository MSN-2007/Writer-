using System;
using System.IO;
using System.Text.Json;

namespace _3DWriter.Core
{
    public class AppSettings
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string DefaultFont { get; set; } = "cursive";
        public string LastPresetName { get; set; } = "Default A4";
        public double PageWidthMm { get; set; } = 210.0;
        public double PageHeightMm { get; set; } = 297.0;
        public double OffsetXMm { get; set; } = 20.0;
        public double OffsetYMm { get; set; } = 20.0;
        public double MarginRightMm { get; set; } = 20.0;
        public double MarginBottomMm { get; set; } = 20.0;
        public double TravelSpeedMmPerSec { get; set; } = 120.0;
        public double DrawSpeedMmPerSec { get; set; } = 50.0;
        public double FontScale { get; set; } = 0.2;
        public double LineSpacingUnits { get; set; } = 2.0;
        public double RuledLinePitchMm { get; set; } = 0.0;
        public double LetterSpacingUnits { get; set; } = 0.0;
        public int HandwritingVariationPercent { get; set; } = 0;
        public int VariationSeed { get; set; } = 42;
        public bool SingleFileWithM0 { get; set; } = false;
        public bool DrawTables { get; set; } = false;
        public bool DrawEquations { get; set; } = false;
        public bool SimpleFontsOnly { get; set; } = false;
        public bool DarkTheme { get; set; } = false;
        public int PreviewMultiplier { get; set; } = 2;
        public bool DryRun { get; set; } = true;
        public bool RememberInputText { get; set; } = false;
        public string InputText { get; set; } = "Welcome to 3DWriter!";
        public bool UnverifiedWarningShown { get; set; } = false;

        public static string DefaultFilePath =>
            Path.Combine(SafeConfigStorage.WritableRoot, "app_settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static AppSettings LoadOrCreateDefault(MachineProfile profile, string? path = null)
        {
            string targetPath = path ?? DefaultFilePath;
            AppSettings? loaded = SafeConfigStorage.LoadJsonWithBackup<AppSettings>(targetPath, JsonOptions, out bool recoveredFromBackup);
            if (loaded != null)
            {
                bool migrated = loaded.SchemaVersion < CurrentSchemaVersion;
                bool needsPrivacyScrub = !loaded.RememberInputText && !string.IsNullOrEmpty(loaded.InputText);
                loaded.Normalize(profile);
                if (!loaded.RememberInputText)
                {
                    loaded.InputText = "Welcome to 3DWriter!";
                }
                if (migrated || needsPrivacyScrub || recoveredFromBackup)
                {
                    loaded.Save(targetPath);
                }
                return loaded;
            }

            AppSettings defaults = new AppSettings
            {
                PageWidthMm = profile.DefaultPageWidthMm,
                PageHeightMm = profile.DefaultPageHeightMm,
                TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec,
                DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec
            };
            defaults.Save(targetPath);
            return defaults;
        }

        public void Normalize(MachineProfile profile)
        {
            if (SchemaVersion < CurrentSchemaVersion)
                SchemaVersion = CurrentSchemaVersion;
            if (string.IsNullOrWhiteSpace(DefaultFont)) DefaultFont = "cursive";
            if (string.IsNullOrWhiteSpace(LastPresetName)) LastPresetName = "Default A4";
            if (PageWidthMm <= 0) PageWidthMm = profile.DefaultPageWidthMm;
            if (PageHeightMm <= 0) PageHeightMm = profile.DefaultPageHeightMm;
            if (OffsetXMm < 0) OffsetXMm = 0;
            if (OffsetYMm < 0) OffsetYMm = 0;
            if (MarginRightMm < 0) MarginRightMm = 0;
            if (MarginBottomMm < 0) MarginBottomMm = 0;
            if (TravelSpeedMmPerSec <= 0) TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec;
            if (DrawSpeedMmPerSec <= 0) DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec;
            if (FontScale <= 0) FontScale = 0.2;
            if (LineSpacingUnits < 0) LineSpacingUnits = 0.0;
            if (RuledLinePitchMm < 0) RuledLinePitchMm = 0;
            LetterSpacingUnits = Math.Clamp(LetterSpacingUnits, -5.0, 50.0);
            HandwritingVariationPercent = Math.Clamp(HandwritingVariationPercent, 0, 100);
            if (PreviewMultiplier != 1 && PreviewMultiplier != 2 && PreviewMultiplier != 4)
                PreviewMultiplier = 2;
            InputText ??= "Welcome to 3DWriter!";
        }

        public void Save(string? path = null)
        {
            string targetPath = path ?? DefaultFilePath;
            AppSettings toPersist = new AppSettings
            {
                SchemaVersion = CurrentSchemaVersion,
                DefaultFont = DefaultFont,
                LastPresetName = LastPresetName,
                PageWidthMm = PageWidthMm,
                PageHeightMm = PageHeightMm,
                OffsetXMm = OffsetXMm,
                OffsetYMm = OffsetYMm,
                MarginRightMm = MarginRightMm,
                MarginBottomMm = MarginBottomMm,
                TravelSpeedMmPerSec = TravelSpeedMmPerSec,
                DrawSpeedMmPerSec = DrawSpeedMmPerSec,
                FontScale = FontScale,
                LineSpacingUnits = LineSpacingUnits,
                RuledLinePitchMm = RuledLinePitchMm,
                LetterSpacingUnits = LetterSpacingUnits,
                HandwritingVariationPercent = HandwritingVariationPercent,
                VariationSeed = VariationSeed,
                SingleFileWithM0 = SingleFileWithM0,
                DrawTables = DrawTables,
                DrawEquations = DrawEquations,
                SimpleFontsOnly = SimpleFontsOnly,
                DarkTheme = DarkTheme,
                PreviewMultiplier = PreviewMultiplier,
                DryRun = DryRun,
                RememberInputText = RememberInputText,
                InputText = RememberInputText ? InputText : string.Empty,
                UnverifiedWarningShown = UnverifiedWarningShown
            };

            string json = JsonSerializer.Serialize(toPersist, JsonOptions);
            SafeConfigStorage.AtomicWriteWithBackup(targetPath, json);
        }
    }
}

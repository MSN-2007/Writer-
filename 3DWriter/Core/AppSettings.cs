using System;
using System.IO;
using System.Text.Json;

namespace _3DWriter.Core
{
    public class AppSettings
    {
        public string DefaultFont { get; set; } = "cursive";
        public double PageWidthMm { get; set; } = 210.0;
        public double PageHeightMm { get; set; } = 297.0;
        public double OffsetXMm { get; set; } = 20.0;
        public double OffsetYMm { get; set; } = 20.0;
        public double TravelSpeedMmPerSec { get; set; } = 120.0;
        public double DrawSpeedMmPerSec { get; set; } = 50.0;
        public double FontScale { get; set; } = 0.2;
        public double LineSpacingUnits { get; set; } = 0.0;
        public double LetterSpacingUnits { get; set; } = 0.0;
        public bool SimpleFontsOnly { get; set; } = false;
        public int PreviewMultiplier { get; set; } = 2;
        public bool DryRun { get; set; } = true;
        public string InputText { get; set; } = "Welcome to 3DWriter!";
        public bool UnverifiedWarningShown { get; set; } = false;

        public static string DefaultFilePath =>
            Path.Combine(AppContext.BaseDirectory, "app_settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static AppSettings LoadOrCreateDefault(MachineProfile profile, string? path = null)
        {
            string targetPath = path ?? DefaultFilePath;
            try
            {
                if (File.Exists(targetPath))
                {
                    string json = File.ReadAllText(targetPath);
                    AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        loaded.Normalize(profile);
                        return loaded;
                    }
                }
            }
            catch
            {
                // Fall back to defaults.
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
            if (string.IsNullOrWhiteSpace(DefaultFont)) DefaultFont = "cursive";
            if (PageWidthMm <= 0) PageWidthMm = profile.DefaultPageWidthMm;
            if (PageHeightMm <= 0) PageHeightMm = profile.DefaultPageHeightMm;
            if (OffsetXMm < 0) OffsetXMm = 0;
            if (OffsetYMm < 0) OffsetYMm = 0;
            if (TravelSpeedMmPerSec <= 0) TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec;
            if (DrawSpeedMmPerSec <= 0) DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec;
            if (FontScale <= 0) FontScale = 0.2;
            if (PreviewMultiplier != 1 && PreviewMultiplier != 2 && PreviewMultiplier != 4)
                PreviewMultiplier = 2;
            InputText ??= "Welcome to 3DWriter!";
        }

        public void Save(string? path = null)
        {
            string targetPath = path ?? DefaultFilePath;
            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(targetPath, json);
        }
    }
}

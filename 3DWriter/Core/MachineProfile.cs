using System;
using System.IO;
using System.Text.Json;

namespace _3DWriter.Core
{
    public class MachineProfile
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string ProfileName { get; set; } = "DIY Core-XY Pen Plotter (Unverified Defaults)";
        public double MaxMachineWidthMm { get; set; } = 240.0;
        public double MaxMachineDepthMm { get; set; } = 300.0;
        public double DefaultPageWidthMm { get; set; } = 210.0;
        public double DefaultPageHeightMm { get; set; } = 297.0;

        // Placeholder defaults — user must verify with Dry run / manual UGS test before plotting on paper.
        public string PenUpCommand { get; set; } = "M3 S300";
        public string PenDownCommand { get; set; } = "M3 S650";
        public double PenMoveWaitSeconds { get; set; } = 0.3;
        public string PauseCommand { get; set; } = "M0";
        public string PageBreakCommand { get; set; } = "M0";
        public string UgsExecutablePath { get; set; } = string.Empty;
        public string SerialPortName { get; set; } = string.Empty;
        public int BaudRate { get; set; } = 115200;

        public bool InvertX { get; set; } = false;
        public bool InvertY { get; set; } = false;
        public bool SwapXY { get; set; } = false;
        public bool AllowNegativeTravel { get; set; } = false;

        public double DefaultTravelSpeedMmPerSec { get; set; } = 120.0;
        public double DefaultDrawSpeedMmPerSec { get; set; } = 50.0;
        public double CollinearToleranceMm { get; set; } = 0.05;

        public static string DefaultFilePath =>
            Path.Combine(SafeConfigStorage.WritableRoot, "machine_profile.json");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public MachineProfile Clone()
        {
            return new MachineProfile
            {
                SchemaVersion = SchemaVersion,
                ProfileName = ProfileName,
                MaxMachineWidthMm = MaxMachineWidthMm,
                MaxMachineDepthMm = MaxMachineDepthMm,
                DefaultPageWidthMm = DefaultPageWidthMm,
                DefaultPageHeightMm = DefaultPageHeightMm,
                PenUpCommand = PenUpCommand,
                PenDownCommand = PenDownCommand,
                PenMoveWaitSeconds = PenMoveWaitSeconds,
                PauseCommand = PauseCommand,
                PageBreakCommand = PageBreakCommand,
                UgsExecutablePath = UgsExecutablePath,
                SerialPortName = SerialPortName,
                BaudRate = BaudRate,
                InvertX = InvertX,
                InvertY = InvertY,
                SwapXY = SwapXY,
                AllowNegativeTravel = AllowNegativeTravel,
                DefaultTravelSpeedMmPerSec = DefaultTravelSpeedMmPerSec,
                DefaultDrawSpeedMmPerSec = DefaultDrawSpeedMmPerSec,
                CollinearToleranceMm = CollinearToleranceMm
            };
        }

        public static MachineProfile LoadOrCreateDefault(string? path = null)
        {
            string targetPath = path ?? DefaultFilePath;
            MachineProfile? loaded = SafeConfigStorage.LoadJsonWithBackup<MachineProfile>(targetPath, JsonOptions, out bool recoveredFromBackup);
            if (loaded != null)
            {
                bool migrated = loaded.SchemaVersion < CurrentSchemaVersion;
                loaded.Normalize();
                if (migrated || recoveredFromBackup)
                {
                    loaded.Save(targetPath);
                }
                return loaded;
            }

            MachineProfile defaults = new MachineProfile();
            defaults.Save(targetPath);
            return defaults;
        }

        public void Normalize()
        {
            if (SchemaVersion < CurrentSchemaVersion)
                SchemaVersion = CurrentSchemaVersion;
            if (string.IsNullOrWhiteSpace(ProfileName))
                ProfileName = "DIY Core-XY Pen Plotter (Unverified Defaults)";
            if (MaxMachineWidthMm <= 0) MaxMachineWidthMm = 240.0;
            if (MaxMachineDepthMm <= 0) MaxMachineDepthMm = 300.0;
            if (DefaultPageWidthMm <= 0) DefaultPageWidthMm = 210.0;
            if (DefaultPageHeightMm <= 0) DefaultPageHeightMm = 297.0;
            if (string.IsNullOrWhiteSpace(PenUpCommand)) PenUpCommand = "M3 S300";
            if (string.IsNullOrWhiteSpace(PenDownCommand)) PenDownCommand = "M3 S650";
            if (PenMoveWaitSeconds < 0) PenMoveWaitSeconds = 0.0;
            if (string.IsNullOrWhiteSpace(PauseCommand)) PauseCommand = "M0";
            if (string.IsNullOrWhiteSpace(PageBreakCommand)) PageBreakCommand = "M0";
            UgsExecutablePath ??= string.Empty;
            SerialPortName ??= string.Empty;
            if (BaudRate <= 0) BaudRate = 115200;
            if (DefaultTravelSpeedMmPerSec <= 0) DefaultTravelSpeedMmPerSec = 120.0;
            if (DefaultDrawSpeedMmPerSec <= 0) DefaultDrawSpeedMmPerSec = 50.0;
            if (CollinearToleranceMm < 0) CollinearToleranceMm = 0.05;
        }

        public void Save(string? path = null)
        {
            Normalize();
            string targetPath = path ?? DefaultFilePath;
            string json = JsonSerializer.Serialize(this, JsonOptions);
            SafeConfigStorage.AtomicWriteWithBackup(targetPath, json);
        }
    }
}

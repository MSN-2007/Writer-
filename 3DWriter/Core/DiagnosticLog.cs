using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace _3DWriter.Core
{
    /// <summary>
    /// Best-effort, size-capped diagnostic logger for save, import, and layout errors.
    /// </summary>
    public static class DiagnosticLog
    {
        public const string LogFileName = "diagnostic.log";
        public const long DefaultMaxBytes = 256 * 1024;

        private static readonly object Sync = new object();

        public static string DefaultLogPath =>
            Path.Combine(SafeConfigStorage.WritableRoot, LogFileName);

        public static void LogError(
            string category,
            string message,
            Exception? ex = null,
            string? logPath = null,
            long maxBytes = DefaultMaxBytes)
        {
            try
            {
                string targetPath = string.IsNullOrWhiteSpace(logPath) ? DefaultLogPath : logPath;
                string safeCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
                string safeMessage = message ?? string.Empty;

                var sb = new StringBuilder();
                sb.Append('[').Append(DateTimeOffset.UtcNow.ToString("O")).Append("] ");
                sb.Append("[ERROR] [").Append(safeCategory).Append("] ");
                sb.AppendLine(safeMessage);

                if (ex != null)
                {
                    sb.Append("  Exception: ").Append(ex.GetType().FullName).Append(": ").AppendLine(ex.Message);
                    if (!string.IsNullOrWhiteSpace(ex.StackTrace))
                    {
                        sb.AppendLine(ex.StackTrace);
                    }
                }

                string entry = sb.ToString();
                long entryBytes = Encoding.UTF8.GetByteCount(entry);

                lock (Sync)
                {
                    string? dir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    if (maxBytes > 0 && File.Exists(targetPath))
                    {
                        long currentLength = new FileInfo(targetPath).Length;
                        if (currentLength > 0 && currentLength + entryBytes > maxBytes)
                        {
                            string rotatedPath = targetPath + ".1";
                            File.Move(targetPath, rotatedPath, overwrite: true);
                        }
                    }

                    File.AppendAllText(targetPath, entry, Encoding.UTF8);
                }
            }
            catch
            {
                // Best effort only: diagnostic logging must never throw.
            }
        }

        public static string ExportDiagnosticBundle(string? outputZipPath = null, string? writableRoot = null)
        {
            string root = string.IsNullOrWhiteSpace(writableRoot) ? SafeConfigStorage.WritableRoot : writableRoot;
            Directory.CreateDirectory(root);

            string targetZip = string.IsNullOrWhiteSpace(outputZipPath)
                ? Path.Combine(root, $"3dwriter_diagnostics_{DateTime.UtcNow:yyyyMMdd_HHmmss}.zip")
                : outputZipPath;

            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_diag_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var info = new StringBuilder();
                info.AppendLine($"TimestampUtc: {DateTimeOffset.UtcNow:O}");
                info.AppendLine($"OS: {RuntimeInformation.OSDescription}");
                info.AppendLine($"Arch: {RuntimeInformation.ProcessArchitecture}");
                info.AppendLine($"Framework: {RuntimeInformation.FrameworkDescription}");
                info.AppendLine($"WritableRoot: {root}");
                info.AppendLine($"HardwareVerified: false");
                File.WriteAllText(Path.Combine(tempDir, "system_info.txt"), info.ToString(), Encoding.UTF8);

                foreach (string name in new[] { LogFileName, LogFileName + ".1", "machine_profile.json", "app_settings.json" })
                {
                    string src = Path.Combine(root, name);
                    if (File.Exists(src))
                        File.Copy(src, Path.Combine(tempDir, name), overwrite: true);
                }

                string presetsDir = Path.Combine(root, "presets");
                if (Directory.Exists(presetsDir))
                {
                    string dstPresets = Path.Combine(tempDir, "presets");
                    Directory.CreateDirectory(dstPresets);
                    foreach (string f in Directory.GetFiles(presetsDir, "*.json"))
                        File.Copy(f, Path.Combine(dstPresets, Path.GetFileName(f)), overwrite: true);
                }

                if (File.Exists(targetZip))
                    File.Delete(targetZip);
                ZipFile.CreateFromDirectory(tempDir, targetZip);
                return targetZip;
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }
    }
}

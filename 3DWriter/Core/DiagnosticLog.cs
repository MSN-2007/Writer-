using System;
using System.IO;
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
    }
}

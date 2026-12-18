using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace _3DWriter.Core
{
    public static class SafeConfigStorage
    {
        private static readonly Lazy<string> CachedWritableRoot = new Lazy<string>(DetermineWritableRoot);

        public static string WritableRoot => CachedWritableRoot.Value;

        private static string DetermineWritableRoot()
        {
            string exeDir = AppContext.BaseDirectory;
            if (IsDirectoryWritable(exeDir))
                return exeDir;

            string localAppData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "3DWriter");
            Directory.CreateDirectory(localAppData);
            return localAppData;
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                if (!Directory.Exists(dir))
                    return false;

                string probe = Path.Combine(dir, $".write_probe_{Guid.NewGuid():N}.tmp");
                using (FileStream fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.WriteByte(0);
                }
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void AtomicWriteWithBackup(string targetPath, string content)
        {
            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmpPath = targetPath + ".tmp";
            string bakPath = targetPath + ".bak";

            File.WriteAllText(tmpPath, content, Encoding.UTF8);

            if (File.Exists(targetPath))
            {
                try
                {
                    File.Replace(tmpPath, targetPath, bakPath, ignoreMetadataErrors: true);
                    return;
                }
                catch
                {
                    File.Copy(targetPath, bakPath, overwrite: true);
                    File.Move(tmpPath, targetPath, overwrite: true);
                    return;
                }
            }

            File.Move(tmpPath, targetPath, overwrite: true);
        }

        public static T? LoadJsonWithBackup<T>(string targetPath, JsonSerializerOptions options, out bool recoveredFromBackup) where T : class
        {
            recoveredFromBackup = false;

            if (TryDeserializeFile(targetPath, options, out T? primary))
                return primary;

            if (File.Exists(targetPath))
            {
                TryPreserveCorruptFile(targetPath);
            }

            string bakPath = targetPath + ".bak";
            if (TryDeserializeFile(bakPath, options, out T? backup))
            {
                recoveredFromBackup = true;
                return backup;
            }

            return null;
        }

        private static bool TryDeserializeFile<T>(string path, JsonSerializerOptions options, out T? result) where T : class
        {
            result = null;
            try
            {
                if (!File.Exists(path))
                    return false;

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return false;

                result = JsonSerializer.Deserialize<T>(json, options);
                return result != null;
            }
            catch
            {
                return false;
            }
        }

        private static void TryPreserveCorruptFile(string path)
        {
            try
            {
                string corruptPath = path + ".corrupt";
                File.Copy(path, corruptPath, overwrite: true);
            }
            catch
            {
                // Best effort only
            }
        }
    }
}

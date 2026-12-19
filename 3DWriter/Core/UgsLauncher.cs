using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace _3DWriter.Core
{
    public sealed class UgsLaunchResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        public string JobFilePath { get; init; } = string.Empty;
        public string ExecutablePath { get; init; } = string.Empty;
        public IReadOnlyList<string> GeneratedFiles { get; init; } = Array.Empty<string>();
    }

    public static class UgsLauncher
    {
        public static string DefaultJobsDir =>
            Path.Combine(SafeConfigStorage.WritableRoot, "jobs");

        public static IReadOnlyList<string> SaveJobFiles(
            MultiPageGCodeResult gcode,
            bool singleFileWithM0,
            string? jobsDir = null,
            string? jobPrefix = null)
        {
            if (gcode == null) throw new ArgumentNullException(nameof(gcode));
            if (!gcode.Success || gcode.PageOutputs.Count == 0)
                throw new InvalidOperationException("Cannot save UGS job because G-code generation did not succeed.");

            string dir = string.IsNullOrWhiteSpace(jobsDir) ? DefaultJobsDir : jobsDir;
            Directory.CreateDirectory(dir);

            string safePrefix = string.IsNullOrWhiteSpace(jobPrefix)
                ? $"job_{DateTime.Now:yyyyMMdd_HHmmss}"
                : SanitizeFileName(jobPrefix);

            string basePath = Path.Combine(dir, safePrefix + ".gcode");
            var planned = PlotSessionService.PlanExportFiles(basePath, gcode, singleFileWithM0);
            var written = new List<string>(planned.Count);
            foreach (var (filePath, content) in planned)
            {
                File.WriteAllText(filePath, content, Encoding.ASCII);
                written.Add(filePath);
            }
            return written;
        }

        public static string? ResolveUgsExecutable(string? configuredPath)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                string trimmed = configuredPath.Trim().Trim('"');
                return File.Exists(trimmed) ? trimmed : null;
            }

            foreach (string candidate in GetCommonCandidates())
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrWhiteSpace(pathEnv))
            {
                string[] exeNames = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                    ? new[] { "ugsplatform64.exe", "ugsplatform.exe", "ugsplatform.cmd", "ugsplatform.bat" }
                    : new[] { "ugsplatform", "ugs-platform" };

                foreach (string folder in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    foreach (string exe in exeNames)
                    {
                        string candidate = Path.Combine(folder.Trim(), exe);
                        if (File.Exists(candidate))
                            return candidate;
                    }
                }
            }

            return null;
        }

        public static UgsLaunchResult SendToUgs(
            MultiPageGCodeResult gcode,
            bool singleFileWithM0,
            string? configuredUgsPath,
            string? jobsDir = null,
            string? jobPrefix = null,
            Func<ProcessStartInfo, bool>? launchProcess = null)
        {
            try
            {
                IReadOnlyList<string> savedFiles = SaveJobFiles(gcode, singleFileWithM0, jobsDir, jobPrefix);
                string launchFile = savedFiles[0];
                IReadOnlyList<string> allFiles = savedFiles;

                if (savedFiles.Count > 1 && !singleFileWithM0)
                {
                    // UGS opens one job at a time. Send the complete M0-paused job so a
                    // multi-page export cannot stop after the first page.
                    if (string.IsNullOrWhiteSpace(gcode.CombinedGCodeWithM0))
                    {
                        return new UgsLaunchResult
                        {
                            Success = false,
                            JobFilePath = launchFile,
                            GeneratedFiles = savedFiles,
                            Message = $"Cannot send a split job: the combined G-code is empty. Regenerate the job and try again."
                        };
                    }

                    string dir = Path.GetDirectoryName(launchFile) ?? Directory.GetCurrentDirectory();
                    launchFile = Path.Combine(
                        dir,
                        Path.GetFileNameWithoutExtension(launchFile) + "_combined.gcode");
                    File.WriteAllText(launchFile, gcode.CombinedGCodeWithM0, Encoding.ASCII);
                    allFiles = savedFiles.Append(launchFile).ToArray();
                }

                UgsLaunchResult result = LaunchWithGCode(
                    launchFile,
                    configuredUgsPath,
                    new[] { launchFile },
                    launchProcess);

                if (!result.Success)
                {
                    return new UgsLaunchResult
                    {
                        Success = false,
                        JobFilePath = result.JobFilePath,
                        ExecutablePath = result.ExecutablePath,
                        GeneratedFiles = allFiles,
                        Message = result.Message
                    };
                }

                if (allFiles.Count == 1)
                    return result;

                return new UgsLaunchResult
                {
                    Success = true,
                    JobFilePath = result.JobFilePath,
                    ExecutablePath = result.ExecutablePath,
                    GeneratedFiles = allFiles,
                    Message = $"Sent combined job '{Path.GetFileName(launchFile)}' to UGS ({Path.GetFileName(result.ExecutablePath)}); also saved {savedFiles.Count} page file(s)."
                };
            }
            catch (Exception ex)
            {
                return new UgsLaunchResult
                {
                    Success = false,
                    Message = $"Could not prepare or send the UGS job: {ex.Message}"
                };
            }
        }

        public static UgsLaunchResult LaunchWithGCode(
            string gcodeFilePath,
            string? configuredUgsPath,
            IReadOnlyList<string>? allFiles = null,
            Func<ProcessStartInfo, bool>? launchProcess = null,
            Func<ProcessStartInfo, Process?>? startProcess = null)
        {
            IReadOnlyList<string> files = allFiles ?? new[] { gcodeFilePath };
            string? exe = ResolveUgsExecutable(configuredUgsPath);
            if (string.IsNullOrWhiteSpace(exe))
            {
                return new UgsLaunchResult
                {
                    Success = false,
                    JobFilePath = gcodeFilePath,
                    GeneratedFiles = files,
                    Message = $"Prepared {files.Count} G-code job file(s) at '{gcodeFilePath}', but Universal G-code Sender (UGS) was not found. Set 'UGS Executable Path' in Machine Profile or open that file in UGS."
                };
            }

            try
            {
                ProcessStartInfo psi;
                if (exe.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                {
                    psi = new ProcessStartInfo("java", $"-jar \"{exe}\" \"{gcodeFilePath}\"")
                    {
                        UseShellExecute = false
                    };
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) && exe.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    psi = new ProcessStartInfo("open", $"-a \"{exe}\" \"{gcodeFilePath}\"")
                    {
                        UseShellExecute = false
                    };
                }
                else
                {
                    psi = new ProcessStartInfo(exe, $"\"{gcodeFilePath}\"")
                    {
                        UseShellExecute = false,
                        RedirectStandardError = true
                    };
                }

                if (launchProcess is not null)
                {
                    if (!launchProcess(psi))
                    {
                        return new UgsLaunchResult
                        {
                            Success = false,
                            JobFilePath = gcodeFilePath,
                            ExecutablePath = exe,
                            GeneratedFiles = files,
                            Message = $"Prepared job at '{gcodeFilePath}', but UGS ({exe}) did not start."
                        };
                    }
                }
                else
                {
                    using Process? process = startProcess is not null
                        ? startProcess(psi)
                        : Process.Start(psi);
                    if (process is null)
                    {
                        return new UgsLaunchResult
                        {
                            Success = false,
                            JobFilePath = gcodeFilePath,
                            ExecutablePath = exe,
                            GeneratedFiles = files,
                            Message = $"Prepared job at '{gcodeFilePath}', but UGS ({exe}) did not start."
                        };
                    }

                    // Give a GUI UGS time to stay up, but catch launchers/exes that
                    // die immediately (missing DLL, bad path, invalid jar, etc.).
                    if (process.WaitForExit(500))
                    {
                        string stderr = process.StandardError.ReadToEnd().Trim();
                        if (process.ExitCode != 0)
                        {
                            string detail = string.IsNullOrWhiteSpace(stderr) ? $"exit code {process.ExitCode}" : stderr;
                            return new UgsLaunchResult
                            {
                                Success = false,
                                JobFilePath = gcodeFilePath,
                                ExecutablePath = exe,
                                GeneratedFiles = files,
                                Message = $"UGS ({exe}) exited immediately with {detail}. The job is saved at '{gcodeFilePath}'."
                            };
                        }
                    }
                }

                return new UgsLaunchResult
                {
                    Success = true,
                    JobFilePath = gcodeFilePath,
                    ExecutablePath = exe,
                    GeneratedFiles = files,
                    Message = $"Sent {files.Count} job file(s) to UGS ({Path.GetFileName(exe)}): {gcodeFilePath}"
                };
            }
            catch (Exception ex)
            {
                return new UgsLaunchResult
                {
                    Success = false,
                    JobFilePath = gcodeFilePath,
                    ExecutablePath = exe,
                    GeneratedFiles = files,
                    Message = $"Prepared job at '{gcodeFilePath}', but could not launch UGS ({exe}): {ex.Message}"
                };
            }
        }

        private static IEnumerable<string> GetCommonCandidates()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                yield return Path.Combine(progFiles, "ugsplatform", "bin", "ugsplatform64.exe");
                yield return Path.Combine(progFiles, "ugsplatform", "bin", "ugsplatform.exe");
                yield return Path.Combine(progFilesX86, "ugsplatform", "bin", "ugsplatform.exe");
                yield return Path.Combine(localApp, "ugsplatform", "bin", "ugsplatform64.exe");
                yield return Path.Combine(userProfile, "ugsplatform", "bin", "ugsplatform64.exe");
                yield return Path.Combine(userProfile, "Downloads", "ugsplatform", "bin", "ugsplatform64.exe");
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                yield return "/Applications/Universal Gcode Sender.app/Contents/MacOS/ugsplatform";
                yield return "/Applications/ugsplatform.app/Contents/MacOS/ugsplatform";
            }
            else
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                yield return "/usr/local/bin/ugsplatform";
                yield return "/opt/ugsplatform/bin/ugsplatform";
                yield return Path.Combine(home, "ugsplatform", "bin", "ugsplatform");
            }
        }

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
                sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            return sb.ToString();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace _3DWriter.Core
{
    /// <summary>Low-level line transport to a GRBL controller (real serial port or a test double).</summary>
    public interface IGrblTransport : IDisposable
    {
        void WriteLine(string line);

        /// <summary>Sends a single GRBL real-time byte (e.g. '?', '!', '~', 0x18).</summary>
        void WriteRealtime(byte b);

        /// <summary>Reads one line, or returns null when <paramref name="timeoutMs"/> elapses.</summary>
        string? ReadLine(int timeoutMs);
    }

    public sealed class SerialGrblTransport : IGrblTransport
    {
        private readonly SerialPort _port;

        public SerialGrblTransport(string portName, int baudRate = 115200)
        {
            _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
            {
                NewLine = "\n",
                ReadTimeout = 500,
                WriteTimeout = 2000,
                DtrEnable = true
            };
            _port.Open();
            WaitForGrblBoot();
        }

        private void WaitForGrblBoot()
        {
            // Opening a serial port with DTR high resets Arduino Uno; wait for GRBL's startup banner (~1.8-2.2s).
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2800)
            {
                string? line = ReadLine(250);
                if (line != null && line.IndexOf("Grbl", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Thread.Sleep(150);
                    break;
                }
            }
            _port.DiscardInBuffer();
        }

        public static string[] ListPorts()
        {
            try
            {
                string[] names = SerialPort.GetPortNames();
                Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                return names;
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        public void WriteLine(string line) => _port.Write(line + "\n");

        public void WriteRealtime(byte b) => _port.Write(new[] { b }, 0, 1);

        public string? ReadLine(int timeoutMs)
        {
            int previous = _port.ReadTimeout;
            try
            {
                _port.ReadTimeout = Math.Max(1, timeoutMs);
                return _port.ReadLine().Trim('\r', '\n', ' ');
            }
            catch (TimeoutException)
            {
                return null;
            }
            finally
            {
                _port.ReadTimeout = previous;
            }
        }

        public void Dispose()
        {
            try
            {
                if (_port.IsOpen) _port.Close();
            }
            catch
            {
                // ignore close errors
            }
            _port.Dispose();
        }
    }

    public sealed class GrblProgress
    {
        public int LinesSent { get; init; }
        public int TotalLines { get; init; }
        public string CurrentLine { get; init; } = string.Empty;
        public string State { get; init; } = string.Empty;
    }

    public sealed class GrblStreamResult
    {
        public bool Success { get; init; }
        public bool Cancelled { get; init; }
        public int LinesSent { get; init; }
        public string Error { get; init; } = string.Empty;
    }

    /// <summary>
    /// Streams a plain GRBL job over a transport using simple send/wait-for-"ok" flow control.
    /// Uses only documented GRBL 1.1 behaviour: "ok"/"error:N"/"ALARM:N" responses and the real-time
    /// commands '?' (status), '!' (feed hold), '~' (cycle start/resume) and 0x18 (soft reset).
    /// NOT verified on physical hardware.
    /// </summary>
    public static class GrblStreamer
    {
        public static IReadOnlyList<string> PrepareLines(string gcode)
        {
            var lines = new List<string>();
            foreach (string raw in (gcode ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
            {
                string line = StripComments(raw).Trim();
                if (line.Length > 0)
                    lines.Add(line);
            }
            return lines;
        }

        public static bool IsProgramPause(string line)
        {
            string t = line.Trim().ToUpperInvariant();
            return t == "M0" || t == "M00";
        }

        public static GrblStreamResult Stream(
            IGrblTransport transport,
            string gcode,
            Action<GrblProgress>? progress = null,
            Func<string, bool>? onPause = null,
            CancellationToken cancellation = default,
            string? safePenUpLine = null,
            int okTimeoutMs = 30000,
            int holdWaitMs = 60000)
        {
            if (transport == null) throw new ArgumentNullException(nameof(transport));

            IReadOnlyList<string> lines = PrepareLines(gcode);
            if (lines.Count == 0)
                return new GrblStreamResult { Success = false, Error = "No G-code lines to send." };

            DrainInput(transport);

            int sent = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (cancellation.IsCancellationRequested)
                    return Abort(transport, sent, "Cancelled by user.", true, safePenUpLine);

                string line = lines[i];
                transport.WriteLine(line);
                progress?.Invoke(new GrblProgress { LinesSent = sent, TotalLines = lines.Count, CurrentLine = line, State = "sending" });

                string? failure = WaitForOk(transport, okTimeoutMs, cancellation);
                if (failure != null)
                {
                    bool cancelled = cancellation.IsCancellationRequested;
                    return Abort(transport, sent, $"Line {i + 1} '{line}': {failure}", cancelled, safePenUpLine);
                }

                sent++;

                if (IsProgramPause(line))
                {
                    progress?.Invoke(new GrblProgress { LinesSent = sent, TotalLines = lines.Count, CurrentLine = line, State = "waiting for hold" });
                    WaitForState(transport, "Hold", holdWaitMs, cancellation);

                    progress?.Invoke(new GrblProgress { LinesSent = sent, TotalLines = lines.Count, CurrentLine = line, State = "paused" });
                    bool resume = onPause?.Invoke(line) ?? true;
                    if (!resume || cancellation.IsCancellationRequested)
                        return Abort(transport, sent, "Stopped at pause.", true, safePenUpLine);

                    transport.WriteRealtime((byte)'~');
                }
            }

            WaitForState(transport, "Idle", Math.Max(holdWaitMs, 120000), cancellation);
            progress?.Invoke(new GrblProgress { LinesSent = sent, TotalLines = lines.Count, State = "done" });
            return new GrblStreamResult { Success = true, LinesSent = sent };
        }

        private static GrblStreamResult Abort(IGrblTransport transport, int sent, string error, bool cancelled, string? safePenUpLine)
        {
            try
            {
                transport.WriteRealtime((byte)'!');
                transport.WriteRealtime(0x18);
                if (!string.IsNullOrWhiteSpace(safePenUpLine))
                {
                    Thread.Sleep(300);
                    DrainInput(transport);
                    transport.WriteLine(safePenUpLine!.Trim());
                }
            }
            catch
            {
                // Best effort only.
            }

            return new GrblStreamResult { Success = false, Cancelled = cancelled, LinesSent = sent, Error = error };
        }

        private static string? WaitForOk(IGrblTransport transport, int timeoutMs, CancellationToken cancellation)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (cancellation.IsCancellationRequested)
                    return "cancelled";

                string? reply = transport.ReadLine(200);
                if (reply == null || reply.Length == 0)
                    continue;

                if (reply.Equals("ok", StringComparison.OrdinalIgnoreCase))
                    return null;
                if (reply.StartsWith("error", StringComparison.OrdinalIgnoreCase))
                    return reply;
                if (reply.StartsWith("ALARM", StringComparison.OrdinalIgnoreCase))
                    return reply + " (clear the alarm / unlock in UGS, then retry)";
                // Ignore status reports "<...>", messages "[...]", and banners.
            }
            return "timed out waiting for 'ok'";
        }

        /// <summary>Polls '?' until the status report starts with &lt;state; returns false on timeout.</summary>
        private static bool WaitForState(IGrblTransport transport, string state, int timeoutMs, CancellationToken cancellation)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs && !cancellation.IsCancellationRequested)
            {
                transport.WriteRealtime((byte)'?');
                string? reply = transport.ReadLine(250);
                if (reply != null &&
                    reply.StartsWith("<" + state, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void DrainInput(IGrblTransport transport)
        {
            for (int i = 0; i < 20; i++)
            {
                if (transport.ReadLine(50) == null)
                    break;
            }
        }

        private static string StripComments(string line)
        {
            var sb = new StringBuilder(line.Length);
            bool inParen = false;
            foreach (char c in line)
            {
                if (c == ';' && !inParen) break;
                if (c == '(') { inParen = true; continue; }
                if (c == ')') { inParen = false; continue; }
                if (!inParen) sb.Append(c);
            }
            return sb.ToString();
        }

        public static string DescribeResult(GrblStreamResult r) =>
            r.Success
                ? string.Format(CultureInfo.InvariantCulture, "Streamed {0} lines to GRBL.", r.LinesSent)
                : (r.Cancelled ? "Stopped: " : "Stream failed: ") + r.Error;
    }
}

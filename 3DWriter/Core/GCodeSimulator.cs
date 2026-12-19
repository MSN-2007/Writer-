using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace _3DWriter.Core
{
    public sealed class GCodeSegment
    {
        public GCodeSegment(
            double x1,
            double y1,
            double x2,
            double y2,
            bool isPenDown,
            bool isRapid,
            double feedMmPerMin,
            int lineNumber)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            IsPenDown = isPenDown;
            IsRapid = isRapid;
            FeedMmPerMin = feedMmPerMin;
            LineNumber = lineNumber;
        }

        public double X1 { get; }
        public double Y1 { get; }
        public double X2 { get; }
        public double Y2 { get; }
        public bool IsPenDown { get; }
        public bool IsRapid { get; }
        public double FeedMmPerMin { get; }
        public int LineNumber { get; }

        public double LengthMm
        {
            get
            {
                double dx = X2 - X1;
                double dy = Y2 - Y1;
                return Math.Sqrt(dx * dx + dy * dy);
            }
        }
    }

    public sealed class GCodeSimulationResult
    {
        public IReadOnlyList<GCodeSegment> Segments { get; init; } = Array.Empty<GCodeSegment>();
        public double TotalPathLengthMm { get; init; }
        public double PenDownLengthMm { get; init; }
        public double PenUpLengthMm { get; init; }
        public int PenLiftCount { get; init; }
        public int PenDownCount { get; init; }
        public int PagePauseCount { get; init; }
        public double EstimatedTimeSeconds { get; init; }
        public double MinX { get; init; }
        public double MaxX { get; init; }
        public double MinY { get; init; }
        public double MaxY { get; init; }
        public bool EndedWithProgramEnd { get; init; }
        public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    }

    public static class GCodeSimulator
    {
        private static readonly Regex ParenCommentRegex = new Regex(@"\([^)]*\)", RegexOptions.Compiled);
        private static readonly Regex WordRegex = new Regex(@"([A-Za-z])\s*([+-]?(?:\d+\.?\d*|\.\d+))", RegexOptions.Compiled);

        public static GCodeSimulationResult Simulate(
            string gcodeText,
            string penUpCommand,
            string penDownCommand,
            double defaultTravelFeedMmMin = 7200.0,
            double defaultDrawFeedMmMin = 3000.0)
        {
            List<GCodeSegment> segments = new List<GCodeSegment>();
            List<string> warnings = new List<string>();

            string normalizedUp = NormalizeCommand(penUpCommand);
            string normalizedDown = NormalizeCommand(penDownCommand);

            double curX = 0.0;
            double curY = 0.0;
            double minX = 0.0;
            double maxX = 0.0;
            double minY = 0.0;
            double maxY = 0.0;

            bool isPenDown = false;
            bool isAbsolute = true;
            double unitScale = 1.0; // G21 mm
            int motionMode = 0; // G0
            double lastFeed = defaultTravelFeedMmMin;
            bool ended = false;

            double totalLength = 0.0;
            double penDownLength = 0.0;
            double penUpLength = 0.0;
            int penLiftCount = 0;
            int penDownCount = 0;
            int pagePauseCount = 0;
            double totalTimeSec = 0.0;

            string[] rawLines = (gcodeText ?? string.Empty).Replace("\r\n", "\n").Split('\n');

            for (int i = 0; i < rawLines.Length; i++)
            {
                int lineNumber = i + 1;
                string cleaned = StripComments(rawLines[i]);
                if (string.IsNullOrWhiteSpace(cleaned))
                    continue;

                if (ended)
                {
                    warnings.Add($"Line {lineNumber}: Commands after M2/M30 are ignored.");
                    break;
                }

                string normalizedLine = NormalizeCommand(cleaned);

                // Check explicit pen up/down command match first
                if (!string.IsNullOrEmpty(normalizedUp) && normalizedLine == normalizedUp)
                {
                    if (isPenDown)
                    {
                        penLiftCount++;
                        isPenDown = false;
                    }
                    continue;
                }

                if (!string.IsNullOrEmpty(normalizedDown) && normalizedLine == normalizedDown)
                {
                    if (!isPenDown)
                    {
                        penDownCount++;
                        isPenDown = true;
                    }
                    continue;
                }

                MatchCollection matches = WordRegex.Matches(cleaned);
                if (matches.Count == 0)
                    continue;

                bool hasX = false;
                bool hasY = false;
                bool hasZ = false;
                double xVal = 0.0;
                double yVal = 0.0;
                bool isG92 = false;
                bool isG4 = false;
                bool hasDwellP = false;
                double dwellSec = 0.0;
                int? explicitG = null;

                foreach (Match match in matches)
                {
                    char letter = char.ToUpperInvariant(match.Groups[1].Value[0]);
                    if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                        continue;

                    switch (letter)
                    {
                        case 'G':
                            int gCode = (int)Math.Round(val);
                            if (gCode == 0 || gCode == 1)
                            {
                                motionMode = gCode;
                                explicitG = gCode;
                            }
                            else if (gCode == 2 || gCode == 3)
                            {
                                warnings.Add($"Line {lineNumber}: Arc command G{gCode} is not supported by linear plotter simulator.");
                            }
                            else if (gCode == 4)
                            {
                                isG4 = true;
                            }
                            else if (gCode == 20)
                            {
                                unitScale = 25.4;
                                warnings.Add($"Line {lineNumber}: G20 (inches) detected; GRBL plotter expects G21 (mm).");
                            }
                            else if (gCode == 21)
                            {
                                unitScale = 1.0;
                            }
                            else if (gCode == 90)
                            {
                                isAbsolute = true;
                            }
                            else if (gCode == 91)
                            {
                                isAbsolute = false;
                                warnings.Add($"Line {lineNumber}: G91 (relative mode) detected; verify origin behavior.");
                            }
                            else if (gCode == 92)
                            {
                                isG92 = true;
                            }
                            else if (gCode == 28)
                            {
                                warnings.Add($"Line {lineNumber}: Unexpected G28 homing command.");
                            }
                            break;

                        case 'M':
                            int mCode = (int)Math.Round(val);
                            if (mCode == 0 || mCode == 1)
                            {
                                pagePauseCount++;
                            }
                            else if (mCode == 2 || mCode == 30)
                            {
                                ended = true;
                            }
                            else
                            {
                                warnings.Add($"Line {lineNumber}: Unrecognized M{mCode} command (does not match Pen Up/Down '{penUpCommand}' / '{penDownCommand}').");
                            }
                            break;

                        case 'X':
                            hasX = true;
                            xVal = val * unitScale;
                            break;

                        case 'Y':
                            hasY = true;
                            yVal = val * unitScale;
                            break;

                        case 'Z':
                            hasZ = true;
                            break;

                        case 'F':
                            if (val > 0)
                                lastFeed = val * unitScale;
                            break;

                        case 'P':
                            hasDwellP = true;
                            dwellSec = val;
                            break;

                        case 'S':
                            if (isG4 && !hasDwellP)
                                dwellSec = val;
                            break;
                    }
                }

                if (hasZ)
                {
                    warnings.Add($"Line {lineNumber}: Z-axis move detected; GRBL pen plotter uses servo commands instead of Z.");
                }

                if (isG4)
                {
                    if (dwellSec > 0)
                        totalTimeSec += dwellSec;
                    continue;
                }

                if (isG92)
                {
                    if (hasX) curX = xVal;
                    if (hasY) curY = yVal;
                    minX = Math.Min(minX, curX);
                    maxX = Math.Max(maxX, curX);
                    minY = Math.Min(minY, curY);
                    maxY = Math.Max(maxY, curY);
                    continue;
                }

                if (hasX || hasY)
                {
                    double nextX = isAbsolute ? (hasX ? xVal : curX) : (curX + (hasX ? xVal : 0.0));
                    double nextY = isAbsolute ? (hasY ? yVal : curY) : (curY + (hasY ? yVal : 0.0));

                    bool isRapid = (explicitG ?? motionMode) == 0;
                    double feed = lastFeed > 0
                        ? lastFeed
                        : (isRapid ? defaultTravelFeedMmMin : defaultDrawFeedMmMin);

                    GCodeSegment seg = new GCodeSegment(curX, curY, nextX, nextY, isPenDown, isRapid, feed, lineNumber);
                    segments.Add(seg);

                    double len = seg.LengthMm;
                    totalLength += len;
                    if (isPenDown)
                        penDownLength += len;
                    else
                        penUpLength += len;

                    if (feed > 0)
                        totalTimeSec += len / (feed / 60.0);

                    curX = nextX;
                    curY = nextY;

                    minX = Math.Min(minX, curX);
                    maxX = Math.Max(maxX, curX);
                    minY = Math.Min(minY, curY);
                    maxY = Math.Max(maxY, curY);
                }
            }

            if (!ended && segments.Count > 0)
            {
                warnings.Add("Missing M2/M30 program end command.");
            }

            return new GCodeSimulationResult
            {
                Segments = segments,
                TotalPathLengthMm = totalLength,
                PenDownLengthMm = penDownLength,
                PenUpLengthMm = penUpLength,
                PenLiftCount = penLiftCount,
                PenDownCount = penDownCount,
                PagePauseCount = pagePauseCount,
                EstimatedTimeSeconds = totalTimeSec,
                MinX = minX,
                MaxX = maxX,
                MinY = minY,
                MaxY = maxY,
                EndedWithProgramEnd = ended,
                Warnings = warnings
            };
        }

        private static string StripComments(string line)
        {
            if (string.IsNullOrEmpty(line))
                return string.Empty;

            int semi = line.IndexOf(';');
            if (semi >= 0)
                line = line.Substring(0, semi);

            line = ParenCommentRegex.Replace(line, " ");
            return line.Trim();
        }

        public static string NormalizeCommand(string? command)
        {
            if (string.IsNullOrWhiteSpace(command))
                return string.Empty;

            string[] tokens = command.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", tokens).ToUpperInvariant();
        }
    }
}

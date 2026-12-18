using System;
using System.Collections.Generic;
using System.Text;

namespace _3DWriter.Core
{
    public enum ScriptMode
    {
        Normal,
        Superscript,
        Subscript
    }

    public readonly struct EquationGlyphRun
    {
        public EquationGlyphRun(char ch, ScriptMode mode, int sourceLine, int sourceColumn)
        {
            Char = ch;
            Mode = mode;
            SourceLine = sourceLine;
            SourceColumn = sourceColumn;
        }

        public char Char { get; }
        public ScriptMode Mode { get; }
        public int SourceLine { get; }
        public int SourceColumn { get; }
    }

    public static class EquationParser
    {
        public const double ScriptScaleFactor = 0.62;
        public const double SuperscriptYOffsetFactor = -0.28; // raised relative to normal top
        public const double SubscriptYOffsetFactor = 0.36;    // lowered relative to normal top
        public const string DisabledMarkerText = "[EQ]";

        private static readonly Dictionary<char, char> UnicodeSuperscripts = new Dictionary<char, char>
        {
            ['⁰'] = '0',
            ['¹'] = '1',
            ['²'] = '2',
            ['³'] = '3',
            ['⁴'] = '4',
            ['⁵'] = '5',
            ['⁶'] = '6',
            ['⁷'] = '7',
            ['⁸'] = '8',
            ['⁹'] = '9',
            ['⁺'] = '+',
            ['⁻'] = '-',
            ['⁼'] = '=',
            ['⁽'] = '(',
            ['⁾'] = ')',
            ['ⁿ'] = 'n',
            ['ⁱ'] = 'i'
        };

        private static readonly Dictionary<char, char> UnicodeSubscripts = new Dictionary<char, char>
        {
            ['₀'] = '0',
            ['₁'] = '1',
            ['₂'] = '2',
            ['₃'] = '3',
            ['₄'] = '4',
            ['₅'] = '5',
            ['₆'] = '6',
            ['₇'] = '7',
            ['₈'] = '8',
            ['₉'] = '9',
            ['₊'] = '+',
            ['₋'] = '-',
            ['₌'] = '=',
            ['₍'] = '(',
            ['₎'] = ')',
            ['ₐ'] = 'a',
            ['ₑ'] = 'e',
            ['ᵢ'] = 'i',
            ['ₒ'] = 'o',
            ['ᵣ'] = 'r',
            ['ᵤ'] = 'u',
            ['ᵥ'] = 'v',
            ['ₓ'] = 'x',
            ['ₙ'] = 'n'
        };

        public static bool IsEquationOperatorAt(string line, int index)
        {
            if (string.IsNullOrEmpty(line) || index <= 0 || index + 1 >= line.Length)
                return false;

            char op = line[index];
            char prev = line[index - 1];
            char next = line[index + 1];

            if (char.IsWhiteSpace(prev) || char.IsWhiteSpace(next))
                return false;

            if (op == '^')
                return true;

            if (op != '_')
                return false;

            // Distinguish math subscripts (x_1, x_i, x_(n+1), H_2O) from snake_case identifiers (my_file_name, MAX_VALUE, test_1)
            bool validLeft = prev == ')' ||
                             (char.IsLetter(prev) && (index - 2 < 0 || (!char.IsLetter(line[index - 2]) && line[index - 2] != '_')));
            if (!validLeft)
                return false;

            if (next == '(')
                return true;

            if (char.IsDigit(next))
            {
                int k = index + 1;
                while (k < line.Length && char.IsDigit(line[k]))
                    k++;
                return k >= line.Length || line[k] != '_';
            }

            if (char.IsLetter(next))
            {
                // Single-letter subscript like x_i or v_x (must not continue into a multi-letter word or another underscore)
                if (index + 2 >= line.Length)
                    return true;

                char after = line[index + 2];
                return !char.IsLetterOrDigit(after) && after != '_';
            }

            return false;
        }

        public static bool ContainsEquationSyntax(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (UnicodeSuperscripts.ContainsKey(c) || UnicodeSubscripts.ContainsKey(c))
                    return true;

                if (IsEquationOperatorAt(line, i))
                    return true;
            }

            return false;
        }

        public static bool IsGreek(char c) => CharacterFilter.IsGreekCodePoint(c);

        /// <summary>
        /// Parses a single line into glyph runs with Normal / Superscript / Subscript modes.
        /// Greek letters are always skipped.
        /// </summary>
        public static List<EquationGlyphRun> ParseLine(string line, int lineNumber)
        {
            List<EquationGlyphRun> runs = new List<EquationGlyphRun>();
            if (string.IsNullOrEmpty(line))
                return runs;

            int i = 0;
            while (i < line.Length)
            {
                char c = line[i];

                if (c == '\t')
                    c = ' ';

                if (IsGreek(c))
                {
                    i++;
                    continue;
                }

                if (UnicodeSuperscripts.TryGetValue(c, out char supMapped))
                {
                    runs.Add(new EquationGlyphRun(supMapped, ScriptMode.Superscript, lineNumber, i + 1));
                    i++;
                    continue;
                }

                if (UnicodeSubscripts.TryGetValue(c, out char subMapped))
                {
                    runs.Add(new EquationGlyphRun(subMapped, ScriptMode.Subscript, lineNumber, i + 1));
                    i++;
                    continue;
                }

                if (IsEquationOperatorAt(line, i))
                {
                    ScriptMode mode = c == '^' ? ScriptMode.Superscript : ScriptMode.Subscript;
                    i++; // skip '^' or '_'

                    if (line[i] == '(')
                    {
                        i++; // skip '('
                        while (i < line.Length && line[i] != ')')
                        {
                            char inner = line[i];
                            if (!IsGreek(inner))
                            {
                                runs.Add(new EquationGlyphRun(inner, mode, lineNumber, i + 1));
                            }
                            i++;
                        }
                        if (i < line.Length && line[i] == ')')
                            i++; // skip ')'
                    }
                    else
                    {
                        // Single character or contiguous digits for subscript/superscript
                        char first = line[i];
                        if (char.IsDigit(first))
                        {
                            while (i < line.Length && char.IsDigit(line[i]))
                            {
                                runs.Add(new EquationGlyphRun(line[i], mode, lineNumber, i + 1));
                                i++;
                            }
                        }
                        else
                        {
                            if (!IsGreek(first))
                                runs.Add(new EquationGlyphRun(first, mode, lineNumber, i + 1));
                            i++;
                        }
                    }
                    continue;
                }

                runs.Add(new EquationGlyphRun(c, ScriptMode.Normal, lineNumber, i + 1));
                i++;
            }

            return runs;
        }

        /// <summary>
        /// Replaces equation syntax spans with a marker while preserving surrounding text.
        /// Used when "Draw equations" is toggled off.
        /// </summary>
        public static string ReplaceWithMarker(string line)
        {
            if (!ContainsEquationSyntax(line))
                return line;

            string[] tokens = line.Split(' ');
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                if (ContainsEquationSyntax(tokens[i]))
                    sb.Append(DisabledMarkerText);
                else
                    sb.Append(tokens[i]);
            }
            return sb.ToString();
        }
    }
}

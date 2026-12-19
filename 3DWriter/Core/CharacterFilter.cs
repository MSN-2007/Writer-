using System;
using System.Collections.Generic;
using System.Text;

namespace _3DWriter.Core
{
    public enum SkippedCharacterCategory
    {
        Emoji,
        Greek,
        Unsupported
    }

    public sealed class SkippedCharacterSpan
    {
        public SkippedCharacterSpan(int startIndex, int length, string text, SkippedCharacterCategory category)
        {
            StartIndex = startIndex;
            Length = length;
            Text = text;
            Category = category;
        }

        public int StartIndex { get; }
        public int Length { get; }
        public string Text { get; }
        public SkippedCharacterCategory Category { get; }
    }

    public sealed class CharacterFilterResult
    {
        public string FilteredText { get; init; } = string.Empty;
        public IReadOnlyList<SkippedCharacterSpan> SkippedSpans { get; init; } = Array.Empty<SkippedCharacterSpan>();
        public int SkippedCount => SkippedSpans.Count;
        public int EmojiCount { get; init; }
        public int GreekCount { get; init; }
        public int UnsupportedCount { get; init; }

        public string ReportMessage
        {
            get
            {
                if (SkippedCount == 0)
                    return string.Empty;

                string noun = SkippedCount == 1 ? "character" : "characters";
                List<string> parts = new List<string>();
                if (EmojiCount > 0) parts.Add($"emoji: {EmojiCount}");
                if (GreekCount > 0) parts.Add($"Greek: {GreekCount}");
                if (UnsupportedCount > 0) parts.Add($"unsupported: {UnsupportedCount}");

                return $"{SkippedCount} {noun} skipped ({string.Join(", ", parts)})";
            }
        }
    }

    public static class CharacterFilter
    {
        public static CharacterFilterResult Filter(string input, HersheyFont font)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            string source = input ?? string.Empty;

            StringBuilder output = new StringBuilder(source.Length);
            List<SkippedCharacterSpan> skipped = new List<SkippedCharacterSpan>();
            int emojiCount = 0;
            int greekCount = 0;
            int unsupportedCount = 0;

            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];

                // Preserve line endings and explicit form-feed page breaks, and normalize tabs
                if (c == '\r' || c == '\n' || c == '\f')
                {
                    output.Append(c);
                    i++;
                    continue;
                }

                if (c == '\t')
                {
                    if (font.CanDraw(' '))
                    {
                        output.Append(' ');
                    }
                    else
                    {
                        skipped.Add(new SkippedCharacterSpan(i, 1, "\t", SkippedCharacterCategory.Unsupported));
                        unsupportedCount++;
                    }
                    i++;
                    continue;
                }

                // Handle surrogate pairs (most emojis and supplementary planes)
                if (char.IsHighSurrogate(c) && i + 1 < source.Length && char.IsLowSurrogate(source[i + 1]))
                {
                    int codePoint = char.ConvertToUtf32(c, source[i + 1]);
                    string glyphText = source.Substring(i, 2);
                    SkippedCharacterCategory cat = IsEmojiCodePoint(codePoint)
                        ? SkippedCharacterCategory.Emoji
                        : SkippedCharacterCategory.Unsupported;

                    skipped.Add(new SkippedCharacterSpan(i, 2, glyphText, cat));
                    if (cat == SkippedCharacterCategory.Emoji) emojiCount++;
                    else unsupportedCount++;

                    i += 2;
                    continue;
                }

                if (char.IsSurrogate(c))
                {
                    skipped.Add(new SkippedCharacterSpan(i, 1, source.Substring(i, 1), SkippedCharacterCategory.Unsupported));
                    unsupportedCount++;
                    i++;
                    continue;
                }

                // Always filter Greek letters regardless of font
                if (IsGreekCodePoint(c))
                {
                    skipped.Add(new SkippedCharacterSpan(i, 1, source.Substring(i, 1), SkippedCharacterCategory.Greek));
                    greekCount++;
                    i++;
                    continue;
                }

                // Always filter BMP emojis / variation selectors / ZWJ
                if (IsEmojiCodePoint(c))
                {
                    skipped.Add(new SkippedCharacterSpan(i, 1, source.Substring(i, 1), SkippedCharacterCategory.Emoji));
                    emojiCount++;
                    i++;
                    continue;
                }

                // Normalize common smart quotes/dashes? Keep strict: only draw if font supports it
                if (!font.CanDraw(c))
                {
                    skipped.Add(new SkippedCharacterSpan(i, 1, source.Substring(i, 1), SkippedCharacterCategory.Unsupported));
                    unsupportedCount++;
                    i++;
                    continue;
                }

                output.Append(c);
                i++;
            }

            return new CharacterFilterResult
            {
                FilteredText = output.ToString(),
                SkippedSpans = skipped,
                EmojiCount = emojiCount,
                GreekCount = greekCount,
                UnsupportedCount = unsupportedCount
            };
        }

        public static bool IsGreekCodePoint(int codePoint)
        {
            return (codePoint >= 0x0370 && codePoint <= 0x03FF) || // Greek and Coptic
                   (codePoint >= 0x1F00 && codePoint <= 0x1FFF);   // Greek Extended
        }

        public static bool IsEmojiCodePoint(int codePoint)
        {
            // Supplementary emoji & pictograph blocks
            if ((codePoint >= 0x1F300 && codePoint <= 0x1FAFF) ||
                (codePoint >= 0x1F1E6 && codePoint <= 0x1F1FF) || // Regional indicators (flags)
                (codePoint >= 0x1F000 && codePoint <= 0x1F02F) ||
                (codePoint >= 0x1F0A0 && codePoint <= 0x1F0FF))
            {
                return true;
            }

            // BMP dingbats, misc symbols, joiners & variation selectors used in emoji sequences
            if ((codePoint >= 0x2600 && codePoint <= 0x27BF) ||
                (codePoint >= 0xFE00 && codePoint <= 0xFE0F) ||
                codePoint == 0x200D || // Zero-width joiner
                codePoint == 0x20E3 || // Combining enclosing keycap
                codePoint == 0x231A || codePoint == 0x231B ||
                (codePoint >= 0x23E9 && codePoint <= 0x23FA) ||
                codePoint == 0x25AA || codePoint == 0x25AB ||
                codePoint == 0x25B6 || codePoint == 0x25C0 ||
                (codePoint >= 0x25FB && codePoint <= 0x25FE) ||
                codePoint == 0x2B05 || codePoint == 0x2B06 || codePoint == 0x2B07 ||
                codePoint == 0x2B1B || codePoint == 0x2B1C ||
                codePoint == 0x2B50 || codePoint == 0x2B55 ||
                codePoint == 0x3030 || codePoint == 0x303D ||
                codePoint == 0x3297 || codePoint == 0x3299)
            {
                return true;
            }

            return false;
        }
    }
}

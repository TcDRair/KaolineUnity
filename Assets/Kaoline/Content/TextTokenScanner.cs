using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Kaoline
{
    public enum TextTokenKind { Text, Kaomoji, Emoji, Hashtag }

    public readonly struct TextToken
    {
        public readonly TextTokenKind Kind;
        public readonly string Text, FaceId;
        public readonly int Start;
        public int Length => Text.Length;

        internal TextToken(TextTokenKind kind, string source, int start, int end, string faceId = null)
        {
            Kind = kind;
            Text = source.Substring(start, end - start);
            Start = start;
            FaceId = faceId;
        }
    }

    public sealed class TextTokenScanner
    {
        private readonly (string key, string id)[] faces;

        public TextTokenScanner(IEnumerable<Face> faces)
        {
            this.faces = faces.Where(f => f != null && !f.emoji && !string.IsNullOrWhiteSpace(f.body))
                .SelectMany(f => Spellings(f).Select(text => (key: Key(text), f.id))).Distinct()
                .Where(f => f.key.Length > 0)
                .OrderByDescending(f => f.key.Length).ToArray();
        }

        // Accept earlier post text without changing the source offsets used by inline scraps.
        static IEnumerable<string> Spellings(Face face)
        {
            yield return face.body;
            if (face.id == "CHEER") yield return "( ≧ᗜ≦)";
            if (face.id == "JOY") yield return "(°▽°) 💡!";
            if (face.id == "YUM") yield return "( ˃ ̵ ᗜ˂̵ )ペロ";
            if (face.id == "GASP")
                foreach (var gap in new[] { " ", "　" })
                foreach (var tail in new[] { " ", "  ", "　", " 　" })
                    yield return $"ﾟ{gap}ﾟ ( Д{tail})";
        }

        // Canonical decomposition also matches Hangul Jamo split across Mono text elements.
        internal static string Key(string value) => value.Replace("\uFE0F", "").Normalize(NormalizationForm.FormD);

        public IEnumerable<TextToken> Scan(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            var buffer = new StringBuilder(text.Length);
            var elements = new List<(int start, int offset, bool emoji)>();
            var boundaries = new Dictionary<int, int>();
            for (int start = 0; start < text.Length;)
            {
                int end = NextElement(text, start, out bool emoji);
                elements.Add((start, buffer.Length, emoji));
                buffer.Append(Key(text.Substring(start, end - start)));
                boundaries[buffer.Length] = elements.Count;
                start = end;
            }
            elements.Add((text.Length, buffer.Length, false));
            string normalized = buffer.ToString();
            string MatchKaomoji(int index, out int limit)
            {
                int offset = elements[index].offset;
                foreach (var face in faces)
                {
                    // Only accept a match ending on a complete original grapheme.
                    if (!boundaries.TryGetValue(offset + face.key.Length, out limit) ||
                        string.CompareOrdinal(normalized, offset, face.key, 0, face.key.Length) != 0) continue;
                    return face.id;
                }
                limit = index + 1;
                return null;
            }

            bool TryMatchHashtag(int index, out int limit)
            {
                limit = index + 1;
                var (start, _, emoji) = elements[index];
                int end = elements[index + 1].start;
                if (emoji || end != start + 1 || text[start] != '#') return false;
                if (start > 0 && !char.IsWhiteSpace(text[start - 1])) return false;

                int j = index + 1;
                bool hasNonHash = false;
                while (j < elements.Count - 1)
                {
                    var (s, _, isEmoji) = elements[j];
                    int e = elements[j + 1].start;
                    if (isEmoji || char.IsWhiteSpace(text[s])) break;
                    if (MatchKaomoji(j, out _) != null) break;
                    if (e != s + 1 || text[s] != '#') hasNonHash = true;
                    j++;
                }
                if (!hasNonHash) return false;
                limit = j;
                return true;
            }

            int plain = 0;
            for (int i = 0; i < elements.Count - 1;)
            {
                var (start, _, emoji) = elements[i];
                string id = MatchKaomoji(i, out int next);
                TextTokenKind kind = TextTokenKind.Text;
                if (id != null)
                {
                    kind = TextTokenKind.Kaomoji;
                }
                else if (TryMatchHashtag(i, out next))
                {
                    kind = TextTokenKind.Hashtag;
                }
                else if (emoji)
                {
                    kind = TextTokenKind.Emoji;
                    next = i + 1;
                }
                else
                {
                    i++;
                    continue;
                }
                i = next;
                if (plain < start) yield return new TextToken(TextTokenKind.Text, text, plain, start);
                plain = elements[i].start;
                yield return new TextToken(kind, text, start, plain, id);
            }
            if (plain < text.Length) yield return new TextToken(TextTokenKind.Text, text, plain, text.Length);
        }

        // Occurrences count whole, selectable tokens only, never components of another token.
        internal string FaceIdFor(string key) => faces.FirstOrDefault(face => face.key == key).id;

        public bool TryFind(string text, string value, int occurrence, out TextToken result)
        {
            result = default;
            if (occurrence < 0 || string.IsNullOrEmpty(value)) return false;
            string key = Key(value);
            var alias = FaceIdFor(key);
            foreach (var token in Scan(text))
            {
                if (token.Kind == TextTokenKind.Text ||
                    (Key(token.Text) != key && (alias == null || token.FaceId != alias))) continue;
                if (occurrence-- != 0) continue;
                result = token;
                return true;
            }
            return false;
        }

        // Unity Mono's StringInfo alone splits flags, skin tones and ZWJ sequences.
        private static int NextElement(string text, int start, out bool emoji)
        {
            int first = char.ConvertToUtf32(text, start);
            int end = start + StringInfo.GetNextTextElement(text, start).Length;
            emoji = IsEmoji(first) || ((first == '#' || first == '*' || first >= '0' && first <= '9')
                && text[end - 1] == '\u20E3');
            if (!emoji) return end;
            if (Regional(first) && end == start + 2 && end < text.Length && Regional(char.ConvertToUtf32(text, end)))
                return end + 2;
            while (end < text.Length)
            {
                int code = char.ConvertToUtf32(text, end);
                if (code == 0xFE0F) end++;
                else if (code is >= 0x1F3FB and <= 0x1F3FF || code is >= 0xE0020 and <= 0xE007F) end += 2;
                else if (code == 0x200D && end + 1 < text.Length && IsEmoji(char.ConvertToUtf32(text, end + 1)))
                    end += 1 + StringInfo.GetNextTextElement(text, end + 1).Length;
                else break;
            }
            return end;
        }

        private static bool Regional(int code) => code is >= 0x1F1E6 and <= 0x1F1FF;

        private static bool IsEmoji(int code)
        {
            int low = 0, high = EmojiRanges.Length / 2 - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (code < EmojiRanges[mid * 2]) high = mid - 1;
                else if (code > EmojiRanges[mid * 2 + 1]) low = mid + 1;
                else return true;
            }
            return false;
        }

        // Unicode 17.0 Emoji property (Node /\p{Emoji}/u), inclusive pairs.
        // ASCII digits, # and * require a keycap, so they are handled separately above.
        private static readonly int[] EmojiRanges =
        {
            0xA9, 0xA9, 0xAE, 0xAE, 0x203C, 0x203C, 0x2049, 0x2049, 0x2122, 0x2122,
            0x2139, 0x2139, 0x2194, 0x2199, 0x21A9, 0x21AA, 0x231A, 0x231B, 0x2328, 0x2328,
            0x23CF, 0x23CF, 0x23E9, 0x23F3, 0x23F8, 0x23FA, 0x24C2, 0x24C2, 0x25AA, 0x25AB,
            0x25B6, 0x25B6, 0x25C0, 0x25C0, 0x25FB, 0x25FE, 0x2600, 0x2604, 0x260E, 0x260E,
            0x2611, 0x2611, 0x2614, 0x2615, 0x2618, 0x2618, 0x261D, 0x261D, 0x2620, 0x2620,
            0x2622, 0x2623, 0x2626, 0x2626, 0x262A, 0x262A, 0x262E, 0x262F, 0x2638, 0x263A,
            0x2640, 0x2640, 0x2642, 0x2642, 0x2648, 0x2653, 0x265F, 0x2660, 0x2663, 0x2663,
            0x2665, 0x2666, 0x2668, 0x2668, 0x267B, 0x267B, 0x267E, 0x267F, 0x2692, 0x2697,
            0x2699, 0x2699, 0x269B, 0x269C, 0x26A0, 0x26A1, 0x26A7, 0x26A7, 0x26AA, 0x26AB,
            0x26B0, 0x26B1, 0x26BD, 0x26BE, 0x26C4, 0x26C5, 0x26C8, 0x26C8, 0x26CE, 0x26CF,
            0x26D1, 0x26D1, 0x26D3, 0x26D4, 0x26E9, 0x26EA, 0x26F0, 0x26F5, 0x26F7, 0x26FA,
            0x26FD, 0x26FD, 0x2702, 0x2702, 0x2705, 0x2705, 0x2708, 0x270D, 0x270F, 0x270F,
            0x2712, 0x2712, 0x2714, 0x2714, 0x2716, 0x2716, 0x271D, 0x271D, 0x2721, 0x2721,
            0x2728, 0x2728, 0x2733, 0x2734, 0x2744, 0x2744, 0x2747, 0x2747, 0x274C, 0x274C,
            0x274E, 0x274E, 0x2753, 0x2755, 0x2757, 0x2757, 0x2763, 0x2764, 0x2795, 0x2797,
            0x27A1, 0x27A1, 0x27B0, 0x27B0, 0x27BF, 0x27BF, 0x2934, 0x2935, 0x2B05, 0x2B07,
            0x2B1B, 0x2B1C, 0x2B50, 0x2B50, 0x2B55, 0x2B55, 0x3030, 0x3030, 0x303D, 0x303D,
            0x3297, 0x3297, 0x3299, 0x3299, 0x1F004, 0x1F004, 0x1F0CF, 0x1F0CF, 0x1F170, 0x1F171,
            0x1F17E, 0x1F17F, 0x1F18E, 0x1F18E, 0x1F191, 0x1F19A, 0x1F1E6, 0x1F1FF, 0x1F201, 0x1F202,
            0x1F21A, 0x1F21A, 0x1F22F, 0x1F22F, 0x1F232, 0x1F23A, 0x1F250, 0x1F251, 0x1F300, 0x1F321,
            0x1F324, 0x1F393, 0x1F396, 0x1F397, 0x1F399, 0x1F39B, 0x1F39E, 0x1F3F0, 0x1F3F3, 0x1F3F5,
            0x1F3F7, 0x1F4FD, 0x1F4FF, 0x1F53D, 0x1F549, 0x1F54E, 0x1F550, 0x1F567, 0x1F56F, 0x1F570,
            0x1F573, 0x1F57A, 0x1F587, 0x1F587, 0x1F58A, 0x1F58D, 0x1F590, 0x1F590, 0x1F595, 0x1F596,
            0x1F5A4, 0x1F5A5, 0x1F5A8, 0x1F5A8, 0x1F5B1, 0x1F5B2, 0x1F5BC, 0x1F5BC, 0x1F5C2, 0x1F5C4,
            0x1F5D1, 0x1F5D3, 0x1F5DC, 0x1F5DE, 0x1F5E1, 0x1F5E1, 0x1F5E3, 0x1F5E3, 0x1F5E8, 0x1F5E8,
            0x1F5EF, 0x1F5EF, 0x1F5F3, 0x1F5F3, 0x1F5FA, 0x1F64F, 0x1F680, 0x1F6C5, 0x1F6CB, 0x1F6D2,
            0x1F6D5, 0x1F6D8, 0x1F6DC, 0x1F6E5, 0x1F6E9, 0x1F6E9, 0x1F6EB, 0x1F6EC, 0x1F6F0, 0x1F6F0,
            0x1F6F3, 0x1F6FC, 0x1F7E0, 0x1F7EB, 0x1F7F0, 0x1F7F0, 0x1F90C, 0x1F93A, 0x1F93C, 0x1F945,
            0x1F947, 0x1F9FF, 0x1FA70, 0x1FA7C, 0x1FA80, 0x1FA8A, 0x1FA8E, 0x1FAC6, 0x1FAC8, 0x1FAC8,
            0x1FACD, 0x1FADC, 0x1FADF, 0x1FAEA, 0x1FAEF, 0x1FAF8,
        };
    }
}

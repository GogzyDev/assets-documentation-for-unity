using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace AssetsDocumentation
{
    /// <summary>What an <see cref="HtmlToken"/> is.</summary>
    internal enum HtmlTokenKind
    {
        Text,
        Open,
        Close,
        Comment,
    }

    /// <summary>One piece of an HTML fragment: a tag, a run of text or a comment, with its original text.</summary>
    internal sealed class HtmlToken
    {
        public HtmlTokenKind Kind { get; set; }

        /// <summary>The tag name in lower case; null for text and comments.</summary>
        public string Name { get; set; }

        public Dictionary<string, string> Attributes { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool SelfClosing { get; set; }

        /// <summary>The token exactly as written, shown when the tag isn't supported.</summary>
        public string Raw { get; set; }

        public string Attribute(string name) => Attributes.TryGetValue(name, out string value) ? value : null;
    }

    /// <summary>
    /// Splits the HTML that Markdig leaves in a document (an <c>HtmlInline</c> tag or an <c>HtmlBlock</c>) into tags,
    /// text and comments.
    /// </summary>
    /// <remarks>
    /// Documentation is written by hand, so the tokenizer forgives: anything that doesn't read as a complete tag (a
    /// lone <c>&lt;</c>, <c>&lt;3</c>, an unterminated tag or comment) stays text and shows as written. Attribute values
    /// may be double-quoted, single-quoted or unquoted, and their entities are decoded.
    /// </remarks>
    internal static class HtmlTokenizer
    {
        public static List<HtmlToken> Tokenize(string html)
        {
            var tokens = new List<HtmlToken>();
            var text = new StringBuilder();
            int i = 0;
            while (i < html.Length)
            {
                if (html[i] == '<' && TryReadTag(html, i, out HtmlToken token, out int end))
                {
                    FlushText();
                    tokens.Add(token);
                    i = end;
                    continue;
                }

                text.Append(html[i]);
                i++;
            }

            FlushText();
            return tokens;

            void FlushText()
            {
                if (text.Length > 0)
                {
                    tokens.Add(new HtmlToken { Kind = HtmlTokenKind.Text, Raw = text.ToString() });
                    text.Clear();
                }
            }
        }

        private static bool TryReadTag(string s, int start, out HtmlToken token, out int end)
        {
            token = null;
            end = start;
            if (string.CompareOrdinal(s, start, "<!--", 0, 4) == 0)
            {
                int close = s.IndexOf("-->", start + 4, StringComparison.Ordinal);
                if (close < 0)
                {
                    return false;
                }

                end = close + 3;
                token = new HtmlToken { Kind = HtmlTokenKind.Comment, Raw = s.Substring(start, end - start) };
                return true;
            }

            int i = start + 1;
            bool closing = i < s.Length && s[i] == '/';
            if (closing)
            {
                i++;
            }

            int nameStart = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-'))
            {
                i++;
            }

            if (i == nameStart || !char.IsLetter(s[nameStart]))
            {
                return false;
            }

            var result = new HtmlToken
            {
                Kind = closing ? HtmlTokenKind.Close : HtmlTokenKind.Open,
                Name = s.Substring(nameStart, i - nameStart).ToLowerInvariant(),
            };

            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                {
                    return false;
                }

                if (s[i] == '>')
                {
                    i++;
                    break;
                }

                if (s[i] == '/')
                {
                    i++;
                    if (i < s.Length && s[i] == '>')
                    {
                        result.SelfClosing = true;
                        i++;
                        break;
                    }

                    continue;
                }

                if (closing || !TryReadAttribute(s, ref i, result))
                {
                    return false;
                }
            }

            end = i;
            result.Raw = s.Substring(start, end - start);
            token = result;
            return true;
        }

        private static bool TryReadAttribute(string s, ref int i, HtmlToken token)
        {
            int nameStart = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '=' && s[i] != '>' && s[i] != '/')
            {
                i++;
            }

            string name = s.Substring(nameStart, i - nameStart);
            string value = string.Empty;
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '=')
            {
                i++;
                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                {
                    return false;
                }

                if (s[i] == '"' || s[i] == '\'')
                {
                    int valueEnd = s.IndexOf(s[i], i + 1);
                    if (valueEnd < 0)
                    {
                        return false;
                    }

                    value = s.Substring(i + 1, valueEnd - i - 1);
                    i = valueEnd + 1;
                }
                else
                {
                    int valueStart = i;
                    while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '>')
                    {
                        i++;
                    }

                    value = s.Substring(valueStart, i - valueStart);
                }
            }

            token.Attributes[name] = WebUtility.HtmlDecode(value);
            return true;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i]))
            {
                i++;
            }
        }
    }
}

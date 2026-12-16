using System.Collections.Generic;
using System.Text;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads and writes the text of a companion file: a short front matter, then the Markdown as the user wrote it.
    /// </summary>
    /// <remarks>
    /// The files are committed with the project, so they're plain Markdown that diffs, merges and reads well on a git
    /// host. The front matter is YAML-compatible <c>key: value</c> lines; a value is double-quoted only when plain
    /// YAML would read it differently. Line endings are always <c>\n</c>, so machines on different systems write the
    /// same bytes.
    /// </remarks>
    internal static class CompanionFormat
    {
        private const string k_Fence = "---";
        private const string k_NameKey = "name";

        public static string Write(DocumentationEntry entry)
        {
            var text = new StringBuilder();
            text.Append(k_Fence).Append('\n');
            text.Append(k_NameKey).Append(": ").Append(Quote(entry.Name)).Append('\n');
            foreach (KeyValuePair<string, string> field in entry.OtherFields)
            {
                text.Append(field.Key).Append(": ").Append(Quote(field.Value)).Append('\n');
            }

            text.Append(k_Fence).Append('\n');
            text.Append(NormalizeLineEndings(entry.Markdown));
            return text.ToString();
        }

        public static DocumentationEntry Read(DocumentId id, string text)
        {
            text = NormalizeLineEndings(text ?? string.Empty);
            var entry = new DocumentationEntry(id, string.Empty, text);
            if (!text.StartsWith(k_Fence + "\n"))
            {
                return entry;
            }

            int end = text.IndexOf("\n" + k_Fence + "\n", k_Fence.Length, System.StringComparison.Ordinal);
            if (end < 0)
            {
                return entry;
            }

            foreach (string line in text.Substring(k_Fence.Length + 1, end - k_Fence.Length).Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, colon).Trim();
                string value = Unquote(line.Substring(colon + 1).Trim());
                if (key == k_NameKey)
                {
                    entry.Name = value;
                }
                else
                {
                    entry.OtherFields.Add(new KeyValuePair<string, string>(key, value));
                }
            }

            entry.Markdown = text.Substring(end + k_Fence.Length + 2);
            return entry;
        }

        public static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        private static string Quote(string value)
        {
            value ??= string.Empty;
            bool plain = value.Length > 0
                && value.Trim() == value
                && "-?:,[]{}#&*!|>'\"%@`".IndexOf(value[0]) < 0
                && !value.Contains(": ")
                && !value.Contains("\n")
                && !value.Contains(" #")
                && !value.EndsWith(":");
            if (plain)
            {
                return value;
            }

            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
        }

        private static string Unquote(string value)
        {
            if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"')
            {
                return value;
            }

            var text = new StringBuilder();
            for (int i = 1; i < value.Length - 1; i++)
            {
                if (value[i] == '\\' && i + 1 < value.Length - 1)
                {
                    i++;
                    text.Append(value[i] == 'n' ? '\n' : value[i]);
                    continue;
                }

                text.Append(value[i]);
            }

            return text.ToString();
        }
    }
}

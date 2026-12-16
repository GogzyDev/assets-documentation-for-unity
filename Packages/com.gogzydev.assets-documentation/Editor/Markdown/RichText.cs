using System.Text.RegularExpressions;
using UnityEditor;

namespace AssetsDocumentation
{
    /// <summary>
    /// The rich text pieces rendered pages use. Text inside a label can't take USS classes, so the colours of links,
    /// inline code and marked text are picked here for the Editor's light or dark skin.
    /// </summary>
    internal static class RichText
    {
        public const string LINK_CLOSE = "</u></color></link>";
        public const string CODE_CLOSE = "</color>";

        private const string k_EscapedLessThan = "<noparse><</noparse>";

        private static readonly Regex s_Tag = new Regex("<[^>]*>", RegexOptions.Compiled);

        public static string CodeOpen => EditorGUIUtility.isProSkin ? "<color=#98C379>" : "<color=#2E7D32>";

        public static string MarkOpen => EditorGUIUtility.isProSkin ? "<mark=#FFE16440>" : "<mark=#FFD70070>";

        // Fixed colours, not EditorStyles.linkLabel: EditorStyles is null in batchmode, where exports render pages.
        public static string LinkOpen(string url) =>
            $"<link=\"{url?.Replace("\"", "%22")}\">{(EditorGUIUtility.isProSkin ? "<color=#81B4FF>" : "<color=#0645AD>")}<u>";

        /// <summary>Makes text show as written: a <c>&lt;</c> would otherwise start a rich text tag.</summary>
        public static string Escape(string text) => string.IsNullOrEmpty(text) ? text : text.Replace("<", k_EscapedLessThan);

        /// <summary>The text a reader sees: rich text tags removed, escaped characters restored.</summary>
        public static string Visible(string richText) =>
            s_Tag.Replace(richText.Replace(k_EscapedLessThan, "\u0001"), string.Empty).Replace('\u0001', '<');

        /// <summary>True when rich text shows nothing but whitespace, so it needs no label.</summary>
        public static bool IsBlank(string richText) => string.IsNullOrWhiteSpace(Visible(richText));
    }
}

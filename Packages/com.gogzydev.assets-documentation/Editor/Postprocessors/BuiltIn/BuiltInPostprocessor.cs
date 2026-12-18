using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// What the package's own postprocessors share: an editable heading, and writing Markdown that survives table
    /// cells and odd names, so each postprocessor only decides what to show.
    /// </summary>
    /// <remarks>
    /// The built-in postprocessors are public so code can add them, for example from a
    /// <see cref="DocumentationEvents.Documented"/> handler with <see cref="Documentation.AddPostprocessor(DocumentId, DocumentationPostprocessor)"/>.
    /// A new one has the default settings, which the Generated Sections panel changes. Only this package derives from
    /// this class; write your own postprocessors on <see cref="DocumentationPostprocessor"/>.
    /// </remarks>
    [Serializable]
    public abstract class BuiltInPostprocessor : DocumentationPostprocessor
    {
        [Tooltip("The section's heading. Leave it empty for none.")]
        [SerializeField] private string m_Heading;

        private protected BuiltInPostprocessor(string heading) => m_Heading = heading;

        public sealed override string Generate(PostprocessContext context)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(m_Heading))
            {
                text.Append("## ").Append(Escape(m_Heading.Trim())).Append("\n\n");
            }

            Write(context, text);
            return text.ToString();
        }

        /// <summary>The small icon Unity shows for assets of <paramref name="type"/>.</summary>
        private protected static Texture TypeIcon(Type type) => AssetPreview.GetMiniTypeThumbnail(type);

        /// <summary>One of the editor's own icons, by name.</summary>
        private protected static Texture NamedIcon(string name) => EditorGUIUtility.IconContent(name).image;

        /// <summary>Appends the section's Markdown after its heading.</summary>
        private protected abstract void Write(PostprocessContext context, StringBuilder text);

        /// <summary>Text that Markdown shows as written, on one line: safe in a paragraph, a list item or a table cell.</summary>
        private protected static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var escaped = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c == '\r')
                {
                    continue;
                }

                if (c == '\n')
                {
                    escaped.Append("<br>");
                    continue;
                }

                if ("\\`*_[]<>|#~".IndexOf(c) >= 0)
                {
                    escaped.Append('\\');
                }

                escaped.Append(c);
            }

            return escaped.ToString();
        }

        /// <summary>A table: a header row, then each row; cells are Markdown already escaped for a table.</summary>
        private protected static void AppendTable(StringBuilder text, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows)
        {
            text.Append("| ").Append(string.Join(" | ", header)).Append(" |\n|");
            for (int i = 0; i < header.Count; i++)
            {
                text.Append(" --- |");
            }

            text.Append('\n');
            foreach (IReadOnlyList<string> row in rows)
            {
                text.Append("| ").Append(string.Join(" | ", row)).Append(" |\n");
            }

            text.Append('\n');
        }

        /// <summary>A bold label and its value, as one line of a short list of facts.</summary>
        private protected static void AppendFact(StringBuilder text, string label, string value) =>
            text.Append("- **").Append(label).Append(":** ").Append(value).Append('\n');

        /// <summary>A number as written in code, whatever the system's language: a dot for decimals, no grouping.</summary>
        private protected static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private protected static string YesNo(bool value) => value ? "yes" : "no";

        /// <summary>A colour as a swatch and its hex code.</summary>
        private protected static string Swatch(Color color)
        {
            // An HDR colour is shown as its normalised colour and its intensity, as the colour picker does.
            float intensity = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (intensity > 1f)
            {
                Color normalised = new Color(color.r / intensity, color.g / intensity, color.b / intensity, color.a);
                return Swatch(normalised) + $" × {Number(intensity)}";
            }

            string hex = ColorUtility.ToHtmlStringRGBA(color);
            return $"<span style=\"color: #{hex.Substring(0, 6)}\">■</span> `#{hex}`";
        }

        /// <summary>
        /// The root of the prefab asset a prefab instance root was made from. Following each object to its source until
        /// a root is reached skips the prefabs it's nested in: an instance in a scene, or nested in another prefab,
        /// resolves to its own prefab, not the outer one.
        /// </summary>
        private protected static GameObject PrefabOf(GameObject instanceRoot)
        {
            for (GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instanceRoot); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source))
            {
                if (source.transform.parent == null)
                {
                    return source;
                }
            }

            return null;
        }
    }
}

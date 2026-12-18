using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Indexes the documented objects of a scene, prefab or model: each linked, with the first line of its
    /// documentation, so a scene's page leads to everything documented in it. Reads documentation only.
    /// </summary>
    [Serializable]
    public sealed class DocumentedObjectsPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("Show the first line of each object's documentation.")]
        [SerializeField] private bool m_FirstLine = true;

        public DocumentedObjectsPostprocessor()
            : base("Documented Objects")
        {
        }

        public override string DisplayName => "Documented Objects";

        public override string Description => "an index of the documented objects in it";

        public override Texture Icon => TypeIcon(typeof(TextAsset));

        public override bool AppliesTo(Object target) =>
            EditorUtility.IsPersistent(target) && AssetDatabase.IsMainAsset(target) && (target is SceneAsset || target is GameObject);

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            context.DependsOnDocumentation(context.Target);
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(context.Target));
            List<DocumentationEntry> entries = DocumentationStore.GetDocumentedIds(guid)
                .Where(id => !id.IsAsset)
                .Select(DocumentationStore.Read)
                .Where(entry => entry != null)
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (entries.Count == 0)
            {
                text.Append("*No object in it is documented yet.*\n");
                return;
            }

            foreach (DocumentationEntry entry in entries)
            {
                text.Append("- ").Append(LinkAuthoring.Markdown(entry.Name, Link.ForDocument(entry.Id)));
                string summary = m_FirstLine ? Summary(entry.Markdown) : string.Empty;
                if (summary.Length > 0)
                {
                    text.Append(": ").Append(summary);
                }

                text.Append('\n');
            }
        }

        // The first paragraph of text, on one line: it's inline Markdown, so links and emphasis keep working. Headings,
        // tables, code, HTML and the Markdown that starts a block are skipped or removed.
        internal static string Summary(string markdown)
        {
            var paragraph = new List<string>();
            bool code = false;
            foreach (string raw in markdown.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal))
                {
                    code = !code;
                    continue;
                }

                bool skipped = code || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("|", StringComparison.Ordinal) || line.StartsWith("<", StringComparison.Ordinal) || line == "---";
                if (line.Length == 0 || skipped)
                {
                    if (paragraph.Count > 0)
                    {
                        break;
                    }

                    continue;
                }

                paragraph.Add(line.TrimStart('>', ' ').TrimStart('-', '*', '+').TrimStart());
            }

            return string.Join(" ", paragraph);
        }
    }
}

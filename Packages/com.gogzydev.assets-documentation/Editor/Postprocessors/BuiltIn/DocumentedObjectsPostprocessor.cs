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
    internal sealed class DocumentedObjectsPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("Show the first line of each object's documentation.")]
        [SerializeField] private bool m_FirstLine = true;

        public DocumentedObjectsPostprocessor()
            : base("Documented Objects")
        {
        }

        public override string DisplayName => "Documented Objects";

        public override string Description => "an index of the documented objects in it";

        public override bool AppliesTo(Object target) =>
            EditorUtility.IsPersistent(target) && AssetDatabase.IsMainAsset(target) && (target is SceneAsset || target is GameObject);

        protected override void Write(PostprocessContext context, StringBuilder text)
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
                    text.Append(": ").Append(Escape(summary));
                }

                text.Append('\n');
            }
        }

        // The first line with text, without the Markdown that would start a block (a heading, a quote, a list item).
        internal static string Summary(string markdown)
        {
            string line = markdown.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && l != "---") ?? string.Empty;
            return line.TrimStart('#', '>', '-', '*', '+', ' ');
        }
    }
}

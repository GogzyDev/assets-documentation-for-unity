using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Lists what a folder holds, grouped by kind, linking what's documented: a folder's page becomes a map of that
    /// part of the project. Reads the asset database only; nothing in the folder is loaded.
    /// </summary>
    [Serializable]
    public sealed class FolderContentsPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("Include what's in its subfolders too.")]
        [SerializeField] private bool m_Nested;

        [Tooltip("Group the items by kind: scenes, prefabs, scripts and so on.")]
        [SerializeField] private bool m_GroupByKind = true;

        [Tooltip("List only these kinds, as named in the groups (Scenes, Prefabs, ...). Leave it empty to list everything.")]
        [SerializeField] private List<string> m_Kinds = new List<string>();

        public FolderContentsPostprocessor()
            : base("Contents")
        {
        }

        public override string DisplayName => "Folder Contents";

        public override string Description => "what's in the folder, linked when documented";

        public override Texture Icon => NamedIcon("Folder Icon");

        public override bool AppliesTo(Object target) => AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(target));

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            string folder = AssetDatabase.GetAssetPath(context.Target);
            context.DependsOnFolder(folder, m_Nested);
            var items = new List<(string Kind, string Path, string Guid)>();
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { folder }).Distinct())
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!m_Nested && Path.GetDirectoryName(path)?.Replace('\\', '/') != folder)
                {
                    continue;
                }

                string kind = KindOf(path);
                if (m_Kinds.Count == 0 || m_Kinds.Any(k => string.Equals(k.Trim(), kind, StringComparison.OrdinalIgnoreCase)))
                {
                    items.Add((kind, path, guid));
                }
            }

            if (items.Count == 0)
            {
                text.Append("*Nothing to list.*\n");
                return;
            }

            IEnumerable<IGrouping<string, (string Kind, string Path, string Guid)>> groups = m_GroupByKind
                ? items.GroupBy(item => item.Kind).OrderBy(g => g.Key == "Folders" ? string.Empty : g.Key)
                : items.GroupBy(_ => string.Empty);
            foreach (IGrouping<string, (string Kind, string Path, string Guid)> group in groups)
            {
                if (group.Key.Length > 0)
                {
                    text.Append("**").Append(group.Key).Append(":**\n\n");
                }

                foreach ((string _, string path, string guid) in group.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase))
                {
                    string name = m_Nested ? path.Substring(folder.Length + 1) : Path.GetFileName(path);
                    context.DependsOnDocumentation(guid);
                    DocumentId id = DocumentId.ForAsset(guid);
                    text.Append("- ").Append(DocumentationStore.Exists(id) ? LinkAuthoring.Markdown(name, Link.ForDocument(id)) : Escape(name)).Append('\n');
                }

                text.Append('\n');
            }
        }

        private static string KindOf(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return "Folders";
            }

            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            if (type == null)
            {
                return "Other";
            }

            if (type == typeof(GameObject))
            {
                return AssetImporter.GetAtPath(path) is ModelImporter ? "Models" : "Prefabs";
            }

            if (type == typeof(SceneAsset))
            {
                return "Scenes";
            }

            if (type == typeof(MonoScript))
            {
                return "Scripts";
            }

            if (typeof(Texture).IsAssignableFrom(type))
            {
                return "Textures";
            }

            if (typeof(ScriptableObject).IsAssignableFrom(type) && type.Namespace?.StartsWith("Unity", StringComparison.Ordinal) != true)
            {
                return "Data";
            }

            return ObjectNames.NicifyVariableName(type.Name) + "s";
        }
    }
}

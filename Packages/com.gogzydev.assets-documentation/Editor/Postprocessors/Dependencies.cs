using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>What a generated section can depend on. Stored in the cache by name: renaming one stales old sections.</summary>
    internal enum DependencyKind
    {
        /// <summary>An asset's content and import settings. Key: its GUID.</summary>
        Asset,

        /// <summary>An asset's path, which holds its name. Key: its GUID.</summary>
        AssetPath,

        /// <summary>A project type still existing under its name. Key: its full name, as in links.</summary>
        TypeName,

        /// <summary>Which objects of an asset are documented, their names and first lines. Key: the asset's GUID.</summary>
        Documentation,

        /// <summary>The names of a folder's items. Key: the folder's GUID, then "/" and "r" when nested items count too.</summary>
        Folder,

        /// <summary>A file outside the asset database, such as a project settings file. Key: its project path.</summary>
        File,

        /// <summary>Every asset of a type: which there are, and their content. Key: the type's name, as in a search.</summary>
        AssetsOfType,
    }

    /// <summary>
    /// Computes the current fingerprint of each kind of dependency, from what's on disk or already known to Unity:
    /// nothing is loaded or imported to check a dependency.
    /// </summary>
    internal static class Dependencies
    {
        /// <summary>The fingerprint of a dependency now; empty when what it names no longer exists.</summary>
        public static string Current(DependencyKind kind, string key)
        {
            switch (kind)
            {
                case DependencyKind.Asset:
                    return AssetDatabase.GetAssetDependencyHash(new GUID(key)).ToString();
                case DependencyKind.AssetPath:
                    string path = AssetDatabase.GUIDToAssetPath(key);
                    return AssetDatabase.AssetPathExists(path) ? path : string.Empty;
                case DependencyKind.TypeName:
                    return ProjectTypes.Find(key) != null ? key : string.Empty;
                case DependencyKind.Documentation:
                    return Hash(DocumentationStore.GetDocumentedIds(key).OrderBy(id => id.Key).Select(DocumentationLine));
                case DependencyKind.Folder:
                    return FolderHash(key);
                case DependencyKind.File:
                    return System.IO.File.Exists(key) ? Hash128.Compute(System.IO.File.ReadAllBytes(key)).ToString() : string.Empty;
                case DependencyKind.AssetsOfType:
                    return Hash(AssetDatabase.FindAssets("t:" + key).OrderBy(guid => guid, StringComparer.Ordinal)
                        .Select(guid => guid + AssetDatabase.GetAssetDependencyHash(new GUID(guid))));
                default:
                    return string.Empty;
            }
        }

        private static string DocumentationLine(DocumentId id)
        {
            DocumentationEntry entry = DocumentationStore.Read(id);
            string first = entry?.Markdown.Split('\n').FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty;
            return $"{id.Key}\t{entry?.Name}\t{first}";
        }

        // Item names only: an item's content has its own dependency when it matters.
        private static string FolderHash(string key)
        {
            bool nested = key.EndsWith("/r", StringComparison.Ordinal);
            string folder = AssetDatabase.GUIDToAssetPath(nested ? key.Substring(0, key.Length - 2) : key);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return string.Empty;
            }

            // Unity skips hidden items and those ending in "~"; so does this.
            return Hash(Directory.EnumerateFileSystemEntries(folder, "*", nested ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Select(item => item.Replace('\\', '/').Substring(folder.Length + 1))
                .Where(item => !item.EndsWith(".meta", StringComparison.Ordinal) && !item.Split('/').Any(part => part.StartsWith(".") || part.EndsWith("~")))
                .OrderBy(item => item, StringComparer.Ordinal));
        }

        private static string Hash(System.Collections.Generic.IEnumerable<string> lines)
        {
            var text = new StringBuilder();
            foreach (string line in lines)
            {
                text.Append(line).Append('\n');
            }

            return Hash128.Compute(text.ToString()).ToString();
        }
    }
}

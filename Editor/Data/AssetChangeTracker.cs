using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// Keeps documentation in step with assets: deletes it with its asset, and updates the names it stores when an
    /// asset is renamed or an object inside a prefab or model is.
    /// </summary>
    /// <remarks>
    /// Documentation of an object removed from an asset is left alone here: an asset that failed to import, or a prefab
    /// whose nested prefab is missing, would look the same. <see cref="DocumentationStore.FindOrphans"/> finds those on
    /// request.
    /// </remarks>
    internal sealed class AssetChangeTracker : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in deletedAssets)
            {
                // Another asset may already have taken the path; its GUID isn't the deleted one's.
                if (AssetDatabase.AssetPathExists(path))
                {
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!string.IsNullOrEmpty(guid))
                {
                    DocumentationStore.DeleteAsset(guid);
                }
            }

            foreach (string path in movedAssets)
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                DocumentationStore.UpdateName(DocumentId.ForAsset(guid), DocumentationStore.AssetNameOf(path));
            }

            foreach (string path in importedAssets)
            {
                UpdateObjectNames(path);
            }

            // An imported, deleted or moved asset or script may be what a generated section read.
            if (importedAssets.Length > 0 || deletedAssets.Length > 0 || movedAssets.Length > 0)
            {
                GeneratedSections.Invalidate();
            }
        }

        // Names of objects inside an imported prefab, model or other asset with sub-objects. Scenes aren't imported
        // when they're saved in the editor; SceneChangeTracker follows them.
        private static void UpdateObjectNames(string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset))
            {
                return;
            }

            List<DocumentId> documented = DocumentationStore.GetDocumentedIds(guid).Where(id => !id.IsAsset).ToList();
            if (documented.Count == 0)
            {
                return;
            }

            var names = new Dictionary<ulong, string>();
            foreach (Object target in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (target != null && target is not Component && DocumentId.TryGet(target, out DocumentId id, out _))
                {
                    names[id.FileId] = target.name;
                }
            }

            foreach (DocumentId id in documented)
            {
                if (names.TryGetValue(id.FileId, out string name))
                {
                    DocumentationStore.UpdateName(id, name);
                }
            }
        }
    }
}

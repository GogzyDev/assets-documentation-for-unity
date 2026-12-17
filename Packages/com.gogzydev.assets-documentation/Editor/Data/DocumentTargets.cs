using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AssetsDocumentation
{
    /// <summary>
    /// Finds the object a document belongs to, so the editor can select it or open it. The reverse of
    /// <see cref="DocumentId.TryGet"/>: ids are matched by computing the id of candidate objects, which also works for
    /// objects inside nested prefabs and prefab instances, where no single <c>GlobalObjectId</c> resolves.
    /// </summary>
    internal static class DocumentTargets
    {
        /// <summary>The project path of the asset a document belongs to, or null when the asset no longer exists.</summary>
        public static string AssetPathOf(DocumentId id)
        {
            string path = AssetDatabase.GUIDToAssetPath(id.AssetGuid);
            return !string.IsNullOrEmpty(path) && AssetDatabase.AssetPathExists(path) ? path : null;
        }

        /// <summary>
        /// The object of <paramref name="id"/> as it is now: the asset itself, an object inside a prefab or model, or an
        /// object in a scene that's open. Null when the object isn't loaded (its scene is closed) or no longer exists.
        /// </summary>
        public static Object Find(DocumentId id)
        {
            string path = AssetPathOf(id);
            if (path == null)
            {
                return null;
            }

            if (id.IsAsset)
            {
                return AssetDatabase.LoadMainAssetAtPath(path);
            }

            if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                return scene.isLoaded
                    ? scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).FirstOrDefault(Matches)
                    : null;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == path)
            {
                GameObject inStage = stage.prefabContentsRoot.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).FirstOrDefault(Matches);
                if (inStage != null)
                {
                    return inStage;
                }
            }

            return AssetDatabase.LoadAllAssetsAtPath(path).Where(o => o != null && o is not Component).FirstOrDefault(Matches);

            bool Matches(Object candidate) => DocumentId.TryGet(candidate, out DocumentId candidateId, out _) && candidateId.Equals(id);
        }

        /// <summary>
        /// Shows the object of <paramref name="id"/>: selects it, opening its scene first when the user agrees to, or
        /// pings its asset when the object can't be shown.
        /// </summary>
        public static void Reveal(DocumentId id)
        {
            string path = AssetPathOf(id);
            if (path == null)
            {
                EditorUtility.DisplayDialog("Assets Documentation", "The asset of this documentation no longer exists. Remove orphaned documentation to clean it up.", "OK");
                return;
            }

            Object target = Find(id);
            bool isScene = AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset);
            if (target == null && isScene && EditorUtility.DisplayDialog("Assets Documentation", $"Open {path} to select this object?", "Open Scene", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                target = Find(id);
            }

            if (target == null)
            {
                Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                EditorGUIUtility.PingObject(asset);
                return;
            }

            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }
    }
}

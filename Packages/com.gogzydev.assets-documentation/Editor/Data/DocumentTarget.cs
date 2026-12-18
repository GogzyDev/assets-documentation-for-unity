using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads the text a person or script types to name documented objects on a command line, where neither an object
    /// reference nor a GUID is at hand: an asset path, an asset path with a hierarchy path after <c>#</c>, or an
    /// <c>asset:</c> link.
    /// </summary>
    /// <remarks>
    /// The hierarchy path is below the prefab's root (<c>Assets/Crate.prefab#Lid</c>), or from a root GameObject of
    /// the scene (<c>Assets/Level.unity#Door/Hinge</c>). A closed scene is opened as a preview to find the object.
    /// </remarks>
    internal static class DocumentTarget
    {
        public static bool TryResolve(string text, out DocumentId id, out string problem)
        {
            id = default;
            problem = null;
            text = text?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                problem = "No target given. Give an asset path, an asset path with #Hierarchy/Path, or an asset: link.";
                return false;
            }

            if (text.StartsWith("asset:", StringComparison.Ordinal))
            {
                if (!DocumentId.TryParse(text, out id))
                {
                    problem = $"{text} isn't a valid link; it has the form asset:<guid> or asset:<guid>/<fileId>.";
                    return false;
                }

                return true;
            }

            int hash = text.IndexOf('#');
            string path = (hash < 0 ? text : text.Substring(0, hash)).Replace('\\', '/').TrimEnd('/');
            string hierarchy = hash < 0 ? null : text.Substring(hash + 1).Trim('/');
            string guid = AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets);
            if (string.IsNullOrEmpty(guid))
            {
                problem = $"There's no asset at {path}. Give a path relative to the project folder, such as Assets/Crate.prefab.";
                return false;
            }

            if (string.IsNullOrEmpty(hierarchy))
            {
                id = DocumentId.ForAsset(guid);
                return true;
            }

            // A flag, not the object: closing a preview scene destroys what was found in it.
            bool resolved = false;
            string[] names = hierarchy.Split('/');
            if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset))
            {
                Scene open = SceneManager.GetSceneByPath(path);
                Scene scene = open.isLoaded ? open : EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    GameObject found = Find(scene.GetRootGameObjects(), names, path, hierarchy, out problem);
                    resolved = found != null && DocumentId.TryGet(found, out id, out problem);
                }
                finally
                {
                    if (!open.isLoaded)
                    {
                        EditorSceneManager.ClosePreviewScene(scene);
                    }
                }
            }
            else if (AssetDatabase.LoadMainAssetAtPath(path) is GameObject root)
            {
                GameObject found = Find(root.transform.Cast<Transform>().Select(t => t.gameObject), names, path, hierarchy, out problem);
                resolved = found != null && DocumentId.TryGet(found, out id, out problem);
            }
            else
            {
                problem = $"{path} isn't a prefab, model or scene, so it has no hierarchy; leave out #{hierarchy}.";
            }

            return resolved;
        }

        // Walks the names down from the given objects; a path that matches several objects is refused rather than guessed.
        private static GameObject Find(IEnumerable<GameObject> level, string[] names, string path, string hierarchy, out string problem)
        {
            problem = null;
            List<GameObject> matches = level.ToList();
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                matches = matches.Where(o => o.name == name).ToList();
                if (matches.Count != 1)
                {
                    break;
                }

                if (i == names.Length - 1)
                {
                    return matches[0];
                }

                matches = matches[0].transform.Cast<Transform>().Select(t => t.gameObject).ToList();
            }

            problem = matches.Count > 1
                ? $"Several objects in {path} have the path {hierarchy}. Rename one, or use its asset: link."
                : $"Nothing in {path} has the path {hierarchy}. Write the names from the {(path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ? "scene's root GameObject" : "prefab root's children")} down, separated by /.";
            return null;
        }
    }
}

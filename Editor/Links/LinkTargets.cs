using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Resolves links in the editor: whether a link's target still exists, so a broken link shows as broken, and what
    /// clicking it does — select an asset or object (opening its scene when needed), open a type's or member's page or
    /// script, or open a file.
    /// </summary>
    internal static class LinkTargets
    {
        // The objects stored in an asset, by path, valid while the asset's dependency hash is unchanged: checking a
        // closed scene loads it into a preview scene, which is too slow to repeat on every render.
        private static readonly Dictionary<string, (Hash128 Hash, HashSet<ulong> FileIds)> s_FileIds = new Dictionary<string, (Hash128, HashSet<ulong>)>();

        /// <summary>Whether the target of <paramref name="link"/> exists; if not, <paramref name="problem"/> says why.</summary>
        public static bool Exists(Link link, out string problem)
        {
            problem = null;
            switch (link.Kind)
            {
                case LinkKind.Asset:
                    if (!link.TryGetDocument(out DocumentId id) || DocumentTargets.AssetPathOf(id) is not { } path)
                    {
                        problem = "its asset no longer exists";
                        return false;
                    }

                    if (id.IsAsset || ContainsObject(path, id))
                    {
                        return true;
                    }

                    problem = $"the object no longer exists in {path}";
                    return false;
                case LinkKind.Type:
                    problem = ProjectTypes.Find(link.Target) == null ? "no type of that name is in the project" : null;
                    return problem == null;
                case LinkKind.Member:
                    MemberInfo member = ProjectTypes.FindMember(link.Target, out Type type);
                    problem = type == null ? "no type of that name is in the project" : member == null ? $"{type.Name} has no member of that name" : null;
                    return problem == null;
                case LinkKind.File:
                    problem = File.Exists(link.Target) || Directory.Exists(link.Target) ? null : "the file doesn't exist";
                    return problem == null;
                default:
                    return false;
            }
        }

        /// <summary>The object of an asset link, or null when it isn't loaded or doesn't exist.</summary>
        public static Object Find(Link link) => link.TryGetDocument(out DocumentId id) ? DocumentTargets.Find(id) : null;

        /// <summary>Does what clicking <paramref name="link"/> should: shows its target, or says why it can't.</summary>
        public static void Open(Link link)
        {
            if (!Exists(link, out string problem))
            {
                Notify($"This link is broken: {problem}.");
                return;
            }

            switch (link.Kind)
            {
                case LinkKind.Asset:
                    link.TryGetDocument(out DocumentId id);
                    DocumentTargets.Reveal(id);
                    break;
                case LinkKind.Type:
                    OpenCode(link.Target, ProjectTypes.Find(link.Target), null);
                    break;
                case LinkKind.Member:
                    MemberInfo member = ProjectTypes.FindMember(link.Target, out Type type);
                    OpenCode(link.Target, type, member);
                    break;
                case LinkKind.File:
                    if (link.Target.StartsWith("Assets/", StringComparison.Ordinal) || link.Target.StartsWith("Packages/", StringComparison.Ordinal))
                    {
                        AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(link.Target));
                    }
                    else
                    {
                        EditorUtility.OpenWithDefaultApp(Path.GetFullPath(link.Target));
                    }

                    break;
            }
        }

        // The API page when a documentation site has one (with Easy DocFX), otherwise the script.
        private static void OpenCode(string target, Type type, MemberInfo member)
        {
            if (OptionalIntegrations.OpenCodePage?.Invoke(Exporter.DocfxUid(target, type, member), type, member) != true)
            {
                OpenScript(type, member);
            }
        }

        private static void OpenScript(Type type, MemberInfo member)
        {
            MonoScript script = ProjectTypes.ScriptOf(type, out int line);
            if (script == null)
            {
                Notify($"No script declaring {type.Name} was found in the project.");
                return;
            }

            if (member != null)
            {
                int memberLine = ProjectTypes.LineOf(script, member);
                line = memberLine > 0 ? memberLine : line;
            }

            AssetDatabase.OpenAsset(script, line);
        }

        private static bool ContainsObject(string path, DocumentId id)
        {
            // An open scene can hold objects added since it was saved.
            if (SceneManager.GetSceneByPath(path).isLoaded && DocumentTargets.Find(id) != null)
            {
                return true;
            }

            Hash128 hash = AssetDatabase.GetAssetDependencyHash(path);
            if (!s_FileIds.TryGetValue(path, out (Hash128 Hash, HashSet<ulong> FileIds) cached) || cached.Hash != hash)
            {
                cached = (hash, DocumentationStore.FileIdsIn(path));
                s_FileIds[path] = cached;
            }

            return cached.FileIds.Contains(id.FileId);
        }

        private static void Notify(string message)
        {
            EditorWindow window = EditorWindow.focusedWindow ?? EditorWindow.mouseOverWindow;
            if (window != null)
            {
                window.ShowNotification(new GUIContent(message), 3);
            }
            else
            {
                Debug.LogWarning("[Assets Documentation] " + message);
            }
        }
    }
}

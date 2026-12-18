using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// What a <see cref="DocumentationPostprocessor"/> works with: its target, a way to declare what else it reads so
    /// its output goes out of date when that changes, and links that open in the editor and in exported pages.
    /// </summary>
    public sealed class PostprocessContext
    {
        private static readonly Dictionary<Type, string> s_ScriptGuids = new Dictionary<Type, string>();

        private readonly HashSet<(DependencyKind Kind, string Key)> m_Dependencies = new HashSet<(DependencyKind, string)>();

        internal PostprocessContext(Object target, string assetGuid, DocumentationPostprocessor postprocessor)
        {
            Target = target;
            m_Dependencies.Add((DependencyKind.Asset, assetGuid));
            DependsOnType(postprocessor.GetType());
            if (target is GameObject gameObject)
            {
                DependsOnPrefabsOf(gameObject);
            }
        }

        /// <summary>The object being documented: an asset, or a GameObject in a prefab or a scene.</summary>
        public Object Target { get; }

        internal IReadOnlyCollection<(DependencyKind Kind, string Key)> Dependencies => m_Dependencies;

        /// <summary>
        /// Declares that the output reads <paramref name="asset"/>: an asset, or an object stored in one, such as a
        /// GameObject in a scene, which stands for its whole scene.
        /// </summary>
        public void DependsOnAsset(Object asset)
        {
            string guid = GuidOf(asset);
            if (guid != null)
            {
                m_Dependencies.Add((DependencyKind.Asset, guid));
            }
        }

        /// <summary>Declares that the output reads the asset with <paramref name="guid"/>.</summary>
        public void DependsOnAsset(GUID guid)
        {
            if (!guid.Empty())
            {
                m_Dependencies.Add((DependencyKind.Asset, guid.ToString()));
            }
        }

        /// <summary>
        /// Declares that the output shows <paramref name="asset"/>'s name or path, but not its content: it goes out of
        /// date when the asset is renamed, moved or deleted. <see cref="Link(Object, string)"/> declares this itself.
        /// </summary>
        public void DependsOnAssetPath(Object asset)
        {
            string guid = GuidOf(asset);
            if (guid != null)
            {
                m_Dependencies.Add((DependencyKind.AssetPath, guid));
            }
        }

        /// <summary>
        /// Declares that the output shows which objects of <paramref name="asset"/> are documented, with their names
        /// and the first line of their documentation. An object stored in an asset stands for that asset.
        /// </summary>
        public void DependsOnDocumentation(Object asset)
        {
            string guid = GuidOf(asset);
            if (guid != null)
            {
                m_Dependencies.Add((DependencyKind.Documentation, guid));
            }
        }

        /// <summary>
        /// Declares that the output lists the items of the folder at <paramref name="folderPath"/>, by name; with
        /// <paramref name="nested"/>, the items of its subfolders too. Their content isn't included.
        /// </summary>
        public void DependsOnFolder(string folderPath, bool nested = false)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                m_Dependencies.Add((DependencyKind.Folder, AssetDatabase.AssetPathToGUID(folderPath) + (nested ? "/r" : string.Empty)));
            }
        }

        /// <summary>
        /// Declares that the output reads a project settings file, such as <c>TagManager</c> for tag and layer names:
        /// <c>ProjectSettings/&lt;name&gt;.asset</c>.
        /// </summary>
        public void DependsOnProjectSettings(string name) => DependsOnFile($"ProjectSettings/{name}.asset");

        /// <summary>
        /// Declares that the output reads every asset of <paramref name="type"/>, such as every SpriteAtlas to find the
        /// one holding a sprite: it goes out of date when one is added, removed or changed.
        /// </summary>
        public void DependsOnAssetsOfType(Type type)
        {
            if (type != null)
            {
                m_Dependencies.Add((DependencyKind.AssetsOfType, type.Name));
            }
        }

        /// <summary>
        /// Declares that the output reads <paramref name="root"/> and the objects under it: adds the prefab of every
        /// prefab instance among them, whose changes don't change the scene or prefab holding the instance.
        /// </summary>
        public void DependsOnPrefabsIn(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.gameObject == root || PrefabUtility.IsAnyPrefabInstanceRoot(transform.gameObject))
                {
                    DependsOnPrefabsOf(transform.gameObject);
                }
            }
        }

        /// <summary>As <see cref="DependsOnDocumentation"/>, by the asset's GUID, for assets that aren't loaded.</summary>
        internal void DependsOnDocumentation(string assetGuid) => m_Dependencies.Add((DependencyKind.Documentation, assetGuid));

        /// <summary>Declares that the output reads a file outside the asset database, by its path in the project.</summary>
        internal void DependsOnFile(string projectPath) => m_Dependencies.Add((DependencyKind.File, projectPath.Replace('\\', '/')));

        // A prefab instance takes its content from its prefab (and a variant's from its base), whose changes don't
        // change the asset holding the instance.
        private void DependsOnPrefabsOf(GameObject gameObject)
        {
            Object source = gameObject;
            while ((source = PrefabUtility.GetCorrespondingObjectFromSource(source)) != null)
            {
                DependsOnAsset(source);
            }
        }

        /// <summary>
        /// Declares that the output reads <paramref name="type"/>'s code, such as its fields or attributes: the script
        /// declaring it, or the DLL holding it. Unity's own types change only with Unity, and add nothing.
        /// </summary>
        public void DependsOnType(Type type)
        {
            if (type == null)
            {
                return;
            }

            if (!s_ScriptGuids.TryGetValue(type, out string guid))
            {
                MonoScript script = ProjectTypes.ScriptOf(type, out _);
                string path = script != null ? AssetDatabase.GetAssetPath(script) : DllPathOf(type);
                guid = string.IsNullOrEmpty(path) ? null : AssetDatabase.AssetPathToGUID(path);
                s_ScriptGuids[type] = guid;
            }

            if (!string.IsNullOrEmpty(guid))
            {
                m_Dependencies.Add((DependencyKind.Asset, guid));
            }
        }

        /// <summary>
        /// A Markdown link to <paramref name="target"/>, as <see cref="Documentation.Link(Object, string)"/> makes it, and
        /// declares what its text depends on: the asset's path for an asset, the asset holding it for an object.
        /// </summary>
        public string Link(Object target, string text = null)
        {
            Object linked = target is Component component ? component.gameObject : target;
            if (linked != null && AssetsDocumentation.Link.ForObject(linked, out _) is { } link && link.TryGetDocument(out DocumentId id))
            {
                m_Dependencies.Add(id.IsAsset ? (DependencyKind.AssetPath, id.AssetGuid) : (DependencyKind.Asset, id.AssetGuid));
            }

            return Documentation.Link(target, text);
        }

        /// <summary>
        /// A Markdown link to <paramref name="type"/>, as <see cref="Documentation.Link(Type, string)"/> makes it, and
        /// declares the type's name, so the section goes out of date when the type is renamed.
        /// </summary>
        public string Link(Type type, string text = null)
        {
            if (type != null && Documentation.IsProjectType(type))
            {
                m_Dependencies.Add((DependencyKind.TypeName, AssetsDocumentation.Link.NameOf(type)));
            }

            return Documentation.Link(type, text);
        }

        /// <summary>
        /// A Markdown link to <paramref name="member"/>, as <see cref="Documentation.Link(MemberInfo, string)"/> makes it,
        /// and declares its type's code, so the section goes out of date when the member is renamed or removed.
        /// </summary>
        public string Link(MemberInfo member, string text = null)
        {
            if (member?.DeclaringType != null && Documentation.IsProjectType(member.DeclaringType))
            {
                DependsOnType(member.DeclaringType);
            }

            return Documentation.Link(member, text);
        }

        // The asset an object is stored in: its own path for an asset, its scene or prefab otherwise.
        private static string GuidOf(Object target)
        {
            string path = target != null ? AssetDatabase.GetAssetPath(target) : null;
            if (!string.IsNullOrEmpty(path))
            {
                return AssetDatabase.AssetPathToGUID(path);
            }

            return target != null && DocumentId.TryGetStored(target, out string guid, out _) ? guid : null;
        }

        // A precompiled assembly in the project is a plugin asset named after it.
        private static string DllPathOf(Type type)
        {
            string name = type.Assembly.GetName().Name;
            return PluginImporter.GetAllImporters()
                .Select(importer => importer.assetPath)
                .FirstOrDefault(path => (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal))
                    && string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, StringComparison.Ordinal));
        }
    }
}

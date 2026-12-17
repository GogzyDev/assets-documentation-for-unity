using System;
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

        private readonly HashSet<string> m_Dependencies = new HashSet<string>();

        internal PostprocessContext(Object target, string assetGuid, DocumentationPostprocessor postprocessor)
        {
            Target = target;
            m_Dependencies.Add(assetGuid);
            DependsOnType(postprocessor.GetType());

            // A prefab instance takes its content from its prefabs, whose changes don't change the asset holding it.
            if (target is GameObject gameObject)
            {
                Object source = gameObject;
                while ((source = PrefabUtility.GetCorrespondingObjectFromSource(source)) != null)
                {
                    DependsOnAsset(source);
                }
            }
        }

        /// <summary>The object being documented: an asset, or a GameObject in a prefab or a scene.</summary>
        public Object Target { get; }

        internal IReadOnlyCollection<string> Dependencies => m_Dependencies;

        /// <summary>Declares that the output reads <paramref name="asset"/>, an asset or an object stored in one.</summary>
        public void DependsOnAsset(Object asset)
        {
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            if (!string.IsNullOrEmpty(path))
            {
                DependsOnAsset(AssetDatabase.GUIDFromAssetPath(path));
            }
        }

        /// <summary>Declares that the output reads the asset with <paramref name="guid"/>.</summary>
        public void DependsOnAsset(GUID guid)
        {
            if (!guid.Empty())
            {
                m_Dependencies.Add(guid.ToString());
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
                m_Dependencies.Add(guid);
            }
        }

        /// <summary>
        /// A Markdown link to <paramref name="target"/>, an asset or an object stored in one, titled
        /// <paramref name="text"/> or its name; plain text when it can't be linked, as for an object in an unsaved scene.
        /// </summary>
        public string Link(Object target, string text = null)
        {
            if (target == null)
            {
                return text ?? string.Empty;
            }

            text ??= target is Component component ? component.gameObject.name : target.name;
            Link? link = AssetsDocumentation.Link.ForObject(target, out _);
            return link.HasValue ? LinkAuthoring.Markdown(text, link.Value) : text;
        }

        /// <summary>
        /// A Markdown link to <paramref name="type"/>, titled <paramref name="text"/> or its name: to its script for a
        /// project type, to Unity's Scripting API for one of Unity's own types, plain text otherwise.
        /// </summary>
        public string Link(Type type, string text = null)
        {
            if (type == null)
            {
                return text ?? string.Empty;
            }

            text ??= type.Name;
            if (ProjectTypes.Find(AssetsDocumentation.Link.NameOf(type)) == type)
            {
                return LinkAuthoring.Markdown(text, AssetsDocumentation.Link.ForType(type));
            }

            // Unity's Scripting API covers the engine modules; packages (UnityEngine.UI, ...) have their own manuals.
            string assembly = type.Assembly.GetName().Name;
            if (assembly.StartsWith("UnityEngine.", StringComparison.Ordinal) && assembly.EndsWith("Module", StringComparison.Ordinal) && type.IsPublic)
            {
                return $"[{text}](https://docs.unity3d.com/ScriptReference/{type.Name}.html)";
            }

            return text;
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

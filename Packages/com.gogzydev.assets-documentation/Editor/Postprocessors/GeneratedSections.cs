using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>One postprocessor's section of a page, as last generated.</summary>
    internal readonly struct GeneratedSection
    {
        public GeneratedSection(string title, string markdown, bool stale)
        {
            Title = title;
            Markdown = markdown;
            Stale = stale;
        }

        /// <summary>The postprocessor's name.</summary>
        public string Title { get; }

        /// <summary>The section as last generated; null when it never was.</summary>
        public string Markdown { get; }

        /// <summary>Whether something it read changed since, or it was never generated.</summary>
        public bool Stale { get; }
    }

    /// <summary>
    /// Generates the sections postprocessors add to pages, and caches them so a page shows them without loading
    /// anything: a section is generated again only when an asset or script it read changed, or its settings did.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each section is stored with the dependency hash of everything it read (<see cref="PostprocessContext"/>), which
    /// Unity keeps for every asset without loading it, so checking whether a section is out of date costs no load.
    /// Generating loads the target's asset once for all its objects: a closed scene loads into a preview scene, an open
    /// scene is used as it is unless it has unsaved changes, which the saved hash wouldn't match.
    /// </para>
    /// <para>
    /// The cache is one JSON file per asset in <c>Library/</c>: generated text stays out of version control, and an
    /// export after a fresh clone generates it again.
    /// </para>
    /// </remarks>
    internal static partial class GeneratedSections
    {
        /// <summary>The cache folder, relative to the project root. Tests point it elsewhere.</summary>
        internal static string Folder { get; set; } = "Library/AssetsDocumentation/Generated";

        // Some dependencies change with no event to hear (a project settings file, a file added outside Unity), so what's
        // remembered is checked again after a while even when nothing announced a change.
        private const double k_RememberSeconds = 2;

        private static readonly Dictionary<DocumentId, (bool Stale, double Checked)> s_Stale = new Dictionary<DocumentId, (bool, double)>();

        /// <summary>Raised with an asset's GUID when sections of an object in it were generated or may have gone out of date.</summary>
        public static event Action<string> Changed;

        /// <summary>The sections of <paramref name="id"/>'s page, in order, as last generated.</summary>
        public static List<GeneratedSection> Get(DocumentId id)
        {
            IReadOnlyList<DocumentationPostprocessor> postprocessors = PostprocessorStore.Get(id);
            var sections = new List<GeneratedSection>();
            if (postprocessors.Count == 0)
            {
                return sections;
            }

            CacheFile cache = Read(id.AssetGuid);
            for (int i = 0; i < postprocessors.Count; i++)
            {
                DocumentationPostprocessor postprocessor = postprocessors[i];
                if (postprocessor == null)
                {
                    continue;
                }

                CachedSection cached = Find(cache, id, i);
                sections.Add(new GeneratedSection(postprocessor.DisplayName, cached?.Markdown, IsStale(cached, postprocessor)));
            }

            return sections;
        }

        /// <summary>
        /// Generates the sections <paramref name="postprocessors"/> would add to <paramref name="id"/>'s page, without
        /// caching them, to preview unsaved changes. Null when that would need a scene to load.
        /// </summary>
        public static List<GeneratedSection> Preview(DocumentId id, IReadOnlyList<DocumentationPostprocessor> postprocessors)
        {
            string path = DocumentTargets.AssetPathOf(id);
            var sections = new List<GeneratedSection>();
            bool generated = path != null && WithObjects(path, mayLoadScene: false, find =>
            {
                Object target = find(id);
                foreach (DocumentationPostprocessor postprocessor in postprocessors.Where(p => p != null))
                {
                    string markdown = target != null ? Generate(id, 0, postprocessor, target, id.AssetGuid).Markdown : null;
                    sections.Add(new GeneratedSection(postprocessor.DisplayName, markdown, markdown == null));
                }
            });
            return generated ? sections : null;
        }

        /// <summary>Whether any section of <paramref name="id"/> is out of date. Remembered for a moment, or until something changes.</summary>
        public static bool IsStale(DocumentId id)
        {
            double now = EditorApplication.timeSinceStartup;
            if (s_Stale.TryGetValue(id, out (bool Stale, double Checked) known) && now - known.Checked < k_RememberSeconds)
            {
                return known.Stale;
            }

            bool stale = Get(id).Any(section => section.Stale);
            s_Stale[id] = (stale, now);
            return stale;
        }

        /// <summary>The objects of one asset whose sections are out of date. Loads nothing.</summary>
        public static List<DocumentId> FindStale(string assetGuid) => PostprocessorStore.GetIds(assetGuid).Where(IsStale).ToList();

        /// <summary>
        /// Generates the sections of every documented object in one asset: those out of date, or all with
        /// <paramref name="all"/>. Loads the asset once. Without <paramref name="mayLoadScene"/>, a scene that isn't
        /// open as saved is left alone, so its sections stay out of date. Returns false when nothing was generated.
        /// </summary>
        public static bool Refresh(string assetGuid, bool all = false, bool mayLoadScene = true)
        {
            string path = DocumentTargets.AssetPathOf(DocumentId.ForAsset(assetGuid));
            List<DocumentId> ids = PostprocessorStore.GetIds(assetGuid).Where(DocumentationStore.Exists).ToList();
            CacheFile cache = Read(assetGuid);
            if (path == null || ids.Count == 0 || !all && !ids.Any(IsStale))
            {
                return false;
            }

            var generatedIds = new List<DocumentId>();
            bool generated = WithObjects(path, mayLoadScene, find =>
            {
                foreach (DocumentId id in ids)
                {
                    Object target = find(id);
                    IReadOnlyList<DocumentationPostprocessor> postprocessors = PostprocessorStore.Get(id);
                    cache.Sections.RemoveAll(s => s.Key == id.Key && s.Index >= postprocessors.Count);
                    for (int i = 0; i < postprocessors.Count; i++)
                    {
                        DocumentationPostprocessor postprocessor = postprocessors[i];
                        CachedSection cached = Find(cache, id, i);
                        if (postprocessor == null || target == null || !all && !IsStale(cached, postprocessor))
                        {
                            continue;
                        }

                        cache.Sections.Remove(cached);
                        cache.Sections.Add(Generate(id, i, postprocessor, target, assetGuid));
                        if (!generatedIds.Contains(id))
                        {
                            generatedIds.Add(id);
                        }
                    }
                }
            });

            if (generated)
            {
                Write(assetGuid, cache);
                Invalidate(assetGuid);
                foreach (DocumentId id in generatedIds)
                {
                    DocumentationEvents.RaiseSectionsGenerated(id);
                }
            }

            return generated;
        }

        /// <summary>
        /// Runs <paramref name="action"/> with a way to find each object of the asset at <paramref name="path"/>,
        /// loading it once. Returns false, running nothing, when it's a scene that may not be loaded.
        /// </summary>
        internal static bool WithObjects(string path, bool mayLoadScene, Action<Func<DocumentId, Object>> action)
        {
            if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(SceneAsset))
            {
                Object[] objects = AssetDatabase.LoadAllAssetsAtPath(path).Where(o => o != null && o is not Component).ToArray();
                Object main = AssetDatabase.LoadMainAssetAtPath(path);
                action(id => id.IsAsset ? main : objects.FirstOrDefault(o => Matches(o, id)));
                return true;
            }

            // The open scene is the saved scene only without unsaved changes.
            Scene open = SceneManager.GetSceneByPath(path);
            bool useOpen = open.isLoaded && !open.isDirty;
            if (!useOpen && !mayLoadScene)
            {
                return false;
            }

            Scene scene = useOpen ? open : EditorSceneManager.OpenPreviewScene(path);
            try
            {
                GameObject[] objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                action(id => id.IsAsset ? AssetDatabase.LoadMainAssetAtPath(path) : objects.FirstOrDefault(o => Matches(o, id)));
            }
            finally
            {
                if (!useOpen)
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }

            return true;
        }

        /// <summary>Forgets what's known to be out of date in one asset, or in every asset when null.</summary>
        internal static void Invalidate(string assetGuid = null)
        {
            if (assetGuid == null)
            {
                s_Stale.Clear();
            }
            else
            {
                foreach (DocumentId id in s_Stale.Keys.Where(id => id.AssetGuid == assetGuid).ToList())
                {
                    s_Stale.Remove(id);
                }
            }

            Changed?.Invoke(assetGuid);
        }

        /// <summary>Deletes the cache of an asset, as when the asset is deleted.</summary>
        internal static void Delete(string assetGuid)
        {
            string path = CachePathOf(assetGuid);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            Invalidate(assetGuid);
        }

        // Anything imported, saved or edited may change a dependency hash or a postprocessor's settings.
        [OnCodeLoaded]
        private static void Load()
        {
            EditorSceneManager.sceneSaved += OnSceneSaved;
            PostprocessorStore.Changed += Invalidate;
            DocumentationStore.Changed += Invalidate;
        }

        [OnCodeUnloading]
        private static void Unload()
        {
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            PostprocessorStore.Changed -= Invalidate;
            DocumentationStore.Changed -= Invalidate;
        }

        private static void OnSceneSaved(Scene scene) => Invalidate(AssetDatabase.AssetPathToGUID(scene.path));

        private static CachedSection Generate(DocumentId id, int index, DocumentationPostprocessor postprocessor, Object target, string assetGuid)
        {
            var context = new PostprocessContext(target, assetGuid, postprocessor);
            string markdown;
            try
            {
                markdown = postprocessor.Generate(context) ?? string.Empty;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                markdown = $"> **{postprocessor.DisplayName} failed:** {exception.Message.Replace("\n", " ")}\n>\n> Fix the error shown in the Console, then refresh.\n";
            }

            return new CachedSection
            {
                Key = id.Key,
                Index = index,
                Settings = SettingsHash(postprocessor),
                Markdown = markdown,
                Dependencies = context.Dependencies
                    .Select(d => new CachedDependency { Kind = d.Kind.ToString(), Key = d.Key, Hash = Dependencies.Current(d.Kind, d.Key) })
                    .ToList(),
            };
        }

        private static bool IsStale(CachedSection cached, DocumentationPostprocessor postprocessor) =>
            cached == null
            || cached.Settings != SettingsHash(postprocessor)
            || cached.Dependencies.Any(IsStale);

        // A kind this version doesn't know, as from an older cache, counts as changed.
        private static bool IsStale(CachedDependency dependency) =>
            !Enum.TryParse(dependency.Kind, out DependencyKind kind) || Dependencies.Current(kind, dependency.Key) != dependency.Hash;

        private static bool Matches(Object candidate, DocumentId id) => DocumentId.TryGet(candidate, out DocumentId candidateId, out _) && candidateId.Equals(id);

        // Unity's own types and shaders change only with Unity, so its version stands for them.
        private static string SettingsHash(DocumentationPostprocessor postprocessor) =>
            Hash128.Compute(Application.unityVersion + "\n" + postprocessor.GetType().AssemblyQualifiedName + "\n" + JsonUtility.ToJson(postprocessor)).ToString();

        private static CachedSection Find(CacheFile cache, DocumentId id, int index) =>
            cache.Sections.FirstOrDefault(s => s.Key == id.Key && s.Index == index);

        private static string CachePathOf(string assetGuid) => Path.Combine(Folder, assetGuid + ".json");

        private static CacheFile Read(string assetGuid)
        {
            string path = CachePathOf(assetGuid);
            CacheFile cache = File.Exists(path) ? JsonUtility.FromJson<CacheFile>(File.ReadAllText(path)) : null;
            return cache ?? new CacheFile();
        }

        private static void Write(string assetGuid, CacheFile cache)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(CachePathOf(assetGuid), JsonUtility.ToJson(cache));
        }

        [Serializable]
        private sealed class CacheFile
        {
            public List<CachedSection> Sections = new List<CachedSection>();
        }

        [Serializable]
        private sealed class CachedSection
        {
            public string Key;
            public int Index;
            public string Settings;
            public string Markdown;
            public List<CachedDependency> Dependencies = new List<CachedDependency>();
        }

        [Serializable]
        private sealed class CachedDependency
        {
            public string Kind;
            public string Key;
            public string Hash;
        }
    }
}

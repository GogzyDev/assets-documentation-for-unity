using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads and writes the postprocessors added to documented objects: one <see cref="PostprocessorFile"/> per asset,
    /// next to its Markdown files, written only while the asset has postprocessors.
    /// </summary>
    /// <remarks>
    /// Each file is loaded once and kept; a file changed on disk (by version control) is loaded again the next time
    /// it's asked for. Edit windows work on copies and save them with <see cref="Replace"/>.
    /// </remarks>
    internal static partial class PostprocessorStore
    {
        public const string FILE_NAME = "postprocessors.asset";

        private static readonly Dictionary<string, (DateTime Written, PostprocessorFile File)> s_Loaded = new Dictionary<string, (DateTime, PostprocessorFile)>();
        private static List<Type> s_Types;

        /// <summary>Raised with an asset's GUID after the postprocessors of an object in it changed.</summary>
        public static event Action<string> Changed;

        /// <summary>Every postprocessor type that can be added: concrete, serializable, with a parameterless constructor.</summary>
        public static IReadOnlyList<Type> Types => s_Types ??= TypeCache.GetTypesDerivedFrom<DocumentationPostprocessor>()
            .Where(t => !t.IsAbstract && !t.IsGenericType && t.IsSerializable && t.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(t => t.Name)
            .ToList();

        /// <summary>A new postprocessor of each type that applies to <paramref name="target"/>.</summary>
        public static List<DocumentationPostprocessor> CompatibleWith(Object target)
        {
            var compatible = new List<DocumentationPostprocessor>();
            foreach (Type type in Types)
            {
                try
                {
                    var postprocessor = (DocumentationPostprocessor)Activator.CreateInstance(type);
                    if (postprocessor.AppliesTo(target))
                    {
                        compatible.Add(postprocessor);
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"The postprocessor {type.FullName} failed to say whether it applies, so it isn't offered: {exception.Message}");
                }
            }

            return compatible.OrderBy(p => p.DisplayName).ToList();
        }

        /// <summary>The postprocessors of <paramref name="id"/>, in page order; a null item is one whose type no longer exists.</summary>
        public static IReadOnlyList<DocumentationPostprocessor> Get(DocumentId id) =>
            (IReadOnlyList<DocumentationPostprocessor>)ListOf(id, create: false)?.Postprocessors ?? Array.Empty<DocumentationPostprocessor>();

        public static bool Has(DocumentId id) => Get(id).Count > 0;

        /// <summary>The objects of one asset that have postprocessors.</summary>
        public static IEnumerable<DocumentId> GetIds(string assetGuid)
        {
            PostprocessorFile file = Load(assetGuid, create: false);
            if (file == null)
            {
                yield break;
            }

            foreach (PostprocessorList list in file.Lists.Where(l => l.Postprocessors.Count > 0))
            {
                if (DocumentId.TryParse(assetGuid, list.Key, out DocumentId id))
                {
                    yield return id;
                }
            }
        }

        /// <summary>
        /// The loaded file of an asset, for editing through a <see cref="SerializedObject"/>; <see cref="Save"/> it after.
        /// With <paramref name="create"/>, a new empty file when the asset has none.
        /// </summary>
        public static PostprocessorFile Load(string assetGuid, bool create)
        {
            string path = PathOf(assetGuid);
            bool exists = File.Exists(path);
            DateTime written = exists ? File.GetLastWriteTimeUtc(path) : default;
            if (s_Loaded.TryGetValue(assetGuid, out (DateTime Written, PostprocessorFile File) loaded) && loaded.File != null && loaded.Written == written)
            {
                return loaded.File;
            }

            // Changed on disk: load it again. The old copy isn't destroyed, as a window may still be bound to it.
            s_Loaded.Remove(assetGuid);
            PostprocessorFile file = exists
                ? InternalEditorUtility.LoadSerializedFileAndForget(path).OfType<PostprocessorFile>().FirstOrDefault()
                : null;
            if (file == null && (exists || create))
            {
                if (exists)
                {
                    Debug.LogWarning($"{path} couldn't be read, so its postprocessors are ignored. Restore it from version control, or remove the postprocessors to start over.");
                    return null;
                }

                file = ScriptableObject.CreateInstance<PostprocessorFile>();
            }

            if (file == null)
            {
                return null;
            }

            // Not HideAndDontSave: that includes NotEditable, which would grey out its settings.
            file.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            s_Loaded[assetGuid] = (written, file);
            return file;
        }

        /// <summary>Adds <paramref name="postprocessor"/> at the end of <paramref name="id"/>'s list and saves.</summary>
        public static void Add(DocumentId id, DocumentationPostprocessor postprocessor)
        {
            ListOf(id, create: true).Postprocessors.Add(postprocessor);
            Save(id.AssetGuid);
            DocumentationEvents.RaisePostprocessorsChanged(id);
        }

        /// <summary>Writes the loaded file of an asset; deletes it once no object in it has postprocessors.</summary>
        public static void Save(string assetGuid)
        {
            if (!s_Loaded.TryGetValue(assetGuid, out (DateTime Written, PostprocessorFile File) loaded) || loaded.File == null)
            {
                return;
            }

            string path = PathOf(assetGuid);
            loaded.File.Lists.RemoveAll(list => list.Postprocessors.Count == 0);
            if (loaded.File.Lists.Count == 0)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                s_Loaded[assetGuid] = (default, loaded.File);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                InternalEditorUtility.SaveToSerializedFileAndForget(new Object[] { loaded.File }, path, true);
                s_Loaded[assetGuid] = (File.GetLastWriteTimeUtc(path), loaded.File);
            }

            Changed?.Invoke(assetGuid);
        }

        /// <summary>
        /// Saves <paramref name="postprocessors"/> as <paramref name="id"/>'s list, copied, as when its edit window
        /// saves. A null item is a missing type at the same place as in the saved list (the edit window keeps it
        /// there): that place is left as it is, since Unity keeps the missing type's settings only there.
        /// </summary>
        public static void Replace(DocumentId id, IReadOnlyList<DocumentationPostprocessor> postprocessors)
        {
            List<DocumentationPostprocessor> saved = ListOf(id, create: true).Postprocessors;
            if (postprocessors.Contains(null))
            {
                for (int i = 0; i < postprocessors.Count; i++)
                {
                    if (i >= saved.Count)
                    {
                        saved.Add(Copy(postprocessors[i]));
                    }
                    else if (postprocessors[i] != null)
                    {
                        saved[i] = Copy(postprocessors[i]);
                    }
                }
            }
            else
            {
                saved.Clear();
                saved.AddRange(postprocessors.Select(Copy));
            }

            Save(id.AssetGuid);
            DocumentationEvents.RaisePostprocessorsChanged(id);
        }

        /// <summary>A copy of <paramref name="postprocessor"/> with the same settings; null stays null.</summary>
        public static DocumentationPostprocessor Copy(DocumentationPostprocessor postprocessor)
        {
            if (postprocessor == null)
            {
                return null;
            }

            var copy = (DocumentationPostprocessor)Activator.CreateInstance(postprocessor.GetType());
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(postprocessor), copy);
            return copy;
        }

        /// <summary>A text that differs whenever the type, order or settings of <paramref name="postprocessors"/> do.</summary>
        public static string Describe(IEnumerable<DocumentationPostprocessor> postprocessors) =>
            string.Join("\n", postprocessors.Select(p => p == null ? "missing" : p.GetType().FullName + EditorJsonUtility.ToJson(p)));

        /// <summary>Removes every postprocessor of <paramref name="id"/>, as when its documentation is removed.</summary>
        internal static void RemoveAll(DocumentId id)
        {
            PostprocessorList list = ListOf(id, create: false);
            if (list != null)
            {
                list.Postprocessors.Clear();
                Save(id.AssetGuid);
            }
        }

        /// <summary>Moves the postprocessors of <paramref name="from"/> to <paramref name="to"/>, which has none.</summary>
        internal static void Move(DocumentId from, DocumentId to)
        {
            PostprocessorList source = ListOf(from, create: false);
            if (source == null || source.Postprocessors.Count == 0)
            {
                return;
            }

            ListOf(to, create: true).Postprocessors.AddRange(source.Postprocessors);
            source.Postprocessors.Clear();
            Save(to.AssetGuid);
            Save(from.AssetGuid);
        }

        /// <summary>Drops the loaded file of an asset, as when its companion folder is deleted.</summary>
        internal static void Forget(string assetGuid)
        {
            if (s_Loaded.TryGetValue(assetGuid, out (DateTime Written, PostprocessorFile File) loaded))
            {
                s_Loaded.Remove(assetGuid);
                if (loaded.File != null)
                {
                    Object.DestroyImmediate(loaded.File);
                }
            }
        }

        [OnCodeUnloading]
        private static void ForgetAll()
        {
            foreach (string guid in s_Loaded.Keys.ToList())
            {
                Forget(guid);
            }
        }

        internal static string PathOf(string assetGuid) => Path.Combine(DocumentationStore.FolderOf(assetGuid), FILE_NAME);

        private static PostprocessorList ListOf(DocumentId id, bool create)
        {
            PostprocessorFile file = Load(id.AssetGuid, create);
            PostprocessorList list = file?.Lists.FirstOrDefault(l => l.Key == id.Key);
            if (list == null && create)
            {
                list = new PostprocessorList(id.Key);
                file.Lists.Add(list);
            }

            return list;
        }
    }
}

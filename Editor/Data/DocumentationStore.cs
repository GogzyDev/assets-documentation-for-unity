using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads and writes documentation. It is the only place that knows where documentation lives.
    /// </summary>
    /// <remarks>
    /// Each documented asset has a companion folder named by its GUID under <see cref="Root"/>, a folder at the
    /// project root outside <c>Assets/</c>: Unity never imports it, so it never shows in the Project window, and
    /// writing it never reimports an asset or asks to reload a scene. GUIDs survive renames and moves, so there's
    /// nothing to keep in step when an asset moves. The folder holds one Markdown file per documented object
    /// (<see cref="CompanionFormat"/>), named by its <see cref="DocumentId.Key"/>, and the objects' postprocessors when
    /// they have any (<see cref="PostprocessorStore"/>).
    /// </remarks>
    internal static class DocumentationStore
    {
        /// <summary>The companion folder's default location, relative to the project root.</summary>
        public const string DEFAULT_ROOT = "AssetsDocumentation";

        private const string k_Extension = ".md";

        /// <summary>The folder holding companion folders, relative to the project root. Tests point it elsewhere.</summary>
        internal static string Root { get; set; } = DEFAULT_ROOT;

        /// <summary>Raised with an asset's GUID after documentation of the asset or of an object in it changed.</summary>
        public static event Action<string> Changed;

        // Set while documentation moves with its GameObject, so the events it raises say so.
        private static bool s_Moving;

        public static bool Exists(DocumentId id) => File.Exists(PathOf(id));

        /// <summary>Returns the documentation of <paramref name="id"/>, or null when it isn't documented.</summary>
        public static DocumentationEntry Read(DocumentId id)
        {
            string path = PathOf(id);
            return File.Exists(path) ? CompanionFormat.Read(id, File.ReadAllText(path, Encoding.UTF8)) : null;
        }

        /// <summary>
        /// Writes <paramref name="entry"/>, raising <see cref="DocumentationEvents.Documented"/> when it's new and
        /// <see cref="DocumentationEvents.Saved"/> when its text changed. <paramref name="target"/> is the object when
        /// the caller has it; otherwise it's looked up for a new entry.
        /// </summary>
        public static void Write(DocumentationEntry entry, Object target = null)
        {
            string path = PathOf(entry.Id);
            string previous = File.Exists(path) ? Read(entry.Id)?.Markdown ?? string.Empty : null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, CompanionFormat.Write(entry), new UTF8Encoding(false));
            Changed?.Invoke(entry.Id.AssetGuid);

            string markdown = entry.Markdown.Replace("\r\n", "\n");
            if (previous == null)
            {
                DocumentationEvents.RaiseDocumented(entry.Id, target != null ? target : DocumentTargets.Find(entry.Id), s_Moving);
            }

            if (!s_Moving && markdown != (previous ?? string.Empty))
            {
                DocumentationEvents.RaiseSaved(entry.Id, entry.Markdown);
            }
        }

        /// <summary>
        /// Starts documenting <paramref name="target"/> with empty Markdown, or returns its documentation if it already
        /// has some. Returns null with a <paramref name="problem"/> when the object can't be documented.
        /// </summary>
        public static DocumentationEntry Document(Object target, out string problem)
        {
            if (!DocumentId.TryGet(target, out DocumentId id, out problem))
            {
                return null;
            }

            DocumentationEntry entry = Read(id);
            if (entry == null)
            {
                entry = new DocumentationEntry(id, NameOf(target), string.Empty);
                Write(entry, target);
            }

            return entry;
        }

        /// <summary>Removes the documentation of <paramref name="id"/>, and its asset's folder once nothing is left in it.</summary>
        public static void Delete(DocumentId id)
        {
            string path = PathOf(id);
            if (!File.Exists(path))
            {
                return;
            }

            File.Delete(path);
            PostprocessorStore.RemoveAll(id);
            string folder = FolderOf(id.AssetGuid);
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }

            Changed?.Invoke(id.AssetGuid);
            DocumentationEvents.RaiseUndocumented(id, s_Moving);
        }

        /// <summary>Removes the documentation of an asset and of every object in it.</summary>
        public static void DeleteAsset(string assetGuid)
        {
            string folder = FolderOf(assetGuid);
            if (!Directory.Exists(folder))
            {
                return;
            }

            List<DocumentId> ids = GetDocumentedIds(assetGuid).ToList();
            Directory.Delete(folder, true);
            PostprocessorStore.Forget(assetGuid);
            GeneratedSections.Delete(assetGuid);
            Changed?.Invoke(assetGuid);
            foreach (DocumentId id in ids)
            {
                DocumentationEvents.RaiseUndocumented(id, false);
            }
        }

        /// <summary>Whether the asset or any object in it is documented.</summary>
        public static bool IsDocumented(string assetGuid) => GetDocumentedIds(assetGuid).Any();

        /// <summary>The documented objects of one asset, the asset itself included when it's documented.</summary>
        public static IEnumerable<DocumentId> GetDocumentedIds(string assetGuid)
        {
            string folder = FolderOf(assetGuid);
            if (!Directory.Exists(folder))
            {
                yield break;
            }

            foreach (string file in Directory.EnumerateFiles(folder, "*" + k_Extension))
            {
                if (DocumentId.TryParse(assetGuid, Path.GetFileNameWithoutExtension(file), out DocumentId id))
                {
                    yield return id;
                }
            }
        }

        /// <summary>The GUIDs of every asset with documentation, whether or not the asset still exists.</summary>
        public static IEnumerable<string> GetDocumentedAssets()
        {
            if (!Directory.Exists(Root))
            {
                yield break;
            }

            foreach (string folder in Directory.EnumerateDirectories(Root))
            {
                string guid = Path.GetFileName(folder);
                if (GUID.TryParse(guid, out GUID parsed) && !parsed.Empty() && parsed.ToString() == guid)
                {
                    yield return guid;
                }
            }
        }

        /// <summary>Updates the stored name of <paramref name="id"/> when it changed.</summary>
        public static void UpdateName(DocumentId id, string name)
        {
            DocumentationEntry entry = Read(id);
            if (entry != null && entry.Name != name)
            {
                entry.Name = name;
                Write(entry);
            }
        }

        /// <summary>
        /// Moves documentation to another asset, for a GameObject moved to another scene: it keeps its file id, so
        /// only the asset changes. Overwrites nothing: documentation already at <paramref name="to"/> stays.
        /// </summary>
        public static bool Move(DocumentId from, DocumentId to)
        {
            DocumentationEntry entry = Read(from);
            if (entry == null || Exists(to))
            {
                return false;
            }

            var moved = new DocumentationEntry(to, entry.Name, entry.Markdown);
            moved.OtherFields.AddRange(entry.OtherFields);
            s_Moving = true;
            try
            {
                // Postprocessors move first, so a Documented handler sees the documentation complete.
                PostprocessorStore.Move(from, to);
                Write(moved);
                Delete(from);
            }
            finally
            {
                s_Moving = false;
            }

            return true;
        }

        /// <summary>
        /// Finds documentation whose object no longer exists: assets deleted outside Unity or by version control, and
        /// objects deleted from their scene or prefab. Loads each documented scene and prefab from disk to check its
        /// objects, so unsaved changes don't count.
        /// </summary>
        public static List<DocumentId> FindOrphans()
        {
            var orphans = new List<DocumentId>();
            foreach (string guid in GetDocumentedAssets().ToList())
            {
                List<DocumentId> ids = GetDocumentedIds(guid).ToList();
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !AssetDatabase.AssetPathExists(path))
                {
                    orphans.AddRange(ids);
                    continue;
                }

                List<DocumentId> objects = ids.Where(id => !id.IsAsset).ToList();
                if (objects.Count > 0)
                {
                    HashSet<ulong> existing = FileIdsIn(path);
                    orphans.AddRange(objects.Where(id => !existing.Contains(id.FileId)));
                }
            }

            return orphans;
        }

        /// <summary>Deletes everything <see cref="FindOrphans"/> finds and returns how many entries it removed.</summary>
        public static int RemoveOrphans()
        {
            List<DocumentId> orphans = FindOrphans();
            foreach (DocumentId id in orphans)
            {
                Delete(id);
            }

            return orphans.Count;
        }

        /// <summary>The name documentation stores for <paramref name="target"/>.</summary>
        public static string NameOf(Object target)
        {
            string path = AssetDatabase.GetAssetPath(target);
            return !string.IsNullOrEmpty(path) && AssetDatabase.IsMainAsset(target) ? AssetNameOf(path) : target.name;
        }

        /// <summary>The name of the asset at <paramref name="path"/>, read from its path without loading it.</summary>
        public static string AssetNameOf(string path) =>
            AssetDatabase.IsValidFolder(path) ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);

        internal static string FolderOf(string assetGuid) => Path.Combine(Root, assetGuid);

        internal static string PathOf(DocumentId id) => Path.Combine(FolderOf(id.AssetGuid), id.Key + k_Extension);

        /// <summary>
        /// The file ids of every object in the asset at <paramref name="path"/> as stored on disk: a scene through a
        /// preview copy, any other asset through its loaded objects.
        /// </summary>
        internal static HashSet<ulong> FileIdsIn(string path)
        {
            var fileIds = new HashSet<ulong>();
            if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset))
            {
                Scene scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        AddFileIds(root.GetComponentsInChildren<Transform>(true).Select(t => (Object)t.gameObject), fileIds);
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }

                return fileIds;
            }

            AddFileIds(AssetDatabase.LoadAllAssetsAtPath(path).Where(o => o != null && o is not Component), fileIds);
            return fileIds;
        }

        private static void AddFileIds(IEnumerable<Object> objects, HashSet<ulong> fileIds)
        {
            foreach (Object target in objects)
            {
                if (DocumentId.TryGet(target, out DocumentId id, out _) && !id.IsAsset)
                {
                    fileIds.Add(id.FileId);
                }
            }
        }
    }
}

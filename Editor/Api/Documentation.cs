using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads and writes documentation from code, for editor tools, importers, migration scripts and build checks. It
    /// uses the same storage as the Inspector and the editor windows, so a change made here shows there at once.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Call it from the main thread. Methods that take an <see cref="Object"/> need the object loaded; those that take a
    /// <see cref="DocumentId"/> also work for objects in closed scenes, loading the scene in the background when they
    /// need the object itself.
    /// </para>
    /// <para>
    /// An object can be documented when it's an asset or folder, or a GameObject in a prefab or a saved scene. Methods
    /// throw <see cref="ArgumentException"/> for an object that can't be, or an id whose object doesn't exist, with a
    /// message that says why.
    /// </para>
    /// </remarks>
    public static class Documentation
    {
        /// <summary>Whether <paramref name="target"/> has documentation.</summary>
        public static bool IsDocumented(Object target) => DocumentId.TryGet(target, out DocumentId id, out _) && IsDocumented(id);

        /// <summary>Whether the object of <paramref name="id"/> has documentation.</summary>
        public static bool IsDocumented(DocumentId id) => id.AssetGuid != null && DocumentationStore.Exists(id);

        /// <summary>
        /// Documents <paramref name="target"/> with empty text, as ticking Documentation in its Inspector does, and
        /// returns its id. Does nothing but return the id when it's already documented.
        /// </summary>
        /// <exception cref="ArgumentException">The object can't be documented.</exception>
        public static DocumentId Document(Object target)
        {
            DocumentationEntry entry = DocumentationStore.Document(target, out string problem);
            return entry?.Id ?? throw new ArgumentException(problem ?? "This object can't be documented.", nameof(target));
        }

        /// <summary>
        /// Documents the object of <paramref name="id"/> with empty text. Does nothing when it's already documented.
        /// </summary>
        /// <exception cref="ArgumentException">The id is empty, or its object doesn't exist.</exception>
        public static void Document(DocumentId id)
        {
            if (IsDocumented(Require(id)))
            {
                return;
            }

            if (!WithTarget(id, target => DocumentationStore.Write(new DocumentationEntry(id, DocumentationStore.NameOf(target), string.Empty), target)))
            {
                throw NoObject(id);
            }
        }

        /// <summary>Removes the documentation of <paramref name="target"/> and its postprocessors. Returns false when it had none.</summary>
        public static bool Remove(Object target) => DocumentId.TryGet(target, out DocumentId id, out _) && Remove(id);

        /// <summary>Removes the documentation of <paramref name="id"/> and its postprocessors. Returns false when it had none.</summary>
        public static bool Remove(DocumentId id)
        {
            if (!IsDocumented(id))
            {
                return false;
            }

            DocumentationStore.Delete(id);
            return true;
        }

        /// <summary>
        /// The Markdown written for <paramref name="target"/>, or null when it isn't documented. With
        /// <paramref name="includeGenerated"/>, the whole page as shown: the text, then the generated sections as last
        /// generated (<see cref="RefreshGeneratedSections(DocumentId, bool)"/> brings them up to date first).
        /// </summary>
        public static string GetMarkdown(Object target, bool includeGenerated = false) =>
            DocumentId.TryGet(target, out DocumentId id, out _) ? GetMarkdown(id, includeGenerated) : null;

        /// <inheritdoc cref="GetMarkdown(Object, bool)"/>
        public static string GetMarkdown(DocumentId id, bool includeGenerated = false)
        {
            DocumentationEntry entry = id.AssetGuid != null ? DocumentationStore.Read(id) : null;
            if (entry == null)
            {
                return null;
            }

            return includeGenerated ? Page(entry) : entry.Markdown;
        }

        /// <summary>
        /// Sets the Markdown written for <paramref name="target"/>, documenting it first if needed. Generated sections
        /// aren't part of it; they stay as they are.
        /// </summary>
        /// <exception cref="ArgumentException">The object can't be documented.</exception>
        public static void SetMarkdown(Object target, string markdown) => Save(Document(target), markdown);

        /// <inheritdoc cref="SetMarkdown(Object, string)"/>
        /// <exception cref="ArgumentException">The id is empty, or its object doesn't exist.</exception>
        public static void SetMarkdown(DocumentId id, string markdown)
        {
            Document(id);
            Save(id, markdown);
        }

        /// <summary>
        /// The ids of documented objects, ordered by asset path: every one with no <paramref name="path"/>; those of one
        /// asset for an asset path; those of every asset in a folder and its subfolders, the folder's own included, for a
        /// folder path. With no path, the list includes documentation whose asset no longer exists.
        /// </summary>
        /// <param name="path">An asset or folder path such as <c>Assets/Prefabs</c>, or null for everything.</param>
        /// <exception cref="ArgumentException">Nothing exists at <paramref name="path"/>.</exception>
        public static IReadOnlyList<DocumentId> GetDocumented(string path = null)
        {
            IEnumerable<string> guids = DocumentationStore.GetDocumentedAssets();
            if (path != null)
            {
                path = path.Replace('\\', '/').TrimEnd('/');
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid) || !AssetDatabase.AssetPathExists(path))
                {
                    throw new ArgumentException($"There's no asset or folder at {path}.", nameof(path));
                }

                guids = AssetDatabase.IsValidFolder(path)
                    ? guids.Where(g => AssetDatabase.GUIDToAssetPath(g) is { Length: > 0 } p && (p == path || p.StartsWith(path + "/", StringComparison.Ordinal)))
                    : guids.Where(g => g == guid);
            }

            return guids
                .OrderBy(g => AssetDatabase.GUIDToAssetPath(g), StringComparer.Ordinal)
                .SelectMany(g => DocumentationStore.GetDocumentedIds(g).OrderBy(id => id.FileId))
                .ToList();
        }

        /// <summary>The object of <paramref name="id"/> if it's loaded, or null: its scene is closed, or it no longer exists.</summary>
        public static Object Find(DocumentId id) => id.AssetGuid != null ? DocumentTargets.Find(id) : null;

        /// <summary>The name stored with the documentation of <paramref name="id"/>, kept up to date with renames; null when it isn't documented.</summary>
        public static string GetName(DocumentId id) => id.AssetGuid != null ? DocumentationStore.Read(id)?.Name : null;

        /// <summary>The path of the asset holding the object of <paramref name="id"/>, or null when the asset no longer exists.</summary>
        public static string GetAssetPath(DocumentId id) => id.AssetGuid != null ? DocumentTargets.AssetPathOf(id) : null;

        /// <summary>
        /// A Markdown link to <paramref name="target"/> (an asset, or a GameObject in a prefab or saved scene; a
        /// component links to its GameObject), titled <paramref name="text"/> or the object's name. Plain text when the
        /// object can't be linked, as in an unsaved scene. The link works in the editor and in exported pages.
        /// </summary>
        public static string Link(Object target, string text = null)
        {
            if (target is Component component)
            {
                target = component.gameObject;
            }

            if (target == null)
            {
                return text ?? string.Empty;
            }

            text ??= target.name;
            AssetsDocumentation.Link? link = AssetsDocumentation.Link.ForObject(target, out _);
            return link.HasValue ? LinkAuthoring.Markdown(text, link.Value) : text;
        }

        /// <summary>A Markdown link to the object of <paramref name="id"/>, titled <paramref name="text"/> or its stored name.</summary>
        /// <exception cref="ArgumentException">The id is empty.</exception>
        public static string Link(DocumentId id, string text = null)
        {
            text ??= GetName(Require(id)) ?? (GetAssetPath(id) is { } path ? DocumentationStore.AssetNameOf(path) : id.ToString());
            return LinkAuthoring.Markdown(text, AssetsDocumentation.Link.ForDocument(id));
        }

        /// <summary>
        /// A Markdown link to <paramref name="type"/>, titled <paramref name="text"/> or its name: to its script for a
        /// type in the project (or its API page with Easy DocFX), to Unity's Scripting Reference for one of Unity's own
        /// types, plain text otherwise.
        /// </summary>
        public static string Link(Type type, string text = null)
        {
            if (type == null)
            {
                return text ?? string.Empty;
            }

            text ??= type.Name;
            if (IsProjectType(type))
            {
                return LinkAuthoring.Markdown(text, AssetsDocumentation.Link.ForType(type));
            }

            return ScriptingReferencePage(type) is { } page ? $"[{text}](https://docs.unity3d.com/ScriptReference/{page}.html)" : text;
        }

        /// <summary>
        /// A Markdown link to <paramref name="member"/>, titled <paramref name="text"/> or its name, the same way as
        /// <see cref="Link(Type, string)"/> links its type. Overloads of a method share one link.
        /// </summary>
        public static string Link(MemberInfo member, string text = null)
        {
            if (member?.DeclaringType == null)
            {
                return text ?? member?.Name ?? string.Empty;
            }

            Type type = member.DeclaringType;
            text ??= member is ConstructorInfo ? type.Name : member.Name;
            if (IsProjectType(type))
            {
                return LinkAuthoring.Markdown(text, AssetsDocumentation.Link.ForMember(member));
            }

            // The Scripting Reference names a method's page Type.Method, a property's or field's Type-name and a
            // constructor's Type-ctor.
            string page = ScriptingReferencePage(type);
            string suffix = member switch
            {
                ConstructorInfo => "-ctor",
                MethodInfo => "." + member.Name,
                _ => "-" + member.Name,
            };
            return page != null ? $"[{text}](https://docs.unity3d.com/ScriptReference/{page}{suffix}.html)" : text;
        }

        /// <summary>
        /// Copies of the postprocessors of <paramref name="id"/>, in page order; changing them changes nothing until
        /// they're passed to <see cref="SetPostprocessors"/>. A null item is a postprocessor whose class no longer exists.
        /// </summary>
        public static IReadOnlyList<DocumentationPostprocessor> GetPostprocessors(DocumentId id) =>
            id.AssetGuid != null ? PostprocessorStore.Get(id).Select(PostprocessorStore.Copy).ToList() : Array.Empty<DocumentationPostprocessor>();

        /// <summary>
        /// Adds a copy of <paramref name="postprocessor"/> at the end of the page of <paramref name="target"/>, as
        /// <b>Add…</b> in the edit window does: <see cref="DocumentationPostprocessor.OnAdded"/> runs first.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// The object isn't documented, or the postprocessor can't be saved (an abstract, generic or non-serializable
        /// class, or one without a parameterless constructor) or doesn't apply to it.
        /// </exception>
        public static void AddPostprocessor(Object target, DocumentationPostprocessor postprocessor)
        {
            if (!DocumentId.TryGet(target, out DocumentId id, out string problem))
            {
                throw new ArgumentException(problem, nameof(target));
            }

            DocumentationPostprocessor copy = Addable(id, postprocessor);
            Added(target, id, copy);
            PostprocessorStore.Add(id, copy);
        }

        /// <inheritdoc cref="AddPostprocessor(Object, DocumentationPostprocessor)"/>
        public static void AddPostprocessor(DocumentId id, DocumentationPostprocessor postprocessor)
        {
            DocumentationPostprocessor copy = Addable(id, postprocessor);
            if (!WithTarget(id, target => Added(target, id, copy)))
            {
                throw NoObject(id);
            }

            PostprocessorStore.Add(id, copy);
        }

        /// <summary>
        /// Replaces the postprocessors of <paramref name="id"/> with copies of <paramref name="postprocessors"/>, as
        /// saving the edit window does: use it to remove, reorder or change settings; an empty list removes them all.
        /// <see cref="DocumentationPostprocessor.OnAdded"/> doesn't run. A null item, as
        /// <see cref="GetPostprocessors"/> returns for a class that no longer exists, keeps the missing one at that place.
        /// </summary>
        /// <exception cref="ArgumentException">The object isn't documented, or a postprocessor can't be saved.</exception>
        public static void SetPostprocessors(DocumentId id, IEnumerable<DocumentationPostprocessor> postprocessors)
        {
            RequireDocumented(id);
            List<DocumentationPostprocessor> list = (postprocessors ?? throw new ArgumentNullException(nameof(postprocessors))).ToList();
            foreach (DocumentationPostprocessor postprocessor in list.Where(p => p != null))
            {
                RequireSavable(postprocessor);
            }

            PostprocessorStore.Replace(id, list);
        }

        /// <summary>Whether a generated section of <paramref name="id"/> is out of date. Loads nothing.</summary>
        public static bool HasOutOfDateSections(DocumentId id) => id.AssetGuid != null && GeneratedSections.IsStale(id);

        /// <summary>
        /// Generates the out-of-date sections of <paramref name="id"/>'s page, and of other documented objects in the
        /// same asset, which is loaded once; with <paramref name="force"/>, every section. A closed scene is loaded in the
        /// background. Returns false when nothing needed generating.
        /// </summary>
        public static bool RefreshGeneratedSections(DocumentId id, bool force = false) =>
            id.AssetGuid != null && GeneratedSections.Refresh(id.AssetGuid, force);

        /// <summary>Generates every out-of-date section in the project, as an export does first. Returns false when none was.</summary>
        public static bool RefreshGeneratedSections()
        {
            bool generated = false;
            foreach (string guid in DocumentationStore.GetDocumentedAssets().ToList())
            {
                generated |= GeneratedSections.Refresh(guid);
            }

            return generated;
        }

        /// <summary>A page's text and generated sections, as shown and exported (without the exporter's heading).</summary>
        internal static string Page(DocumentationEntry entry)
        {
            IEnumerable<string> parts = new[] { entry.Markdown }
                .Concat(GeneratedSections.Get(entry.Id).Select(section => section.Markdown))
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim('\n', '\r'));
            var text = new StringBuilder();
            foreach (string part in parts)
            {
                text.Append(part).Append("\n\n");
            }

            return text.ToString();
        }

        /// <summary>Whether <paramref name="type"/> is one of the project's own, which <c>type:</c> links can name.</summary>
        internal static bool IsProjectType(Type type) => ProjectTypes.Find(AssetsDocumentation.Link.NameOf(type)) == type;

        // Unity's Scripting Reference covers the engine modules; packages (UnityEngine.UI, ...) have their own manuals.
        // Pages are named by the namespace below UnityEngine ("AI.NavMeshAgent"), with "_" for a generic's backtick.
        private static string ScriptingReferencePage(Type type)
        {
            string assembly = type.Assembly.GetName().Name;
            string ns = type.Namespace ?? string.Empty;
            bool engine = ns == "UnityEngine" || ns.StartsWith("UnityEngine.", StringComparison.Ordinal);
            if (!engine || !assembly.StartsWith("UnityEngine.", StringComparison.Ordinal) || !assembly.EndsWith("Module", StringComparison.Ordinal) || !type.IsPublic)
            {
                return null;
            }

            return (ns.Length > "UnityEngine".Length ? ns.Substring("UnityEngine.".Length) + "." : string.Empty) + type.Name.Replace('`', '_');
        }

        private static void Save(DocumentId id, string markdown)
        {
            DocumentationEntry entry = DocumentationStore.Read(id);
            markdown ??= string.Empty;
            if (entry.Markdown != markdown)
            {
                entry.Markdown = markdown;
                DocumentationStore.Write(entry);
            }
        }

        private static DocumentationPostprocessor Addable(DocumentId id, DocumentationPostprocessor postprocessor)
        {
            RequireDocumented(id);
            RequireSavable(postprocessor ?? throw new ArgumentNullException(nameof(postprocessor)));
            return PostprocessorStore.Copy(postprocessor);
        }

        private static void Added(Object target, DocumentId id, DocumentationPostprocessor postprocessor)
        {
            if (!postprocessor.AppliesTo(target))
            {
                throw new ArgumentException($"{postprocessor.DisplayName} doesn't apply to {target.name}.", nameof(postprocessor));
            }

            postprocessor.OnAdded(new PostprocessContext(target, id.AssetGuid, postprocessor));
        }

        private static void RequireSavable(DocumentationPostprocessor postprocessor)
        {
            if (!PostprocessorStore.Types.Contains(postprocessor.GetType()))
            {
                throw new ArgumentException($"{postprocessor.GetType().FullName} can't be saved: a postprocessor needs a concrete, non-generic, "
                    + "[Serializable] class with a parameterless constructor.", nameof(postprocessor));
            }
        }

        private static DocumentId Require(DocumentId id) =>
            id.AssetGuid != null ? id : throw new ArgumentException("The id is empty. Get one from DocumentId.TryGet, DocumentId.TryParse or GetDocumented.", nameof(id));

        private static void RequireDocumented(DocumentId id)
        {
            if (!IsDocumented(Require(id)))
            {
                throw new ArgumentException($"{id} isn't documented. Document it first with Documentation.Document.", nameof(id));
            }
        }

        private static ArgumentException NoObject(DocumentId id) =>
            new ArgumentException(GetAssetPath(id) is { } path ? $"{path} has no object with the id {id}." : $"The asset of {id} doesn't exist.", nameof(id));

        // Runs action with the object of id: as loaded, or found in its asset, loading a closed scene in the background.
        // False when the object doesn't exist.
        private static bool WithTarget(DocumentId id, Action<Object> action)
        {
            Object loaded = DocumentTargets.Find(id);
            if (loaded != null)
            {
                action(loaded);
                return true;
            }

            string path = DocumentTargets.AssetPathOf(id);
            bool found = false;
            if (path != null)
            {
                GeneratedSections.WithObjects(path, mayLoadScene: true, find =>
                {
                    Object target = find(id);
                    if (target != null)
                    {
                        found = true;
                        action(target);
                    }
                });
            }

            return found;
        }
    }
}

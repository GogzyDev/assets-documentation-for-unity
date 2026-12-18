using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// Writes the documentation as Markdown pages for a documentation site, in a fixed order: refresh stale generated
    /// sections, lay out one page per documented object mirroring the project, add index pages for folders, rewrite
    /// links now that every page's path is final, optionally write a <c>toc.yml</c>, then write what changed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every page is built in memory before the output folder is touched, so an export that fails leaves the
    /// previous one as it was. The output folder can be shared with hand-written pages: a manifest lists the files
    /// the export wrote, and only those are ever replaced or deleted.
    /// </para>
    /// <para>
    /// Layout: paths mirror the project's with the leading <c>Assets/</c> left out. A folder's page is its
    /// <c>index.md</c>; an asset's page is <c>Name.md</c>, or <c>Name/index.md</c> beside the pages of the objects
    /// documented inside it. That's the layout Easy DocFX's Folder section reads: a folder's <c>index.md</c> names and
    /// opens its group.
    /// </para>
    /// </remarks>
    internal static class Exporter
    {
        public const string MANIFEST_FILE = ".assets-documentation-export.json";
        private const string k_PageExtension = ".md";
        private const string k_IndexFile = "index" + k_PageExtension;
        private const string k_MediaFolder = "media";

        // Fixed rather than the platform's: pages exported on Linux must still check out on Windows.
        private static readonly char[] s_IllegalCharacters = { '<', '>', ':', '"', '|', '?', '*', '\\', '/' };

        // Folders of the project that an export must never write into or replace.
        private static readonly string[] s_ReservedFolders = { "Assets", "Packages", "Library", "ProjectSettings", "UserSettings", "Temp", "Logs", DocumentationStore.DEFAULT_ROOT };

        /// <summary>One page of the export, built in memory.</summary>
        private sealed class Page
        {
            /// <summary>Relative to the output folder, with <c>/</c> and the extension.</summary>
            public string File;
            public string Title;

            /// <summary>The DocFX uid in its front matter; null for generated index pages, which nothing links by uid.</summary>
            public string Uid;
            public DocumentId? Id;
            public string Markdown;
            public bool Generated;
        }

        /// <summary>The documentation of one asset to export: the asset's own entry, if any, and its objects'.</summary>
        private sealed class AssetPages
        {
            public string Guid;
            public string ProjectPath;
            public bool IsFolder;
            public DocumentationEntry Asset;
            public readonly List<DocumentationEntry> Objects = new List<DocumentationEntry>();

            /// <summary>The asset's file or folder name as exported; chosen once every asset's is known.</summary>
            public string Name;
        }

        /// <summary>
        /// Exports with <paramref name="profile"/>, the project's unless given, into its output folder unless
        /// <paramref name="outputFolder"/> names another. Shows a progress bar in the editor.
        /// </summary>
        public static ExportResult Run(ExportProfile profile = null, string outputFolder = null)
        {
            profile ??= ExportSettings.instance.Export;
            outputFolder = string.IsNullOrWhiteSpace(outputFolder) ? profile.OutputFolder : outputFolder;
            var report = new ExportResult(outputFolder);
            bool progress = !Application.isBatchMode;
            try
            {
                if (!CheckOutputFolder(outputFolder, out string problem))
                {
                    report.Error(problem);
                    report.Finish(false, problem, 0);
                    return report;
                }

                var starting = new ExportStartingEventArgs(outputFolder);
                DocumentationEvents.RaiseExportStarting(starting);
                if (starting.FailureMessage != null)
                {
                    report.Error(starting.FailureMessage);
                    report.Finish(false, $"The export was stopped: {starting.FailureMessage}", 0);
                    return report;
                }

                List<AssetPages> assets = Collect(profile, report, progress);
                List<Page> pages = LayOut(assets, profile);
                AddIndexPages(pages, profile);
                var files = new Dictionary<string, string>(StringComparer.Ordinal);
                var copies = new Dictionary<string, string>(StringComparer.Ordinal);
                string outputPath = Path.GetFullPath(outputFolder);
                foreach (Page page in pages)
                {
                    files[page.File] = Compose(page, pages, profile, outputPath, copies, report);
                }

                if (profile.WriteToc)
                {
                    files["toc.yml"] = Toc(pages);
                }

                Commit(outputPath, files, copies, report);
                report.Finish(true, $"Exported {pages.Count} pages to {outputFolder}: {report.Written.Count} written, "
                    + $"{report.Unchanged} unchanged, {report.Deleted.Count} deleted.", pages.Count);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                report.Error($"The export failed: {exception.Message}");
                report.Finish(false, $"The export failed: {exception.Message}", 0);
            }
            finally
            {
                if (progress)
                {
                    EditorUtility.ClearProgressBar();
                }

                report.Save();
                DocumentationEvents.RaiseExportFinished(report);
            }

            return report;
        }

        /// <summary>Whether pages may be written to <paramref name="folder"/>: not the project itself, nor one of its own folders.</summary>
        public static bool CheckOutputFolder(string folder, out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(folder))
            {
                problem = "Set an output folder for the export in Project Settings > Assets Documentation.";
                return false;
            }

            string full = Normalize(Path.GetFullPath(folder));
            string project = Normalize(Path.GetFullPath("."));
            if (full == project || project.StartsWith(full + "/", StringComparison.OrdinalIgnoreCase))
            {
                problem = $"The output folder {folder} holds the project. Choose a folder of its own, such as {ExportProfile.DEFAULT_OUTPUT_FOLDER}.";
                return false;
            }

            foreach (string reserved in s_ReservedFolders)
            {
                string reservedPath = Normalize(Path.GetFullPath(reserved));
                if (full.Equals(reservedPath, StringComparison.OrdinalIgnoreCase) || full.StartsWith(reservedPath + "/", StringComparison.OrdinalIgnoreCase))
                {
                    problem = $"The output folder {folder} is inside the project's {reserved} folder. Choose a folder of its own, such as {ExportProfile.DEFAULT_OUTPUT_FOLDER}.";
                    return false;
                }
            }

            return true;
        }

        // 1. The documentation to export, with stale generated sections refreshed, one asset at a time.
        private static List<AssetPages> Collect(ExportProfile profile, ExportResult report, bool progress)
        {
            var assets = new List<AssetPages>();
            List<string> guids = DocumentationStore.GetDocumentedAssets().ToList();
            for (int i = 0; i < guids.Count; i++)
            {
                string guid = guids[i];
                string path = DocumentTargets.AssetPathOf(DocumentId.ForAsset(guid));
                if (path == null)
                {
                    report.Warn($"Documentation of an asset that no longer exists ({guid}) wasn't exported. Remove Orphans in the Project Documentation window removes it.", id: DocumentId.ForAsset(guid));
                    continue;
                }

                if (!IsIncluded(path, profile))
                {
                    continue;
                }

                if (progress)
                {
                    EditorUtility.DisplayProgressBar("Export Documentation", path, (float)i / guids.Count);
                }

                if (GeneratedSections.FindStale(guid).Count > 0 && !GeneratedSections.Refresh(guid))
                {
                    report.Warn("Its generated sections couldn't be refreshed, so they're exported as last generated.", path, DocumentId.ForAsset(guid));
                }

                var asset = new AssetPages { Guid = guid, ProjectPath = path, IsFolder = AssetDatabase.IsValidFolder(path) };
                foreach (DocumentId id in DocumentationStore.GetDocumentedIds(guid).OrderBy(id => id.FileId))
                {
                    DocumentationEntry entry = DocumentationStore.Read(id);
                    if (entry == null)
                    {
                        continue;
                    }

                    if (id.IsAsset)
                    {
                        asset.Asset = entry;
                    }
                    else if (profile.SubObjectPages && !asset.IsFolder)
                    {
                        asset.Objects.Add(entry);
                    }
                }

                if (asset.Asset != null || asset.Objects.Count > 0)
                {
                    assets.Add(asset);
                }
            }

            return assets;
        }

        private static bool IsIncluded(string path, ExportProfile profile)
        {
            static bool Under(string path, string folder) =>
                !string.IsNullOrWhiteSpace(folder)
                && (path.Equals(folder.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) || path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase));

            bool included = profile.IncludeFolders.All(string.IsNullOrWhiteSpace) || profile.IncludeFolders.Any(folder => Under(path, folder));
            return included && !profile.ExcludeFolders.Any(folder => Under(path, folder));
        }

        // 2. A page per documented object, its path mirroring the project's; names made safe and unique.
        private static List<Page> LayOut(List<AssetPages> assets, ExportProfile profile)
        {
            // An asset is named without its extension unless that clashes with another asset or a folder beside it.
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AssetPages asset in assets)
            {
                string path = ExportPath(asset.ProjectPath);
                folders.UnionWith(asset.IsFolder ? Parents(path).Prepend(path) : Parents(path));
            }

            foreach (IGrouping<string, AssetPages> folder in assets.Where(a => !a.IsFolder).GroupBy(a => Parent(ExportPath(a.ProjectPath)), StringComparer.OrdinalIgnoreCase))
            {
                List<IGrouping<string, AssetPages>> byName = folder.GroupBy(a => SafeName(Path.GetFileNameWithoutExtension(a.ProjectPath)), StringComparer.OrdinalIgnoreCase).ToList();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (IGrouping<string, AssetPages> group in byName)
                {
                    bool clashes = group.Count() > 1 || folders.Contains(Join(folder.Key, group.Key)) || group.Key.Equals("index", StringComparison.OrdinalIgnoreCase);
                    foreach (AssetPages asset in group.OrderBy(a => a.ProjectPath, StringComparer.Ordinal))
                    {
                        string name = clashes ? SafeName(Path.GetFileName(asset.ProjectPath)) : group.Key;
                        asset.Name = Unique(name, used);
                    }
                }
            }

            var pages = new List<Page>();
            foreach (AssetPages asset in assets)
            {
                string exportPath = ExportPath(asset.ProjectPath);
                string folder = asset.IsFolder ? exportPath : Join(Parent(exportPath), asset.Name);
                bool hasObjects = asset.Objects.Count > 0;
                string title = asset.Asset?.Name ?? DocumentationStore.AssetNameOf(asset.ProjectPath);
                if (asset.Asset != null)
                {
                    string file = asset.IsFolder || hasObjects ? Join(folder, k_IndexFile) : Join(Parent(exportPath), asset.Name + k_PageExtension);
                    if (!profile.SkipEmptyPages || hasObjects || HasContent(asset.Asset))
                    {
                        pages.Add(new Page { File = file, Title = title, Uid = Uid(asset.Asset.Id), Id = asset.Asset.Id, Markdown = Body(asset.Asset, profile) });
                    }
                }

                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "index" };
                foreach (DocumentationEntry entry in asset.Objects)
                {
                    if (profile.SkipEmptyPages && !HasContent(entry))
                    {
                        continue;
                    }

                    string name = Unique(SafeName(string.IsNullOrWhiteSpace(entry.Name) ? entry.Id.Key : entry.Name), used);
                    pages.Add(new Page { File = Join(folder, name + k_PageExtension), Title = entry.Name, Uid = Uid(entry.Id), Id = entry.Id, Markdown = Body(entry, profile) });
                }

                // The objects' pages need a page for their asset to group them under, even when it isn't documented.
                if (hasObjects && !pages.Any(p => p.File == Join(folder, k_IndexFile)) && pages.Any(p => Parent(p.File) == folder))
                {
                    pages.Add(new Page { File = Join(folder, k_IndexFile), Title = title, Generated = true });
                }
            }

            return pages;
        }

        // 3. Index pages for folders that have exported pages but no documentation of their own.
        private static void AddIndexPages(List<Page> pages, ExportProfile profile)
        {
            if (pages.Count == 0)
            {
                return;
            }

            var files = new HashSet<string>(pages.Select(p => p.File), StringComparer.OrdinalIgnoreCase);
            List<string> folders = pages.SelectMany(p => Parents(p.File)).Append(string.Empty).Distinct(StringComparer.Ordinal).ToList();
            foreach (string folder in folders.Where(f => !files.Contains(Join(f, k_IndexFile))))
            {
                int depth = folder.Length == 0 ? 0 : folder.Split('/').Length;
                if (profile.FolderIndexDepth == 0 || depth <= profile.FolderIndexDepth)
                {
                    pages.Add(new Page { File = Join(folder, k_IndexFile), Title = folder.Length == 0 ? "Assets" : Name(folder), Generated = true });
                }
            }

            // Filled in once every index page exists, so each can list the ones below it.
            foreach (Page index in pages.Where(p => p.Generated))
            {
                string folder = Parent(index.File);
                IEnumerable<Page> children = pages
                    .Where(p => p != index && (Parent(p.File) == folder && Name(p.File) != k_IndexFile || Name(p.File) == k_IndexFile && Parent(Parent(p.File)) == folder && Parent(p.File) != folder))
                    .OrderBy(p => Name(p.File) == k_IndexFile ? 0 : 1)
                    .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase);
                var text = new StringBuilder();
                foreach (Page child in children)
                {
                    text.Append("- [").Append(EscapeLabel(child.Title)).Append("](").Append(MarkdownLinks.Destination(RelativeUrl(index.File, child.File))).Append(")\n");
                }

                index.Markdown = (profile.NameHeadings ? $"# {EscapeLabel(index.Title)}\n\n" : string.Empty) + text;
            }
        }

        // 4. The page's file: front matter, then its Markdown with links rewritten for the site.
        private static string Compose(Page page, List<Page> pages, ExportProfile profile, string outputPath, Dictionary<string, string> copies, ExportResult report)
        {
            string markdown = page.Generated ? page.Markdown : MarkdownLinks.Rewrite(page.Markdown, (url, isImage) => RewriteLink(url, isImage, page, pages, profile, outputPath, copies, report));
            var text = new StringBuilder("---\n");
            if (page.Uid != null)
            {
                text.Append("uid: ").Append(page.Uid).Append('\n');
            }

            text.Append("title: ").Append(Quote(page.Title)).Append("\n---\n\n");
            text.Append(markdown.TrimEnd('\n')).Append('\n');
            return text.ToString();
        }

        private static LinkRewrite RewriteLink(string url, bool isImage, Page page, List<Page> pages, ExportProfile profile, string outputPath, Dictionary<string, string> copies, ExportResult report)
        {
            if (!Link.TryParse(url, out Link link))
            {
                // An image or file from the project, named by its path from the project folder.
                return IsProjectFile(url) && isImage ? LinkRewrite.To(ProjectFileUrl(url, page, profile, outputPath, copies)) : LinkRewrite.Keep;
            }

            switch (link.Kind)
            {
                case LinkKind.Asset:
                    link.TryGetDocument(out DocumentId id);
                    Page target = pages.FirstOrDefault(p => p.Id.Equals(id))
                        ?? (id.IsAsset ? null : pages.FirstOrDefault(p => p.Id.Equals(DocumentId.ForAsset(id.AssetGuid))));
                    if (target == null)
                    {
                        string path = DocumentTargets.AssetPathOf(DocumentId.ForAsset(id.AssetGuid));
                        report.Warn(path == null ? $"A link points at an asset that no longer exists ({id}); it was written as text."
                            : $"A link points at {path}, which has no exported page; it was written as text.", page.File, page.Id);
                        return LinkRewrite.ToText;
                    }

                    return LinkRewrite.To(profile.AssetLinks == AssetLinkStyle.Xref && target.Uid != null ? "xref:" + target.Uid : RelativeUrl(page.File, target.File));
                case LinkKind.Type:
                case LinkKind.Member:
                    return CodeLink(link, page, profile, report);
                case LinkKind.File:
                    if (!IsProjectFile(link.Target))
                    {
                        report.Warn($"A link points at {link.Target}, which doesn't exist; it was written as text.", page.File, page.Id);
                        return LinkRewrite.ToText;
                    }

                    return LinkRewrite.To(ProjectFileUrl(link.Target, page, profile, outputPath, copies));
                default:
                    return LinkRewrite.Keep;
            }
        }

        private static LinkRewrite CodeLink(Link link, Page page, ExportProfile profile, ExportResult report)
        {
            Type type;
            MemberInfo member = null;
            if (link.Kind == LinkKind.Type)
            {
                type = ProjectTypes.Find(link.Target);
            }
            else
            {
                member = ProjectTypes.FindMember(link.Target, out type);
            }

            if (type == null || link.Kind == LinkKind.Member && member == null)
            {
                report.Warn($"A link points at {link.Target}, which isn't in the project's code; it was written as text.", page.File, page.Id);
                return LinkRewrite.ToText;
            }

            switch (profile.CodeLinks)
            {
                case CodeLinkStyle.Xref:
                    return LinkRewrite.To("xref:" + DocfxUid(link.Target, type, member));
                case CodeLinkStyle.UrlPattern:
                    return LinkRewrite.To((profile.CodeUrlPattern ?? string.Empty).Replace("{name}", link.Target));
                default:
                    return LinkRewrite.ToText;
            }
        }

        /// <summary>
        /// DocFX's uid of a type or member link's target, as Easy DocFX names them: <c>Global.</c> before a type outside
        /// any namespace, and <c>*</c> after a method or constructor for its overloads' page.
        /// </summary>
        internal static string DocfxUid(string target, Type type, MemberInfo member)
        {
            string uid = string.IsNullOrEmpty(type.Namespace) ? "Global." + target : target;
            return member is MethodBase ? uid + "*" : uid;
        }

        private static bool IsProjectFile(string path) =>
            !string.IsNullOrWhiteSpace(path) && !path.Contains("://") && !Path.IsPathRooted(path) && !path.StartsWith("..", StringComparison.Ordinal)
            && File.Exists(path);

        // Copied files keep their project path inside the media folder, so two with the same name don't clash.
        private static string ProjectFileUrl(string projectPath, Page page, ExportProfile profile, string outputPath, Dictionary<string, string> copies)
        {
            projectPath = projectPath.Replace('\\', '/');
            if (profile.ProjectFiles == ProjectFileHandling.LinkToOriginal)
            {
                string pageFolder = Path.GetDirectoryName(Path.Combine(outputPath, page.File));
                return Normalize(Path.GetRelativePath(pageFolder, Path.GetFullPath(projectPath)));
            }

            string copy = Join(k_MediaFolder, string.Join("/", ExportPath(projectPath).Split('/').Select(SafeName)));
            copies[copy] = projectPath;
            return RelativeUrl(page.File, copy);
        }

        // 5. A toc.yml mirroring the folders: a folder's index page opens its group, other pages are its items.
        private static string Toc(List<Page> pages)
        {
            var text = new StringBuilder();
            WriteToc(string.Empty, 0);
            return text.ToString();

            void WriteToc(string folder, int depth)
            {
                string indent = new string(' ', depth * 2);
                IEnumerable<Page> items = pages.Where(p => Parent(p.File) == folder && Name(p.File) != k_IndexFile);
                IEnumerable<Page> groups = pages.Where(p => Name(p.File) == k_IndexFile && p.File.Contains('/') && Parent(Parent(p.File)) == folder);
                foreach (Page group in groups.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase))
                {
                    text.Append(indent).Append("- name: ").Append(Quote(group.Title)).Append('\n');
                    text.Append(indent).Append("  href: ").Append(Quote(group.File)).Append('\n');
                    text.Append(indent).Append("  items:\n");
                    WriteToc(Parent(group.File), depth + 1);
                }

                foreach (Page item in items.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase))
                {
                    text.Append(indent).Append("- name: ").Append(Quote(item.Title)).Append('\n');
                    text.Append(indent).Append("  href: ").Append(Quote(item.File)).Append('\n');
                }
            }
        }

        // 6. Writes new and changed files, and deletes files the previous export wrote that this one hasn't.
        private static void Commit(string outputPath, Dictionary<string, string> files, Dictionary<string, string> copies, ExportResult report)
        {
            Directory.CreateDirectory(outputPath);
            string manifestPath = Path.Combine(outputPath, MANIFEST_FILE);
            var previous = new HashSet<string>(ReadManifest(manifestPath), StringComparer.OrdinalIgnoreCase);
            var written = new List<string>();
            var utf8 = new UTF8Encoding(false);

            foreach ((string file, string content) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                if (Write(file, utf8.GetBytes(content)))
                {
                    written.Add(file);
                }
            }

            foreach ((string file, string source) in copies.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                if (Write(file, File.ReadAllBytes(source)))
                {
                    written.Add(file);
                }
            }

            var current = new HashSet<string>(written, StringComparer.OrdinalIgnoreCase);
            foreach (string file in previous.Where(f => !current.Contains(f)).OrderBy(f => f, StringComparer.Ordinal))
            {
                string full = Path.GetFullPath(Path.Combine(outputPath, file));
                if (!IsInside(outputPath, full))
                {
                    continue;
                }

                if (File.Exists(full))
                {
                    File.Delete(full);
                    report.AddDeleted(file);
                }

                // Folders the export emptied go too; folders that still hold something, or never held its files, stay.
                for (string folder = Path.GetDirectoryName(full); IsInside(outputPath, folder) && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any(); folder = Path.GetDirectoryName(folder))
                {
                    Directory.Delete(folder);
                }
            }

            File.WriteAllText(manifestPath, JsonUtility.ToJson(new Manifest { Files = written.OrderBy(f => f, StringComparer.Ordinal).ToList() }, true), utf8);

            bool Write(string file, byte[] bytes)
            {
                string full = Path.GetFullPath(Path.Combine(outputPath, file));
                if (!IsInside(outputPath, full))
                {
                    report.Error("Its path leaves the output folder, so it wasn't written.", file);
                    return false;
                }

                if (File.Exists(full))
                {
                    if (!previous.Contains(file))
                    {
                        report.Error("A file the export didn't write is already there, so it was left as it is. Move or rename it, then export again.", file);
                        return false;
                    }

                    if (File.ReadAllBytes(full).AsSpan().SequenceEqual(bytes))
                    {
                        report.AddUnchanged();
                        return true;
                    }
                }

                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, bytes);
                report.AddWritten(file);
                return true;
            }
        }

        /// <summary>The files an export wrote, kept in the output folder so the next one deletes only those.</summary>
        [Serializable]
        private sealed class Manifest
        {
            public List<string> Files = new List<string>();
        }

        private static IEnumerable<string> ReadManifest(string path)
        {
            if (!File.Exists(path))
            {
                return Enumerable.Empty<string>();
            }

            try
            {
                return JsonUtility.FromJson<Manifest>(File.ReadAllText(path))?.Files ?? new List<string>();
            }
            catch (ArgumentException)
            {
                return Enumerable.Empty<string>();
            }
        }

        private static string Body(DocumentationEntry entry, ExportProfile profile)
        {
            var text = new StringBuilder();
            // A page that opens with its own title keeps it rather than getting a second one.
            bool hasTitle = (entry.Markdown ?? string.Empty).TrimStart('\n', '\r', ' ').StartsWith("# ", StringComparison.Ordinal);
            if (profile.NameHeadings && !hasTitle && !string.IsNullOrWhiteSpace(entry.Name))
            {
                text.Append("# ").Append(EscapeLabel(entry.Name)).Append("\n\n");
            }

            return text.Append(Documentation.Page(entry)).ToString();
        }

        private static bool HasContent(DocumentationEntry entry) =>
            !string.IsNullOrWhiteSpace(entry.Markdown) || GeneratedSections.Get(entry.Id).Any(s => !string.IsNullOrWhiteSpace(s.Markdown));

        private static string Uid(DocumentId id) => id.IsAsset ? $"asset.{id.AssetGuid}" : $"asset.{id.AssetGuid}.{id.Key}";

        /// <summary>A project path as it's laid out in the export: without the leading Assets/, and with safe names.</summary>
        private static string ExportPath(string projectPath)
        {
            string path = projectPath.Replace('\\', '/');
            path = path == "Assets" ? string.Empty : path.StartsWith("Assets/", StringComparison.Ordinal) ? path.Substring("Assets/".Length) : path;
            return string.Join("/", path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Select(SafeName));
        }

        /// <summary>A name every file system accepts: no reserved characters, and no dot or space at the end.</summary>
        private static string SafeName(string name)
        {
            var text = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                text.Append(Array.IndexOf(s_IllegalCharacters, c) >= 0 || char.IsControl(c) ? '_' : c);
            }

            string safe = text.ToString().TrimEnd('.', ' ').Trim();
            return safe.Length == 0 ? "_" : safe;
        }

        private static string Unique(string name, HashSet<string> used)
        {
            string unique = name;
            for (int i = 2; !used.Add(unique); i++)
            {
                unique = $"{name}-{i}";
            }

            return unique;
        }

        private static string RelativeUrl(string fromFile, string toFile)
        {
            string[] from = Parent(fromFile).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string[] to = toFile.Split('/');
            int shared = 0;
            while (shared < from.Length && shared < to.Length - 1 && from[shared] == to[shared])
            {
                shared++;
            }

            return string.Join("/", Enumerable.Repeat("..", from.Length - shared).Concat(to.Skip(shared)));
        }

        private static string Parent(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash < 0 ? string.Empty : path.Substring(0, slash);
        }

        private static IEnumerable<string> Parents(string path)
        {
            for (string parent = Parent(path); parent.Length > 0; parent = Parent(parent))
            {
                yield return parent;
            }
        }

        private static string Name(string path) => path.Substring(path.LastIndexOf('/') + 1);

        private static string Join(string folder, string name) => folder.Length == 0 ? name : folder + "/" + name;

        private static string Normalize(string path) => path.Replace('\\', '/').TrimEnd('/');

        private static bool IsInside(string root, string path) => Normalize(path).StartsWith(Normalize(root) + "/", StringComparison.OrdinalIgnoreCase);

        // An underscore inside a word never starts emphasis, so Ghoul_Elite stays as written.
        private static string EscapeLabel(string text)
        {
            text ??= string.Empty;
            var escaped = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool inWord = c == '_' && i > 0 && i < text.Length - 1 && char.IsLetterOrDigit(text[i - 1]) && char.IsLetterOrDigit(text[i + 1]);
                if (c is '\\' or '[' or ']' or '*' or '`' || c == '_' && !inWord)
                {
                    escaped.Append('\\');
                }

                escaped.Append(c);
            }

            return escaped.ToString();
        }

        /// <summary>A YAML string: always double-quoted, so no name is read as YAML syntax.</summary>
        private static string Quote(string value) => "\"" + (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}

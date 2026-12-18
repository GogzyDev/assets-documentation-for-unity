using System.Collections.Generic;
using System.Linq;

namespace AssetsDocumentation
{
    /// <summary>
    /// Validates the documentation without exporting it, for CI and the Unity CLI: what a reader would find broken, and
    /// what needs cleaning up. Shared by <see cref="DocumentationCommandLine.Check"/> and the CLI's check command.
    /// </summary>
    internal static class DocumentationCheck
    {
        /// <summary>
        /// Broken links (to assets, objects, types, members and files) are errors; documentation whose object no longer
        /// exists and out-of-date generated sections are warnings. With a <paramref name="path"/>, only the documentation
        /// of that asset or folder; orphans are always searched project-wide, loading documented scenes and prefabs.
        /// </summary>
        public static List<ExportProblem> Run(string path = null)
        {
            var problems = new List<ExportProblem>();
            IReadOnlyList<DocumentId> ids = Documentation.GetDocumented(path);
            var orphans = new HashSet<DocumentId>(DocumentationStore.FindOrphans());
            foreach (DocumentId id in ids)
            {
                string where = Where(id);
                if (orphans.Contains(id))
                {
                    problems.Add(new ExportProblem(ExportProblemLevel.Warning,
                        "Its object no longer exists. Remove Orphans in the Project Documentation window removes it.", where, id));
                }

                string markdown = Documentation.GetMarkdown(id) ?? string.Empty;
                MarkdownLinks.Rewrite(markdown, (url, isImage) =>
                {
                    if (Link.TryParse(url, out Link link) && !LinkTargets.Exists(link, out string problem))
                    {
                        problems.Add(new ExportProblem(ExportProblemLevel.Error, $"The link to {url} is broken: {problem}.", where, id));
                    }

                    return LinkRewrite.Keep;
                });

                if (!orphans.Contains(id) && Documentation.HasOutOfDateSections(id))
                {
                    problems.Add(new ExportProblem(ExportProblemLevel.Warning,
                        "Its generated sections are out of date. Refresh them, or export, which refreshes them first.", where, id));
                }
            }

            return problems;
        }

        // An asset's path, and an object's name after it: what a reader needs to find the page.
        private static string Where(DocumentId id)
        {
            string path = Documentation.GetAssetPath(id) ?? id.ToString();
            return id.IsAsset ? path : $"{path} > {Documentation.GetName(id)}";
        }
    }
}

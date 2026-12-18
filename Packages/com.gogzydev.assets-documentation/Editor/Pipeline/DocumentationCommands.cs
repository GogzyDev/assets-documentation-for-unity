using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;

namespace AssetsDocumentation
{
    /// <summary>
    /// The Unity CLI's <c>unity command assets-docs …</c> commands, so scripts and agents can read, write, check and
    /// export documentation in an open editor. This assembly compiles only when the project has com.unity.pipeline,
    /// which stays optional; the commands are thin and call the public API, like the editor's windows.
    /// </summary>
    /// <remarks>
    /// A <c>--target</c> is an asset path, an asset path with a hierarchy path after <c>#</c>
    /// (<c>Assets/Level.unity#Door/Hinge</c>), or an <c>asset:</c> link, as <c>list</c> prints them.
    /// </remarks>
    internal static class DocumentationCommands
    {
        private const string k_Group = "assets-docs";

        [CliGroupCommand(k_Group, "Export the documentation as Markdown pages, with the project's export settings.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Export(
            CommandContext cmd,
            [CliArg("output-path", "The folder to write to, relative to the project; the settings' output folder if left out.")] string outputPath = null,
            [CliArg("warnings-as-errors", "Fail when the export has warnings, such as links with no page.")] bool warningsAsErrors = false)
        {
            ExportResult report = DocumentationExporter.Export(outputPath);
            WriteReport(cmd, report);
            bool failed = !report.Succeeded || report.Errors > 0 || warningsAsErrors && report.Warnings > 0;
            if (failed)
            {
                cmd.Log.Error(report.Message);
                return ExitCode.Failed;
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Show the last export's result.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Status(CommandContext cmd)
        {
            ExportResult report = DocumentationExporter.LastResult;
            if (report == null)
            {
                cmd.Log.Error("Nothing has been exported yet; run assets-docs export.");
                return ExitCode.NotFound;
            }

            WriteReport(cmd, report);
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "List documentation whose object no longer exists; with --remove, delete it.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Orphans(CommandContext cmd, [CliArg("remove", "Delete the orphaned documentation instead of listing it.")] bool remove = false)
        {
            var orphans = DocumentationStore.FindOrphans();
            foreach (DocumentId id in orphans)
            {
                cmd.Result.WriteRecord(new { target = id.ToString(), name = Documentation.GetName(id) ?? string.Empty });
            }

            if (remove && orphans.Count > 0)
            {
                foreach (DocumentId id in orphans)
                {
                    Documentation.Remove(id);
                }

                cmd.Log.Info($"Removed {orphans.Count} orphaned documentation entries.");
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Check the documentation without exporting: broken links are errors; orphans and out-of-date sections are warnings.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Check(
            CommandContext cmd,
            [CliArg("path", "Check only the documentation of this asset or folder; everything if left out.")] string path = null,
            [CliArg("warnings-as-errors", "Fail on warnings too.")] bool warningsAsErrors = false)
        {
            if (!ValidPath(cmd, path))
            {
                return ExitCode.NotFound;
            }

            var problems = DocumentationCheck.Run(path);
            foreach (ExportProblem problem in problems)
            {
                cmd.Result.WriteRecord(new { level = problem.Level.ToString(), page = problem.Page ?? string.Empty, id = problem.Id?.ToString() ?? string.Empty, message = problem.Message });
            }

            int errors = problems.Count(p => p.Level == ExportProblemLevel.Error);
            int warnings = problems.Count - errors;
            if (errors > 0 || warningsAsErrors && warnings > 0)
            {
                cmd.Log.Error($"{errors} errors, {warnings} warnings.");
                return ExitCode.Failed;
            }

            cmd.Log.Info($"{errors} errors, {warnings} warnings.");
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "List documented objects, ordered by asset path.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode List(CommandContext cmd, [CliArg("path", "List only the documentation of this asset or folder; everything if left out.")] string path = null)
        {
            if (!ValidPath(cmd, path))
            {
                return ExitCode.NotFound;
            }

            foreach (DocumentId id in Documentation.GetDocumented(path))
            {
                cmd.Result.WriteRecord(new { target = id.ToString(), assetPath = Documentation.GetAssetPath(id) ?? string.Empty, name = Documentation.GetName(id) ?? string.Empty });
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Show an object's documentation: its text and postprocessors.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Show(
            CommandContext cmd,
            [CliArg("target", "The documented object: an asset path, path#Hierarchy/Path or an asset: link.", Required = true)] string target,
            [CliArg("generated", "Include the generated sections, as the page shows them.")] bool generated = false)
        {
            if (!Resolve(cmd, target, out DocumentId id))
            {
                return ExitCode.NotFound;
            }

            if (!Documentation.IsDocumented(id))
            {
                cmd.Log.Error($"{target} isn't documented; assets-docs write documents it.");
                return ExitCode.NotFound;
            }

            cmd.Result.Write(new
            {
                target = id.ToString(),
                assetPath = Documentation.GetAssetPath(id) ?? string.Empty,
                name = Documentation.GetName(id) ?? string.Empty,
                markdown = Documentation.GetMarkdown(id, generated) ?? string.Empty,
                postprocessors = Documentation.GetPostprocessors(id).Select(p => p?.DisplayName ?? "Missing postprocessor").ToArray(),
                outOfDate = Documentation.HasOutOfDateSections(id),
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Replace an object's documentation text, documenting it if needed.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Write(
            CommandContext cmd,
            [CliArg("target", "The object: an asset path, path#Hierarchy/Path or an asset: link.", Required = true)] string target,
            [CliArg("text", "The Markdown to write.")] string text = null,
            [CliArg("file", "A file whose content to write, instead of --text.")] string file = null)
        {
            if (text == null == (file == null))
            {
                cmd.Log.Error("Give either --text or --file.");
                return ExitCode.InvalidUsage;
            }

            if (file != null && !File.Exists(file))
            {
                cmd.Log.Error($"There's no file at {Path.GetFullPath(file)}.");
                return ExitCode.NotFound;
            }

            if (!Resolve(cmd, target, out DocumentId id))
            {
                return ExitCode.NotFound;
            }

            try
            {
                Documentation.SetMarkdown(id, text ?? File.ReadAllText(file));
            }
            catch (ArgumentException exception)
            {
                cmd.Log.Error(exception.Message);
                return ExitCode.Failed;
            }

            cmd.Result.Write(new { target = id.ToString() });
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Remove an object's documentation, with its postprocessors.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Remove(
            CommandContext cmd,
            [CliArg("target", "The documented object: an asset path, path#Hierarchy/Path or an asset: link.", Required = true)] string target)
        {
            if (!Resolve(cmd, target, out DocumentId id))
            {
                return ExitCode.NotFound;
            }

            if (!Documentation.Remove(id))
            {
                cmd.Log.Error($"{target} isn't documented.");
                return ExitCode.NotFound;
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Refresh out-of-date generated sections, of one object's asset or of every documented asset.", Effect = CommandEffect.Idempotent)]
        internal static ExitCode Refresh(
            CommandContext cmd,
            [CliArg("target", "An object whose asset to refresh; every documented asset if left out.")] string target = null,
            [CliArg("force", "Generate the sections again even when they're up to date.")] bool force = false)
        {
            if (target == null)
            {
                Documentation.RefreshGeneratedSections();
                return ExitCode.Success;
            }

            if (!Resolve(cmd, target, out DocumentId id))
            {
                return ExitCode.NotFound;
            }

            Documentation.RefreshGeneratedSections(id, force);
            return ExitCode.Success;
        }

        private static bool Resolve(CommandContext cmd, string target, out DocumentId id)
        {
            if (DocumentTarget.TryResolve(target, out id, out string problem))
            {
                return true;
            }

            cmd.Log.Error(problem);
            return false;
        }

        private static bool ValidPath(CommandContext cmd, string path)
        {
            if (path == null || UnityEditor.AssetDatabase.AssetPathExists(path))
            {
                return true;
            }

            cmd.Log.Error($"There's no asset or folder at {path}. Give a path relative to the project folder, such as Assets/Prefabs.");
            return false;
        }

        private static void WriteReport(CommandContext cmd, ExportResult report)
        {
            cmd.Result.Write(new
            {
                succeeded = report.Succeeded,
                message = report.Message,
                outputFolder = report.OutputFolder,
                finishedAt = report.FinishedAt.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                pages = report.Pages,
                written = report.Written.Count,
                unchanged = report.Unchanged,
                deleted = report.Deleted.Count,
                errors = report.Errors,
                warnings = report.Warnings,
                problems = report.Problems.Select(p => new { level = p.Level.ToString(), page = p.Page ?? string.Empty, message = p.Message }).ToArray(),
            });
        }
    }
}

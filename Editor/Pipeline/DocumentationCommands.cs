using System.Linq;
using Unity.Pipeline.Commands;

namespace AssetsDocumentation
{
    /// <summary>
    /// The Unity CLI's <c>unity command assets-docs …</c> commands, so scripts and agents can export and clean up in an
    /// open editor. This assembly compiles only when the project has com.unity.pipeline, which stays optional; the
    /// commands are thin and call the same code as the editor's buttons and batchmode.
    /// </summary>
    internal static class DocumentationCommands
    {
        private const string k_Group = "assets-docs";

        [CliGroupCommand(k_Group, "Export the documentation as Markdown pages, with the project's export settings.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Export(
            CommandContext cmd,
            [CliArg("output-path", "The folder to write to, relative to the project; the settings' output folder if left out.")] string outputPath = null,
            [CliArg("warnings-as-errors", "Fail when the export has warnings, such as links with no page.")] bool warningsAsErrors = false)
        {
            ExportReport report = Exporter.Run(outputFolder: outputPath);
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
            ExportReport report = ExportReport.Last();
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
                cmd.Result.WriteRecord(new { asset = id.AssetGuid, key = id.Key, name = DocumentationStore.Read(id)?.Name ?? string.Empty });
            }

            if (remove && orphans.Count > 0)
            {
                foreach (DocumentId id in orphans)
                {
                    DocumentationStore.Delete(id);
                }

                cmd.Log.Info($"Removed {orphans.Count} orphaned documentation entries.");
            }

            return ExitCode.Success;
        }

        private static void WriteReport(CommandContext cmd, ExportReport report)
        {
            cmd.Result.Write(new
            {
                succeeded = report.Succeeded,
                message = report.Message,
                outputFolder = report.OutputFolder,
                finishedAt = report.FinishedAt,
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

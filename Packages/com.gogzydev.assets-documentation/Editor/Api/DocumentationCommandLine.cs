using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// The batchmode entry points, for CI and scripts:
    /// <c>Unity -batchmode -projectPath . -executeMethod AssetsDocumentation.DocumentationCommandLine.Export [options]</c>,
    /// or <c>.Check</c> to validate without exporting. Each exits Unity with 0 when all is well, 1 when it fails or finds
    /// errors, and 2 when the command line is wrong, so a CI step fails with it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Export"/> exports with the project's settings; <c>-outputFolder &lt;folder&gt;</c> writes somewhere
    /// else. <see cref="Check"/> reports broken links and links to types or members that no longer exist as errors, and
    /// documentation whose object no longer exists and out-of-date generated sections as warnings.
    /// </para>
    /// <para>
    /// Both take <c>-warningsAsErrors</c>, which fails on warnings too. Other arguments are Unity's and are ignored.
    /// </para>
    /// </remarks>
    public static class DocumentationCommandLine
    {
        /// <summary>The exit code when everything succeeded without errors.</summary>
        public const int EXIT_SUCCEEDED = 0;

        /// <summary>The exit code when the command failed or found errors; the log lists them.</summary>
        public const int EXIT_FAILED = 1;

        /// <summary>The exit code when the command line is wrong, such as an option without its value.</summary>
        public const int EXIT_USAGE = 2;

        /// <summary>
        /// Exports with the options on Unity's command line. In batchmode it then exits Unity with the exit code; in the
        /// editor it only logs the result.
        /// </summary>
        public static void Export() => Exit(RunExport(Environment.GetCommandLineArgs()));

        /// <summary>
        /// Checks the documentation without exporting, with the options on Unity's command line. In batchmode it then
        /// exits Unity with the exit code; in the editor it only logs the result.
        /// </summary>
        public static void Check() => Exit(RunCheck(Environment.GetCommandLineArgs()));

        internal static int RunExport(IReadOnlyList<string> args)
        {
            if (!TryRead(args, out string outputFolder, out bool warningsAsErrors))
            {
                return EXIT_USAGE;
            }

            ExportResult result = Exporter.Run(outputFolder: outputFolder);
            return Report(result.Problems, warningsAsErrors, result.Succeeded, result.Message);
        }

        internal static int RunCheck(IReadOnlyList<string> args)
        {
            if (!TryRead(args, out _, out bool warningsAsErrors))
            {
                return EXIT_USAGE;
            }

            List<ExportProblem> problems = DocumentationCheck.Run();
            return Report(problems, warningsAsErrors, true, $"Checked {Documentation.GetDocumented().Count} documented objects.");
        }

        private static bool TryRead(IReadOnlyList<string> args, out string outputFolder, out bool warningsAsErrors)
        {
            outputFolder = null;
            warningsAsErrors = false;
            for (int i = 0; i < args.Count; i++)
            {
                switch (args[i])
                {
                    case "-outputFolder" when i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal):
                        outputFolder = args[++i];
                        break;
                    case "-outputFolder":
                        Debug.LogError("Assets Documentation: -outputFolder needs a value.");
                        return false;
                    case "-warningsAsErrors":
                        warningsAsErrors = true;
                        break;
                }
            }

            return true;
        }

        private static int Report(IReadOnlyList<ExportProblem> problems, bool warningsAsErrors, bool succeeded, string message)
        {
            int errors = 0;
            int warnings = 0;
            foreach (ExportProblem problem in problems)
            {
                string line = $"Assets Documentation: {problem}";
                if (problem.Level == ExportProblemLevel.Error)
                {
                    errors++;
                    Debug.LogError(line);
                }
                else
                {
                    warnings++;
                    Debug.LogWarning(line);
                }
            }

            bool failed = !succeeded || errors > 0 || warningsAsErrors && warnings > 0;
            string summary = $"Assets Documentation: {message} {errors} errors, {warnings} warnings.";
            if (failed)
            {
                Debug.LogError(summary);
            }
            else
            {
                Debug.Log(summary);
            }

            return failed ? EXIT_FAILED : EXIT_SUCCEEDED;
        }

        private static void Exit(int exitCode)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// The batchmode entry point, for CI and scripts:
    /// <c>Unity -batchmode -projectPath . -executeMethod AssetsDocumentation.ExportCommandLine.Export [options]</c>.
    /// It exports with the project's settings and exits Unity with 0 when the pages are written, 1 when the export
    /// fails or has errors, and 2 when the command line is wrong, so a CI step fails with it.
    /// </summary>
    /// <remarks>
    /// Options: <c>-outputFolder &lt;folder&gt;</c> writes somewhere other than the settings' output folder, and
    /// <c>-warningsAsErrors</c> fails on warnings too, such as links with no page. Other arguments are Unity's and are
    /// ignored.
    /// </remarks>
    public static class ExportCommandLine
    {
        /// <summary>The exit code when the pages were written without errors.</summary>
        public const int EXIT_SUCCEEDED = 0;

        /// <summary>The exit code when the export failed or had errors; the log lists them.</summary>
        public const int EXIT_FAILED = 1;

        /// <summary>The exit code when the command line is wrong, such as an option without its value.</summary>
        public const int EXIT_USAGE = 2;

        /// <summary>
        /// Exports with the options on Unity's command line. In batchmode it then exits Unity with the exit code; in the
        /// editor it only logs the result.
        /// </summary>
        public static void Export()
        {
            int exitCode = Run(Environment.GetCommandLineArgs());
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }

        internal static int Run(IReadOnlyList<string> args)
        {
            string outputFolder = null;
            bool warningsAsErrors = false;
            for (int i = 0; i < args.Count; i++)
            {
                switch (args[i])
                {
                    case "-outputFolder" when i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal):
                        outputFolder = args[++i];
                        break;
                    case "-outputFolder":
                        Debug.LogError("Assets Documentation: -outputFolder needs a value.");
                        return EXIT_USAGE;
                    case "-warningsAsErrors":
                        warningsAsErrors = true;
                        break;
                }
            }

            ExportReport report = Exporter.Run(outputFolder: outputFolder);
            foreach (ExportProblem problem in report.Problems)
            {
                string line = $"Assets Documentation: {problem}";
                if (problem.Level == ExportProblemLevel.Error)
                {
                    Debug.LogError(line);
                }
                else
                {
                    Debug.LogWarning(line);
                }
            }

            bool failed = !report.Succeeded || report.Errors > 0 || warningsAsErrors && report.Warnings > 0;
            string summary = $"Assets Documentation: {report.Message} {report.Errors} errors, {report.Warnings} warnings.";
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
    }
}

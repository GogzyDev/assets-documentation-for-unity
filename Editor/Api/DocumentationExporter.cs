namespace AssetsDocumentation
{
    /// <summary>
    /// Exports the documentation as Markdown pages from code, with the project's settings from Project Settings >
    /// Assets Documentation: for build scripts, CI steps and tools that publish the pages with their own site generator.
    /// </summary>
    /// <remarks>
    /// For batchmode, use <see cref="DocumentationCommandLine.Export"/>, which reads its options from the command line
    /// and exits with a code.
    /// </remarks>
    public static class DocumentationExporter
    {
        /// <summary>The settings' output folder: relative to the project folder, or absolute.</summary>
        public static string OutputFolder => ExportSettings.instance.Export.OutputFolder;

        /// <summary>The last export's result, from this session or an earlier one; null before the first export.</summary>
        public static ExportResult LastResult => ExportResult.Last();

        /// <summary>
        /// Exports the pages and returns what was written. Out-of-date generated sections are refreshed first; nothing is
        /// written unless every page was built, so a failed export leaves the previous one as it was. The result is kept
        /// as <see cref="LastResult"/>.
        /// </summary>
        /// <param name="outputFolder">Where to write instead of <see cref="OutputFolder"/>; null for the settings' folder.</param>
        public static ExportResult Export(string outputFolder = null) => Exporter.Run(outputFolder: outputFolder);
    }
}

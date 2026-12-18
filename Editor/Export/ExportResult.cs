using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>How bad an <see cref="ExportProblem"/> is.</summary>
    public enum ExportProblemLevel
    {
        /// <summary>The pages were written, but something is missing from them, such as a link with no page.</summary>
        Warning = 0,

        /// <summary>Something couldn't be written, or the export stopped.</summary>
        Error = 1,
    }

    /// <summary>One thing the export couldn't do as asked: a link with no page, a failed section, a file not written.</summary>
    [Serializable]
    public sealed class ExportProblem
    {
        [SerializeField] private ExportProblemLevel m_Level;
        [SerializeField] private string m_Message;
        [SerializeField] private string m_Page;
        [SerializeField] private string m_AssetGuid;
        [SerializeField] private string m_Key;

        // For JsonUtility.
        private ExportProblem()
        {
        }

        internal ExportProblem(ExportProblemLevel level, string message, string page = null, DocumentId? id = null)
        {
            m_Level = level;
            m_Message = message;
            m_Page = page;
            m_AssetGuid = id?.AssetGuid;
            m_Key = id?.Key;
        }

        /// <summary>How bad it is.</summary>
        public ExportProblemLevel Level => m_Level;

        /// <summary>What went wrong and how to fix it.</summary>
        public string Message => m_Message;

        /// <summary>The page it's about, relative to the output folder; null for the export as a whole.</summary>
        public string Page => m_Page;

        /// <summary>The documentation it's about, or null for the export as a whole.</summary>
        public DocumentId? Id => !string.IsNullOrEmpty(m_AssetGuid) && DocumentId.TryParse(m_AssetGuid, m_Key, out DocumentId id) ? id : null;

        public override string ToString() => string.IsNullOrEmpty(m_Page) ? m_Message : $"{m_Page}: {m_Message}";
    }

    /// <summary>
    /// What an export did: where it wrote, which files it wrote, left alone and deleted, and what went wrong. The last
    /// one is kept in <c>Library/</c> for the Export Report window, the Unity CLI and
    /// <see cref="DocumentationExporter.LastResult"/>.
    /// </summary>
    [Serializable]
    public sealed class ExportResult
    {
        internal static string LastReportPath { get; set; } = "Library/AssetsDocumentation/LastExport.json";

        [SerializeField] private string m_OutputFolder;
        [SerializeField] private bool m_Succeeded;
        [SerializeField] private string m_Message;
        [SerializeField] private string m_FinishedAt;
        [SerializeField] private int m_Pages;
        [SerializeField] private List<string> m_Written = new List<string>();
        [SerializeField] private int m_Unchanged;
        [SerializeField] private List<string> m_Deleted = new List<string>();
        [SerializeField] private List<ExportProblem> m_Problems = new List<ExportProblem>();

        // For JsonUtility.
        private ExportResult()
        {
        }

        internal ExportResult(string outputFolder) => m_OutputFolder = outputFolder;

        /// <summary>The output folder, as given: relative to the project folder, or absolute.</summary>
        public string OutputFolder => m_OutputFolder;

        /// <summary>Whether the pages were written; false when the export stopped before writing anything.</summary>
        public bool Succeeded => m_Succeeded;

        /// <summary>One line on the outcome.</summary>
        public string Message => m_Message;

        /// <summary>When the export ended, in local time.</summary>
        public DateTime FinishedAt => DateTime.TryParse(m_FinishedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime at) ? at.ToLocalTime() : default;

        /// <summary>How many pages the export has, generated folder pages included.</summary>
        public int Pages => m_Pages;

        /// <summary>Files written because they're new or changed, relative to the output folder.</summary>
        public IReadOnlyList<string> Written => m_Written.AsReadOnly();

        /// <summary>Files already up to date, left untouched so their timestamps don't change.</summary>
        public int Unchanged => m_Unchanged;

        /// <summary>Files the previous export wrote that this one no longer has.</summary>
        public IReadOnlyList<string> Deleted => m_Deleted.AsReadOnly();

        /// <summary>Everything that went wrong, in the order it was found.</summary>
        public IReadOnlyList<ExportProblem> Problems => m_Problems.AsReadOnly();

        /// <summary>How many problems are errors.</summary>
        public int Errors => m_Problems.Count(p => p.Level == ExportProblemLevel.Error);

        /// <summary>How many problems are warnings.</summary>
        public int Warnings => m_Problems.Count(p => p.Level == ExportProblemLevel.Warning);

        internal void Warn(string message, string page = null, DocumentId? id = null) =>
            m_Problems.Add(new ExportProblem(ExportProblemLevel.Warning, message, page, id));

        internal void Error(string message, string page = null, DocumentId? id = null) =>
            m_Problems.Add(new ExportProblem(ExportProblemLevel.Error, message, page, id));

        internal void AddWritten(string file) => m_Written.Add(file);

        internal void AddUnchanged() => m_Unchanged++;

        internal void AddDeleted(string file) => m_Deleted.Add(file);

        internal void Finish(bool succeeded, string message, int pages)
        {
            m_Succeeded = succeeded;
            m_Message = message;
            m_Pages = pages;
            m_FinishedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        }

        /// <summary>Keeps this report as the last one.</summary>
        internal void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastReportPath));
            File.WriteAllText(LastReportPath, JsonUtility.ToJson(this, true));
        }

        /// <summary>The last export's result, or null before the first.</summary>
        internal static ExportResult Last()
        {
            if (!File.Exists(LastReportPath))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<ExportResult>(File.ReadAllText(LastReportPath));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}

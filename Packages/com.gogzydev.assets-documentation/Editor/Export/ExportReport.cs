using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>How bad an <see cref="ExportProblem"/> is.</summary>
    internal enum ExportProblemLevel
    {
        Warning,
        Error,
    }

    /// <summary>One thing the export couldn't do as asked: a link with no page, a failed section, a file not written.</summary>
    [Serializable]
    internal sealed class ExportProblem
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

        public ExportProblem(ExportProblemLevel level, string message, string page = null, DocumentId? id = null)
        {
            m_Level = level;
            m_Message = message;
            m_Page = page;
            m_AssetGuid = id?.AssetGuid;
            m_Key = id?.Key;
        }

        public ExportProblemLevel Level => m_Level;

        public string Message => m_Message;

        /// <summary>The page it's about, relative to the output folder; null for the export as a whole.</summary>
        public string Page => m_Page;

        /// <summary>The documentation it's about, to open or select from the report.</summary>
        public DocumentId? Id => !string.IsNullOrEmpty(m_AssetGuid) && DocumentId.TryParse(m_AssetGuid, m_Key, out DocumentId id) ? id : null;

        public override string ToString() => string.IsNullOrEmpty(m_Page) ? m_Message : $"{m_Page}: {m_Message}";
    }

    /// <summary>
    /// What an export did: where it wrote, which files it wrote, left alone and deleted, and what went wrong. The last
    /// one is kept in <c>Library/</c> for the report window and the Unity CLI's status command.
    /// </summary>
    [Serializable]
    internal sealed class ExportReport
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
        private ExportReport()
        {
        }

        public ExportReport(string outputFolder) => m_OutputFolder = outputFolder;

        /// <summary>The output folder, relative to the project folder when it's inside it.</summary>
        public string OutputFolder => m_OutputFolder;

        /// <summary>Whether the pages were written; false when the export stopped before writing anything.</summary>
        public bool Succeeded => m_Succeeded;

        /// <summary>One line on the outcome.</summary>
        public string Message => m_Message;

        /// <summary>When the export ended, as local time.</summary>
        public string FinishedAt => m_FinishedAt;

        /// <summary>How many pages the export has, generated folder pages included.</summary>
        public int Pages => m_Pages;

        /// <summary>Files written because they're new or changed, relative to the output folder.</summary>
        public IReadOnlyList<string> Written => m_Written;

        /// <summary>Files already up to date, left untouched so their timestamps don't change.</summary>
        public int Unchanged => m_Unchanged;

        /// <summary>Files the previous export wrote that this one no longer has.</summary>
        public IReadOnlyList<string> Deleted => m_Deleted;

        public IReadOnlyList<ExportProblem> Problems => m_Problems;

        public int Errors => m_Problems.Count(p => p.Level == ExportProblemLevel.Error);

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
            m_FinishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        /// <summary>Keeps this report as the last one.</summary>
        internal void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastReportPath));
            File.WriteAllText(LastReportPath, JsonUtility.ToJson(this, true));
        }

        /// <summary>The last export's report, or null before the first.</summary>
        public static ExportReport Last()
        {
            if (!File.Exists(LastReportPath))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<ExportReport>(File.ReadAllText(LastReportPath));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}

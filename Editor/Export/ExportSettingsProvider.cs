using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Project Settings > Assets Documentation: the export's settings beside the Export button and the last result, so
    /// setting up and running an export happens in one place.
    /// </summary>
    internal sealed class ExportSettingsProvider : SettingsProvider
    {
        public const string PATH = "Project/Assets Documentation";

        private SerializedObject m_Settings;
        private HelpBox m_FolderProblem;
        private HelpBox m_FolderNote;
        private HelpBox m_Status;
        private VisualElement m_UrlPattern;

        private ExportSettingsProvider()
            : base(PATH, SettingsScope.Project, new[] { "Documentation", "Export", "DocFX", "Markdown" })
        {
        }

        [SettingsProvider]
        private static SettingsProvider Create() => new ExportSettingsProvider();

        public override void OnActivate(string searchContext, VisualElement rootElement)
        {
            ExportSettings settings = ExportSettings.instance;
            m_Settings = new SerializedObject(settings);
            PackageStyles.Add(rootElement, "Common", "Windows");
            var scroll = new ScrollView().WithClass("ad-grow");
            var page = new VisualElement().WithClass("ad-page");
            scroll.Add(page);
            rootElement.Add(scroll);

            page.Add(new Label("Assets Documentation").WithClass("ad-page__title"));
            page.Add(new Label("Export writes the documentation as Markdown pages for a documentation site, such as one built with DocFX.")
                .WithClass("ad-settings__intro"));

            page.Add(Header("Output"));
            var folderRow = new VisualElement().WithClass("ad-row");
            folderRow.Add(Field("m_OutputFolder").WithClass("ad-grow"));
            folderRow.Add(new Button(BrowseOutputFolder) { text = "Browse…", tooltip = "Choose the output folder." });
            page.Add(folderRow);
            m_FolderProblem = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            page.Add(m_FolderProblem);
            m_FolderNote = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            page.Add(m_FolderNote);
            page.Add(Field("m_IncludeFolders"));
            page.Add(Field("m_ExcludeFolders"));

            page.Add(Header("Links and Files"));
            page.Add(Field("m_AssetLinks"));
            page.Add(Field("m_CodeLinks"));
            m_UrlPattern = Field("m_CodeUrlPattern", "Code URL Pattern");
            page.Add(m_UrlPattern);
            page.Add(Field("m_ProjectFiles"));

            page.Add(Header("Pages"));
            page.Add(Field("m_NameHeadings"));
            page.Add(Field("m_SubObjectPages"));
            page.Add(Field("m_SkipEmptyPages"));
            page.Add(Field("m_FolderIndexDepth"));
            page.Add(Field("m_WriteToc", "Write toc.yml"));

            var buttons = new VisualElement().WithClass("ad-row").WithClass("ad-settings__buttons");
            buttons.Add(new Button(Export) { text = "Export", tooltip = "Write the pages now." }.WithClass("ad-settings__run"));
            buttons.Add(new Button(OpenOutputFolder) { text = "Open Folder", tooltip = "Show the output folder." });
            buttons.Add(new Button(ExportReportWindow.Open) { text = "Report", tooltip = "What the last export wrote, deleted and couldn't do." });
            page.Add(buttons);
            m_Status = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            page.Add(m_Status);

            page.Bind(m_Settings);
            page.TrackSerializedObjectValue(m_Settings, _ =>
            {
                settings.SaveSettings();
                Refresh();
            });
            Refresh();
        }

        private PropertyField Field(string name, string label = null) => new PropertyField(m_Settings.FindProperty("m_Export." + name), label);

        private static Label Header(string text) => new Label(text).WithClass("ad-settings__header");

        private void Refresh()
        {
            ExportProfile profile = ExportSettings.instance.Export;
            bool valid = Exporter.CheckOutputFolder(profile.OutputFolder, out string problem);
            m_FolderProblem.text = problem;
            m_FolderProblem.style.display = valid ? DisplayStyle.None : DisplayStyle.Flex;
            FolderNote? note = valid ? OptionalIntegrations.DescribeOutputFolder?.Invoke(profile.OutputFolder) : null;
            m_FolderNote.style.display = note?.Message == null ? DisplayStyle.None : DisplayStyle.Flex;
            m_FolderNote.text = note?.Message;
            m_FolderNote.messageType = note?.IsWarning == true ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
            m_UrlPattern.style.display = profile.CodeLinks == CodeLinkStyle.UrlPattern ? DisplayStyle.Flex : DisplayStyle.None;

            ExportResult last = ExportResult.Last();
            m_Status.style.display = last == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (last != null)
            {
                m_Status.messageType = !last.Succeeded || last.Errors > 0 ? HelpBoxMessageType.Error : last.Warnings > 0 ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
                string problems = last.Errors + last.Warnings > 0 ? $" {last.Errors} errors, {last.Warnings} warnings; see the report." : string.Empty;
                m_Status.text = $"Last export, {last.FinishedAt:yyyy-MM-dd HH:mm:ss}: {last.Message}{problems}";
            }
        }

        private void Export()
        {
            ExportResult report = Exporter.Run();
            Refresh();
            if (!report.Succeeded || report.Errors + report.Warnings > 0)
            {
                ExportReportWindow.Open();
            }
        }

        private static void BrowseOutputFolder()
        {
            string project = Path.GetFullPath(".").Replace('\\', '/');
            string chosen = EditorUtility.OpenFolderPanel("Output Folder", project, string.Empty)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(chosen))
            {
                return;
            }

            // Inside the project the folder is kept relative to it, so the setting works on every machine.
            string folder = chosen.StartsWith(project + "/") ? chosen.Substring(project.Length + 1) : chosen;
            var settings = new SerializedObject(ExportSettings.instance);
            settings.FindProperty("m_Export.m_OutputFolder").stringValue = folder;
            settings.ApplyModifiedProperties();
            ExportSettings.instance.SaveSettings();
        }

        internal static void OpenOutputFolder()
        {
            string folder = ExportSettings.instance.Export.OutputFolder;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                EditorUtility.DisplayDialog("Open Folder", $"{folder} doesn't exist yet. Export to create it.", "OK");
                return;
            }

            EditorUtility.RevealInFinder(Path.GetFullPath(folder));
        }
    }
}

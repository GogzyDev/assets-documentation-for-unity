using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// The last export's report: what it wrote and deleted, and each problem with the page it's on, so a broken link or
    /// a failed section is one double-click from the documentation to fix.
    /// </summary>
    internal sealed class ExportReportWindow : EditorWindow
    {
        [MenuItem("Window/Assets Documentation/Export Documentation", priority = 20)]
        private static void ExportFromMenu()
        {
            ExportResult report = Exporter.Run();
            Debug.Log($"Assets Documentation: {report.Message}");
            Open();
        }

        [MenuItem("Window/Assets Documentation/Export Report", priority = 21)]
        public static void Open()
        {
            var window = GetWindow<ExportReportWindow>();
            window.titleContent = new GUIContent("Export Report", EditorGUIUtility.IconContent("d_UnityEditor.ConsoleWindow").image);
            window.minSize = new Vector2(420, 220);
            window.Rebuild();
        }

        private void CreateGUI() => Rebuild();

        private void Rebuild()
        {
            rootVisualElement.Clear();
            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            ExportResult report = ExportResult.Last();

            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-window__toolbar");
            toolbar.Add(new Label(report == null ? "No export yet" : $"Export of {report.FinishedAt:yyyy-MM-dd HH:mm:ss}").WithClass("ad-popup__title").WithClass("ad-grow"));
            toolbar.Add(new Button(ExportSettingsProvider.OpenOutputFolder) { text = "Open Folder" });
            toolbar.Add(new Button(() =>
            {
                Exporter.Run();
                Rebuild();
            }) { text = "Export Again" });
            toolbar.Add(new Button(() => SettingsService.OpenProjectSettings(ExportSettingsProvider.PATH)) { text = "Settings" });
            rootVisualElement.Add(toolbar);

            if (report == null)
            {
                rootVisualElement.Add(new Label("Export from Project Settings > Assets Documentation, or Window > Assets Documentation > Export Documentation.").WithClass("ad-empty"));
                return;
            }

            HelpBoxMessageType type = !report.Succeeded || report.Errors > 0 ? HelpBoxMessageType.Error : report.Warnings > 0 ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
            rootVisualElement.Add(new HelpBox($"{report.Message} {report.Errors} errors, {report.Warnings} warnings.", type).WithClass("ad-message"));

            var scroll = new ScrollView().WithClass("ad-grow");
            rootVisualElement.Add(scroll);
            var problems = new Foldout { text = $"Problems ({report.Problems.Count})", value = report.Problems.Count > 0 };
            foreach (ExportProblem problem in report.Problems.OrderByDescending(p => p.Level).ThenBy(p => p.Page))
            {
                problems.Add(ProblemRow(problem));
            }

            scroll.Add(problems);
            scroll.Add(FileList("Written", report.Written));
            scroll.Add(FileList("Deleted", report.Deleted));
        }

        private static VisualElement ProblemRow(ExportProblem problem)
        {
            var row = new VisualElement().WithClass("ad-report__row");
            string icon = problem.Level == ExportProblemLevel.Error ? "console.erroricon.sml" : "console.warnicon.sml";
            row.Add(new Image { image = EditorGUIUtility.IconContent(icon).image }.WithClass("ad-report__icon"));
            var text = new VisualElement().WithClass("ad-grow");
            if (!string.IsNullOrEmpty(problem.Page))
            {
                text.Add(new Label(problem.Page).WithClass("ad-report__page"));
            }

            text.Add(new Label(problem.Message).WithClass("ad-report__message"));
            row.Add(text);

            if (problem.Id is { } id)
            {
                row.tooltip = "Double-click to edit this documentation.";
                row.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.clickCount == 2)
                    {
                        DocumentationEditWindow.Open(id);
                    }
                });
            }

            return row;
        }

        private static Foldout FileList(string title, IReadOnlyList<string> files)
        {
            var list = new Foldout { text = $"{title} ({files.Count})", value = false };
            foreach (string file in files)
            {
                list.Add(new Label(file).WithClass("ad-report__file"));
            }

            return list;
        }
    }
}

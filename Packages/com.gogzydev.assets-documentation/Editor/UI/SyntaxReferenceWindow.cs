using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// A cheat sheet of what documentation can contain: each entry shows what to type beside how it renders, drawn by
    /// the same renderer as the edit window's preview, so the two always agree. Opened with the edit window's help
    /// button, and meant to stay docked beside it while writing.
    /// </summary>
    internal sealed class SyntaxReferenceWindow : EditorWindow
    {
        /// <summary>One entry: its title, what to type, and either the rendered source or, when it can't render here, a description.</summary>
        private readonly struct Entry
        {
            public Entry(string title, string source, string description = null)
            {
                Title = title;
                Source = source;
                Description = description;
            }

            public string Title { get; }

            public string Source { get; }

            /// <summary>Markdown shown instead of the rendered source, for project links whose example targets don't exist.</summary>
            public string Description { get; }
        }

        private static readonly (string Section, Entry[] Entries)[] s_Sections =
        {
            ("Text", new[]
            {
                new Entry("Emphasis", "*italic*, **bold**, ***both***"),
                new Entry("Code and strikethrough", "`inline code`, <s>struck</s>"),
                new Entry("Headings", "# Heading 1\n## Heading 2\n### Heading 3"),
                new Entry("Paragraphs", "A blank line\n\nstarts a new paragraph."),
                new Entry("Same paragraph", "One Enter\njoins the lines."),
                new Entry("Line break", "End a line with a backslash\\\nor with<br>a br tag."),
                new Entry("Extra empty line", "Above\n\n<br>\n\nBelow"),
            }),
            ("Blocks", new[]
            {
                new Entry("Lists", "- Item\n- Item\n  - Nested\n\n1. First\n2. Second"),
                new Entry("Quote", "> Quoted text"),
                new Entry("Code block", "```\nvar answer = 42;\n```"),
                new Entry("Table", "| Name | Value |\n| :--- | ---: |\n| a | 1 |"),
                new Entry("Rule", "Above\n\n---\n\nBelow"),
            }),
            ("Links", new[]
            {
                new Entry("Web page", "[Unity](https://unity.com)"),
                new Entry("Asset or folder", "[Crate](asset:<guid>)", "Selects the asset. Drag it into the text, or **Insert Link**."),
                new Entry("Object in a scene or prefab", "[Lid](asset:<guid>/<fileId>)", "Selects the object, opening its scene if you agree."),
                new Entry("Type", "[Player](type:Game.Player)", "Opens its script."),
                new Entry("Member", "[Jump](member:Game.Player.Jump)", "Opens its script at the member."),
                new Entry("File", "[Guide](file:Docs/guide.md)", "Opens the file; the path is from the project folder."),
            }),
            ("Images", new[]
            {
                new Entry("Image from the project", "![Diagram](Assets/Docs/diagram.png)", "Shows the texture. Images load from the project only, never from the web."),
            }),
            ("HTML", new[]
            {
                new Entry("Text tags", "<b>b</b> <i>i</i> <u>u</u> <mark>mark</mark> H<sub>2</sub>O x<sup>2</sup> <small>small</small>"),
                new Entry("Styled text", "<span style=\"color: orange; font-weight: bold\">orange</span>"),
                new Entry("Box", "<div style=\"border: 1px yellow; border-radius: 4px; padding: 6px\">\n\nMarkdown **inside**.\n\n</div>"),
                new Entry("Fold", "<details>\n<summary>Click to expand</summary>\n\nHidden text.\n\n</details>"),
            }),
        };

        public static void Open()
        {
            var window = GetWindow<SyntaxReferenceWindow>();
            window.titleContent = new GUIContent("Markdown Reference", EditorGUIUtility.IconContent("_Help").image);
            window.minSize = new Vector2(420, 300);
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            var scroll = new ScrollView().WithClass("ad-grow");
            rootVisualElement.Add(scroll);

            foreach ((string section, Entry[] entries) in s_Sections)
            {
                scroll.Add(new Label(section).WithClass("ad-reference__section"));
                foreach (Entry entry in entries)
                {
                    var row = new VisualElement().WithClass("ad-reference__row");
                    var left = new VisualElement().WithClass("ad-reference__column");
                    left.Add(new Label(entry.Title).WithClass("ad-reference__title"));
                    left.Add(new Label(entry.Source) { enableRichText = false, selection = { isSelectable = true } }.WithClass("ad-reference__source"));
                    row.Add(left);
                    VisualElement result = MarkdownRenderer.Render(entry.Description ?? entry.Source, new List<string>());
                    result.AddToClassList("ad-reference__column");
                    row.Add(result);
                    scroll.Add(row);
                }
            }

            string url = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SyntaxReferenceWindow).Assembly)?.documentationUrl;
            if (!string.IsNullOrEmpty(url))
            {
                scroll.Add(new Button(() => Application.OpenURL(url)) { text = "Open the Manual" }.WithClass("ad-reference__manual"));
            }
        }
    }
}

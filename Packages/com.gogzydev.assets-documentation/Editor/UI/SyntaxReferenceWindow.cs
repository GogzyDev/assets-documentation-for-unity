using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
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

        private readonly List<(VisualElement Header, List<(VisualElement Card, string Text)> Cards)> m_Sections =
            new List<(VisualElement, List<(VisualElement, string)>)>();

        private ScrollView m_Scroll;
        private Label m_NoMatches;

        public static void Open()
        {
            var window = GetWindow<SyntaxReferenceWindow>();
            window.titleContent = new GUIContent("Markdown Reference", EditorGUIUtility.IconContent("_Help").image);
            window.minSize = new Vector2(360, 300);
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            rootVisualElement.AddToClassList("ad-reference");

            var toolbar = new Toolbar().WithClass("ad-reference__toolbar");
            var search = new ToolbarSearchField().WithClass("ad-reference__search");
            search.RegisterValueChangedCallback(evt => Filter(evt.newValue));
            toolbar.Add(search);
            toolbar.Add(new ToolbarSpacer { flex = true });
            rootVisualElement.Add(toolbar);

            m_Scroll = new ScrollView().WithClass("ad-grow").WithClass("ad-reference__scroll");
            rootVisualElement.Add(m_Scroll);
            m_NoMatches = new Label("Nothing matches.").WithClass("ad-empty");
            m_NoMatches.style.display = DisplayStyle.None;
            m_Scroll.Add(m_NoMatches);

            foreach ((string section, Entry[] entries) in s_Sections)
            {
                var header = new Label(section).WithClass("ad-reference__section");
                m_Scroll.Add(header);
                toolbar.Add(new ToolbarButton(() => m_Scroll.ScrollTo(header)) { text = section, tooltip = $"Go to {section}" }.WithClass("ad-reference__jump"));

                var cards = new List<(VisualElement, string)>();
                foreach (Entry entry in entries)
                {
                    VisualElement card = MakeCard(entry);
                    m_Scroll.Add(card);
                    cards.Add((card, section + "\n" + entry.Title + "\n" + entry.Source));
                }

                m_Sections.Add((header, cards));
            }

            string url = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SyntaxReferenceWindow).Assembly)?.documentationUrl;
            if (!string.IsNullOrEmpty(url))
            {
                m_Scroll.Add(new Button(() => Application.OpenURL(url)) { text = "Open the Manual" }.WithClass("ad-reference__manual"));
            }

            // Side by side when there's room for both, one above the other when there isn't.
            rootVisualElement.RegisterCallback<GeometryChangedEvent>(evt => rootVisualElement.EnableInClassList("ad-reference--narrow", evt.newRect.width < 520));
        }

        private static VisualElement MakeCard(Entry entry)
        {
            var card = new VisualElement().WithClass("ad-reference__card");

            var title = new VisualElement().WithClass("ad-reference__card-header");
            title.Add(new Label(entry.Title).WithClass("ad-reference__title"));
            var copy = new Button { text = "Copy", tooltip = "Copy the Markdown" }.WithClass("ad-reference__copy");
            copy.clicked += () =>
            {
                EditorGUIUtility.systemCopyBuffer = entry.Source;
                copy.text = "Copied";
                copy.schedule.Execute(() => copy.text = "Copy").ExecuteLater(1200);
            };
            title.Add(copy);
            card.Add(title);

            var body = new VisualElement().WithClass("ad-reference__body");
            var source = new Label(entry.Source) { enableRichText = false, selection = { isSelectable = true } }.WithClass("ad-reference__source");
            body.Add(source);
            VisualElement result = MarkdownRenderer.Render(entry.Description ?? entry.Source, new List<string>());
            result.AddToClassList("ad-reference__result");
            body.Add(result);
            card.Add(body);
            return card;
        }

        // Every word must appear in an entry's section, title or Markdown; a section without matches hides its heading too.
        private void Filter(string text)
        {
            string[] words = (text ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            bool any = false;
            foreach ((VisualElement header, List<(VisualElement Card, string Text)> cards) in m_Sections)
            {
                bool sectionShown = false;
                foreach ((VisualElement card, string searched) in cards)
                {
                    bool shown = words.All(word => searched.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0);
                    card.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                    sectionShown |= shown;
                }

                header.style.display = sectionShown ? DisplayStyle.Flex : DisplayStyle.None;
                any |= sectionShown;
            }

            m_NoMatches.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}

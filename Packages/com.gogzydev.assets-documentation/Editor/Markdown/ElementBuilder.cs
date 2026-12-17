using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Builds the UI Toolkit elements of a rendered page as <see cref="MarkdownRenderer"/> walks the document: text
    /// runs become rich text labels, and HTML tags become rich text (inline tags) or styled elements (block tags).
    /// </summary>
    /// <remarks>
    /// CommonMark ends an HTML block at a blank line, so a <c>&lt;div&gt;</c> wrapping Markdown arrives as two HTML
    /// blocks with Markdown between them. A block tag therefore stays open across Markdown blocks until its closing tag,
    /// and Markdown rendered meanwhile goes inside it. Markdown containers (list items, quotes, table cells) are a
    /// boundary: an HTML tag can't be closed outside the container it was opened in.
    /// <para>
    /// Anything outside the supported subset shows as its literal text and is reported in the problems list, so a page
    /// never loses content silently.
    /// </para>
    /// </remarks>
    internal sealed class ElementBuilder
    {
        private static readonly HashSet<string> s_InlineTags = new HashSet<string>
        {
            "span", "b", "strong", "i", "em", "u", "s", "del", "mark", "sub", "sup", "small", "code", "a", "br", "img",
        };

        private static readonly HashSet<string> s_BlockTags = new HashSet<string> { "div", "p", "details", "summary" };
        private static readonly Regex s_Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        // Tag is null for a Markdown container, the boundary HTML tags can't close across.
        private readonly Stack<(VisualElement Element, string Tag)> m_Frames = new Stack<(VisualElement, string)>();
        private readonly List<(string Tag, string Close)> m_OpenInlineTags = new List<(string, string)>();
        private readonly StringBuilder m_Run = new StringBuilder();
        private readonly List<string> m_Problems;
        private string m_RunClass;
        private Foldout m_Summary;

        public ElementBuilder(VisualElement root, List<string> problems)
        {
            m_Frames.Push((root, null));
            m_Problems = problems;
        }

        private VisualElement Parent => m_Frames.Peek().Element;

        /// <summary>Starts a text run that becomes a label with the USS class <paramref name="className"/>.</summary>
        public void BeginRun(string className)
        {
            FlushRun();
            m_RunClass = className;
        }

        public void AppendRichText(string richText) => m_Run.Append(richText);

        public void AppendText(string text) => m_Run.Append(RichText.Escape(text));

        public void BeginLink(string url) => m_Run.Append(LinkOpen(url));

        public void EndLink() => m_Run.Append(RichText.LINK_CLOSE);

        // A link to a project target that no longer exists shows as broken and is reported.
        private string LinkOpen(string url)
        {
            bool broken = Link.TryParse(url, out Link link) && !LinkTargets.Exists(link, out string problem) && Report(problem);
            return RichText.LinkOpen(url, broken);

            bool Report(string why)
            {
                m_Problems.Add($"The link {url} is broken: {why}.");
                return true;
            }
        }

        /// <summary>Ends the current text run, adding its label. Inline tags never span runs: open ones are closed.</summary>
        public void FlushRun()
        {
            for (int i = m_OpenInlineTags.Count - 1; i >= 0; i--)
            {
                m_Run.Append(m_OpenInlineTags[i].Close);
            }

            m_OpenInlineTags.Clear();
            string text = m_Run.ToString().Trim();
            m_Run.Clear();
            if (RichText.IsBlank(text))
            {
                return;
            }

            if (m_Summary != null)
            {
                m_Summary.text += text;
                return;
            }

            Parent.Add(new Label(text) { enableRichText = true }.WithClass(m_RunClass ?? "md-paragraph"));
        }

        /// <summary>Adds a finished element, such as a code block or a rule, to the current container.</summary>
        public void Add(VisualElement element)
        {
            FlushRun();
            Parent.Add(element);
        }

        /// <summary>Adds a Markdown container and renders into it until <see cref="Pop"/>.</summary>
        public void Push(VisualElement container)
        {
            Add(container);
            m_Frames.Push((container, null));
        }

        /// <summary>Ends <paramref name="container"/>, and any HTML block tag still open inside it.</summary>
        public void Pop(VisualElement container)
        {
            FlushRun();
            while (m_Frames.Count > 1)
            {
                (VisualElement element, string tag) = m_Frames.Pop();
                if (element == container)
                {
                    return;
                }

                ReportUnclosed(tag);
            }
        }

        /// <summary>Ends the page: closes anything still open.</summary>
        public void End()
        {
            FlushRun();
            while (m_Frames.Count > 1)
            {
                ReportUnclosed(m_Frames.Pop().Tag);
            }
        }

        /// <summary>
        /// Handles one HTML token. <paramref name="inText"/> is true inside a paragraph or heading, where only inline
        /// tags can apply.
        /// </summary>
        public void Add(HtmlToken token, bool inText)
        {
            switch (token.Kind)
            {
                case HtmlTokenKind.Comment:
                    return;
                case HtmlTokenKind.Text:
                    // Markdig has already decoded entities in paragraph text; HTML blocks arrive raw.
                    AppendText(inText ? token.Raw : s_Whitespace.Replace(WebUtility.HtmlDecode(token.Raw), " "));
                    return;
            }

            if (token.Name == "br" && !inText && RichText.IsBlank(m_Run.ToString()))
            {
                // A <br> with nothing before it in an HTML block is an empty line, the usual way to add space.
                Add(new VisualElement().WithClass("md-blank-line"));
            }
            else if (s_InlineTags.Contains(token.Name))
            {
                AddInline(token);
            }
            else if (s_BlockTags.Contains(token.Name) && !inText)
            {
                AddBlock(token);
            }
            else
            {
                if (s_BlockTags.Contains(token.Name))
                {
                    m_Problems.Add($"<{token.Name}> inside a line of text shows as text. Put it on a line of its own.");
                }
                else if (token.Kind == HtmlTokenKind.Open)
                {
                    m_Problems.Add($"<{token.Name}> isn't supported, so it shows as text.");
                }

                AppendText(token.Raw);
            }
        }

        /// <summary>
        /// Adds an image. Only textures in the project load: the documentation never downloads anything, so a URL or a
        /// path that isn't a texture shows the alt text instead. An image is a block, so it splits a paragraph.
        /// </summary>
        public void AddImage(string source, string alt, string width, string height, string style)
        {
            bool inProject = !string.IsNullOrEmpty(source) && (source.StartsWith("Assets/") || source.StartsWith("Packages/"));
            Texture2D texture = inProject ? AssetDatabase.LoadAssetAtPath<Texture2D>(source) : null;
            if (texture == null)
            {
                m_Problems.Add($"The image '{source}' isn't a texture in the project, so its alt text shows instead. " +
                    "Use a project path such as Assets/Images/diagram.png.");
                AppendText($"[{(string.IsNullOrEmpty(alt) ? source : alt)}]");
                return;
            }

            var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, tooltip = alt }.WithClass("md-image");
            bool hasWidth = CssStyles.TryLength(width, out StyleLength imageWidth);
            bool hasHeight = CssStyles.TryLength(height, out StyleLength imageHeight);
            image.style.width = hasWidth ? imageWidth : texture.width;
            image.style.height = hasHeight ? imageHeight
                : hasWidth && imageWidth.value.unit == LengthUnit.Pixel ? imageWidth.value.value * texture.height / texture.width
                : texture.height;
            CssStyles.ApplyToElement(image, "img", style, m_Problems);
            Add(image);
        }

        private void AddInline(HtmlToken token)
        {
            if (token.Name == "br")
            {
                m_Run.Append('\n');
                return;
            }

            if (token.Name == "img")
            {
                if (token.Kind == HtmlTokenKind.Open)
                {
                    AddImage(token.Attribute("src"), token.Attribute("alt"), token.Attribute("width"), token.Attribute("height"), token.Attribute("style"));
                }

                return;
            }

            if (token.Kind == HtmlTokenKind.Close)
            {
                CloseInline(token);
                return;
            }

            (string open, string close) = token.Name switch
            {
                "b" or "strong" => ("<b>", "</b>"),
                "i" or "em" => ("<i>", "</i>"),
                "u" => ("<u>", "</u>"),
                "s" or "del" => ("<s>", "</s>"),
                "mark" => (RichText.MarkOpen, "</mark>"),
                "sub" => ("<sub>", "</sub>"),
                "sup" => ("<sup>", "</sup>"),
                "small" => ("<size=80%>", "</size>"),
                "code" => (RichText.CodeOpen, RichText.CODE_CLOSE),
                "a" => (LinkOpen(token.Attribute("href")), RichText.LINK_CLOSE),
                _ => (string.Empty, string.Empty),
            };

            (string styleOpen, string styleClose) = CssStyles.ToRichText(token.Name, token.Attribute("style"), m_Problems);
            m_Run.Append(open).Append(styleOpen);
            if (token.SelfClosing)
            {
                m_Run.Append(styleClose).Append(close);
                return;
            }

            m_OpenInlineTags.Add((token.Name, styleClose + close));
        }

        private void CloseInline(HtmlToken token)
        {
            int index = m_OpenInlineTags.FindLastIndex(open => open.Tag == token.Name);
            if (index < 0)
            {
                m_Problems.Add($"</{token.Name}> has no matching <{token.Name}>, so it shows as text.");
                AppendText(token.Raw);
                return;
            }

            for (int i = m_OpenInlineTags.Count - 1; i >= index; i--)
            {
                m_Run.Append(m_OpenInlineTags[i].Close);
            }

            m_OpenInlineTags.RemoveRange(index, m_OpenInlineTags.Count - index);
        }

        private void AddBlock(HtmlToken token)
        {
            FlushRun();
            if (token.Kind == HtmlTokenKind.Close)
            {
                CloseBlock(token);
                return;
            }

            switch (token.Name)
            {
                case "summary":
                    if (Parent is Foldout details)
                    {
                        details.text = string.Empty;
                        m_Summary = details;
                    }
                    else
                    {
                        m_Problems.Add("<summary> only works as the first thing inside <details>, so it's ignored.");
                    }

                    return;
                case "details":
                    var foldout = new Foldout { text = "Details", value = token.Attributes.ContainsKey("open") }.WithClass("md-details");
                    OpenBlock(foldout, token);
                    return;
                default:
                    OpenBlock(new VisualElement().WithClass("md-html-" + token.Name), token);
                    return;
            }
        }

        private void OpenBlock(VisualElement element, HtmlToken token)
        {
            CssStyles.ApplyToElement(element, token.Name, token.Attribute("style"), m_Problems);
            Parent.Add(element);
            if (!token.SelfClosing)
            {
                m_Frames.Push((element, token.Name));
            }
        }

        private void CloseBlock(HtmlToken token)
        {
            if (token.Name == "summary")
            {
                m_Summary = null;
                return;
            }

            // Only tags opened since the nearest Markdown container can close.
            List<string> closable = m_Frames.TakeWhile(frame => frame.Tag != null).Select(frame => frame.Tag).ToList();
            if (!closable.Contains(token.Name))
            {
                m_Problems.Add($"</{token.Name}> has no matching <{token.Name}>, so it shows as text.");
                AppendText(token.Raw);
                return;
            }

            while (m_Frames.Peek().Tag != token.Name)
            {
                ReportUnclosed(m_Frames.Pop().Tag);
            }

            m_Frames.Pop();
        }

        private void ReportUnclosed(string tag)
        {
            if (tag != null)
            {
                m_Problems.Add($"<{tag}> isn't closed. Add </{tag}> where it should end.");
            }
        }
    }
}

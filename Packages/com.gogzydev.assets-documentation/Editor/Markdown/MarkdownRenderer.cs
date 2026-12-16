using System;
using System.Collections.Generic;
using System.Text;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace AssetsDocumentation
{
    /// <summary>
    /// Renders Markdown to UI Toolkit elements, so documentation reads in the editor the way it does on a site.
    /// </summary>
    /// <remarks>
    /// Supports what documentation needs: headings, paragraphs, emphasis, inline code, links, images from the project,
    /// lists, quotes, pipe tables, code blocks, rules and line breaks, plus a subset of inline HTML
    /// (<see cref="ElementBuilder"/>). The set is fixed rather than extensible: a renderer per Markdig type, dispatched
    /// here. Styling lives in <c>Markdown.uss</c> and follows the Editor skin.
    /// </remarks>
    internal static class MarkdownRenderer
    {
        private const string k_LinkHoverClass = "md-link-hover";

        private static readonly MarkdownPipeline s_Pipeline = new MarkdownPipelineBuilder().UsePipeTables().Build();

        /// <summary>
        /// Raised when a link that isn't a web address is clicked. Web addresses open in the browser.
        /// </summary>
        public static event Action<string> LinkClicked;

        /// <summary>
        /// Renders <paramref name="markdown"/>. Anything that renders differently from what was written (an unsupported
        /// tag or style, an image that isn't in the project) is added to <paramref name="problems"/>.
        /// </summary>
        public static VisualElement Render(string markdown, List<string> problems = null)
        {
            VisualElement root = new VisualElement().WithClass("md-root");
            PackageStyles.Add(root, "Markdown");
            root.RegisterCallback<PointerUpLinkTagEvent>(OnLinkClicked);
            root.RegisterCallback<PointerOverLinkTagEvent>(evt => (evt.target as VisualElement)?.AddToClassList(k_LinkHoverClass));
            root.RegisterCallback<PointerOutLinkTagEvent>(evt => (evt.target as VisualElement)?.RemoveFromClassList(k_LinkHoverClass));

            var builder = new ElementBuilder(root, problems ?? new List<string>());
            if (!string.IsNullOrWhiteSpace(markdown))
            {
                foreach (Block block in Markdig.Markdown.Parse(markdown, s_Pipeline))
                {
                    RenderBlock(block, builder, false);
                }
            }

            builder.End();
            return root;
        }

        private static void OnLinkClicked(PointerUpLinkTagEvent evt)
        {
            string url = evt.linkID;
            if (string.IsNullOrEmpty(url))
            {
                return;
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                Application.OpenURL(url);
                return;
            }

            LinkClicked?.Invoke(url);
        }

        // Tight: a paragraph in a list item or table cell, rendered without paragraph spacing.
        private static void RenderBlock(Block block, ElementBuilder builder, bool tight)
        {
            switch (block)
            {
                case HtmlBlock html:
                    builder.BeginRun("md-html");
                    foreach (HtmlToken token in HtmlTokenizer.Tokenize(html.Lines.ToString()))
                    {
                        builder.Add(token, false);
                    }

                    builder.FlushRun();
                    break;
                case HeadingBlock heading:
                    builder.BeginRun("md-heading-" + heading.Level);
                    RenderInlines(heading.Inline, builder);
                    builder.FlushRun();
                    break;
                case ParagraphBlock paragraph:
                    builder.BeginRun(tight ? "md-tight" : "md-paragraph");
                    RenderInlines(paragraph.Inline, builder);
                    builder.FlushRun();
                    break;
                case ListBlock list:
                    RenderList(list, builder);
                    break;
                case QuoteBlock quote:
                    RenderChildren(quote, new VisualElement().WithClass("md-quote"), builder, false);
                    break;
                case Table table:
                    RenderTable(table, builder);
                    break;
                case CodeBlock code:
                    var codeBlock = new VisualElement().WithClass("md-code-block");
                    codeBlock.Add(new Label(code.Lines.ToString().TrimEnd()) { enableRichText = false }.WithClass("md-code-block__text"));
                    builder.Add(codeBlock);
                    break;
                case ThematicBreakBlock:
                    builder.Add(new VisualElement().WithClass("md-rule"));
                    break;
                case LinkReferenceDefinitionGroup:
                    break;
                case ContainerBlock container:
                    foreach (Block child in container)
                    {
                        RenderBlock(child, builder, tight);
                    }

                    break;
            }
        }

        private static void RenderChildren(ContainerBlock blocks, VisualElement container, ElementBuilder builder, bool tight)
        {
            builder.Push(container);
            foreach (Block child in blocks)
            {
                RenderBlock(child, builder, tight);
            }

            builder.Pop(container);
        }

        private static void RenderList(ListBlock list, ElementBuilder builder)
        {
            VisualElement listElement = new VisualElement().WithClass("md-list");
            builder.Push(listElement);
            int number = list.IsOrdered && int.TryParse(list.OrderedStart, out int start) ? start : 1;
            foreach (Block block in list)
            {
                if (block is not ListItemBlock item)
                {
                    continue;
                }

                VisualElement row = new VisualElement().WithClass("md-list-item");
                builder.Push(row);
                row.Add(new Label(list.IsOrdered ? $"{number++}{list.OrderedDelimiter}" : "•").WithClass("md-list-item__marker"));
                RenderChildren(item, new VisualElement().WithClass("md-list-item__content"), builder, !list.IsLoose);
                builder.Pop(row);
            }

            builder.Pop(listElement);
        }

        private static void RenderTable(Table table, ElementBuilder builder)
        {
            VisualElement tableElement = new VisualElement().WithClass("md-table");
            builder.Push(tableElement);
            foreach (Block rowBlock in table)
            {
                if (rowBlock is not TableRow row)
                {
                    continue;
                }

                VisualElement rowElement = new VisualElement().WithClass(row.IsHeader ? "md-table-header" : "md-table-row");
                builder.Push(rowElement);
                int column = 0;
                foreach (Block cellBlock in row)
                {
                    if (cellBlock is TableCell cell)
                    {
                        VisualElement cellElement = new VisualElement().WithClass("md-table-cell");
                        TableColumnAlign? align = column < table.ColumnDefinitions.Count ? table.ColumnDefinitions[column].Alignment : null;
                        if (align is TableColumnAlign.Center or TableColumnAlign.Right)
                        {
                            cellElement.AddToClassList(align == TableColumnAlign.Center ? "md-table-cell--center" : "md-table-cell--right");
                        }

                        RenderChildren(cell, cellElement, builder, true);
                    }

                    column++;
                }

                builder.Pop(rowElement);
            }

            builder.Pop(tableElement);
        }

        private static void RenderInlines(ContainerInline inlines, ElementBuilder builder)
        {
            if (inlines == null)
            {
                return;
            }

            foreach (Inline inline in inlines)
            {
                RenderInline(inline, builder);
            }
        }

        private static void RenderInline(Inline inline, ElementBuilder builder)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    builder.AppendText(literal.Content.ToString());
                    break;
                case EmphasisInline emphasis:
                    string tag = emphasis.DelimiterCount >= 2 ? "b" : "i";
                    builder.AppendRichText($"<{tag}>");
                    RenderInlines(emphasis, builder);
                    builder.AppendRichText($"</{tag}>");
                    break;
                case CodeInline code:
                    builder.AppendRichText(RichText.CodeOpen);
                    builder.AppendText(code.Content);
                    builder.AppendRichText(RichText.CODE_CLOSE);
                    break;
                case LineBreakInline lineBreak:
                    builder.AppendRichText(lineBreak.IsHard ? "\n" : " ");
                    break;
                case HtmlEntityInline entity:
                    builder.AppendText(entity.Transcoded.ToString());
                    break;
                case LinkInline { IsImage: true } image:
                    builder.AddImage(image.Url, PlainText(image), null, null, null);
                    break;
                case LinkInline link:
                    builder.BeginLink(link.Url);
                    RenderInlines(link, builder);
                    builder.EndLink();
                    break;
                case AutolinkInline autolink:
                    builder.BeginLink(autolink.IsEmail ? "mailto:" + autolink.Url : autolink.Url);
                    builder.AppendText(autolink.Url);
                    builder.EndLink();
                    break;
                case HtmlInline html:
                    foreach (HtmlToken token in HtmlTokenizer.Tokenize(html.Tag))
                    {
                        builder.Add(token, true);
                    }

                    break;
                case ContainerInline container:
                    RenderInlines(container, builder);
                    break;
            }
        }

        private static string PlainText(ContainerInline inlines)
        {
            var text = new StringBuilder();
            foreach (LiteralInline literal in inlines.Descendants<LiteralInline>())
            {
                text.Append(literal.Content.ToString());
            }

            return text.ToString();
        }
    }
}

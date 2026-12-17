using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AssetsDocumentation
{
    /// <summary>What becomes of one link or image source in <see cref="MarkdownLinks.Rewrite"/>.</summary>
    internal readonly struct LinkRewrite
    {
        private LinkRewrite(string url, bool plainText)
        {
            Url = url;
            PlainText = plainText;
        }

        /// <summary>The new URL; null keeps the link as it is.</summary>
        public string Url { get; }

        /// <summary>Whether the link becomes its text alone.</summary>
        public bool PlainText { get; }

        public static LinkRewrite Keep => default;

        public static LinkRewrite To(string url) => new LinkRewrite(url, false);

        public static LinkRewrite ToText => new LinkRewrite(null, true);
    }

    /// <summary>
    /// Rewrites the links and image sources in Markdown, leaving every other character as written: the export turns
    /// the stored <c>asset:</c>, <c>type:</c>, <c>member:</c> and <c>file:</c> links into the site's, and project
    /// image paths into the copies' paths.
    /// </summary>
    /// <remarks>
    /// Links are found by parsing, so text that only looks like a link, in code for example, stays. Links in HTML
    /// (<c>href</c> and <c>src</c> attributes) have their URL rewritten; one that should become plain text keeps its URL,
    /// since the tag around it would still be there.
    /// </remarks>
    internal static class MarkdownLinks
    {
        private static readonly MarkdownPipeline s_Pipeline = new MarkdownPipelineBuilder().UsePipeTables().UsePreciseSourceLocation().Build();

        private static readonly Regex s_HtmlUrl = new Regex(@"\b(?:href|src)\s*=\s*(?:""(?<url>[^""]*)""|'(?<url>[^']*)')", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// The Markdown with each link's URL passed to <paramref name="rewrite"/>, which also learns whether it's an
        /// image, and replaced as it says.
        /// </summary>
        public static string Rewrite(string markdown, Func<string, bool, LinkRewrite> rewrite)
        {
            if (string.IsNullOrEmpty(markdown))
            {
                return markdown;
            }

            // Edits are collected first and applied from the end, so earlier positions stay valid.
            var edits = new List<(int Start, int Length, string Text)>();
            MarkdownDocument document = Markdown.Parse(markdown, s_Pipeline);
            foreach (LinkInline link in document.Descendants<LinkInline>())
            {
                if (link.IsAutoLink || link.UrlSpan.IsEmpty || link.Url == null)
                {
                    continue;
                }

                LinkRewrite result = rewrite(link.Url, link.IsImage);
                if (result.PlainText)
                {
                    string label = link.LabelSpan.IsEmpty ? string.Empty : markdown.Substring(link.LabelSpan.Start, link.LabelSpan.Length);
                    edits.Add((link.Span.Start, link.Span.Length, label));
                }
                else if (result.Url != null)
                {
                    edits.Add((link.UrlSpan.Start, link.UrlSpan.Length, Destination(result.Url)));
                }
            }

            foreach (MarkdownObject html in document.Descendants().Where(o => o is HtmlBlock || o is HtmlInline))
            {
                string source = markdown.Substring(html.Span.Start, html.Span.Length);
                foreach (Match match in s_HtmlUrl.Matches(source))
                {
                    Group url = match.Groups["url"];
                    // A src attribute loads a file, as an image does; an href links.
                    bool isSource = match.Value.StartsWith("src", StringComparison.OrdinalIgnoreCase);
                    LinkRewrite result = rewrite(System.Net.WebUtility.HtmlDecode(url.Value), isSource);
                    if (result.Url != null)
                    {
                        edits.Add((html.Span.Start + url.Index, url.Length, System.Net.WebUtility.HtmlEncode(result.Url)));
                    }
                }
            }

            var text = new StringBuilder(markdown);
            foreach ((int start, int length, string replacement) in edits.OrderByDescending(e => e.Start))
            {
                text.Remove(start, length).Insert(start, replacement);
            }

            return text.ToString();
        }

        /// <summary>A URL as a link destination: characters Markdown would misread are percent-encoded.</summary>
        public static string Destination(string url)
        {
            var text = new StringBuilder(url.Length);
            foreach (char c in url)
            {
                switch (c)
                {
                    case ' ':
                        text.Append("%20");
                        break;
                    case '(':
                        text.Append("%28");
                        break;
                    case ')':
                        text.Append("%29");
                        break;
                    case '<':
                        text.Append("%3C");
                        break;
                    case '>':
                        text.Append("%3E");
                        break;
                    default:
                        text.Append(c);
                        break;
                }
            }

            return text.ToString();
        }
    }
}

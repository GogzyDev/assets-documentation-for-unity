using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Renders the pages in Assets/TestFixtures/Rendering: every supported element renders as its element, and
    /// anything unsupported shows as written and is reported.
    /// </summary>
    internal sealed class MarkdownRendererTests
    {
        private const string k_Fixtures = "Assets/TestFixtures/Rendering/";

        [Test]
        public void FixturePage_RendersEverySupportedElement()
        {
            var problems = new List<string>();
            VisualElement page = MarkdownRenderer.Render(File.ReadAllText(k_Fixtures + "AllElements.md"), problems);

            Assert.That(problems, Is.Empty);
            string[] classes =
            {
                "md-heading-1", "md-heading-2", "md-heading-3", "md-heading-4", "md-heading-5", "md-heading-6",
                "md-paragraph", "md-tight", "md-list", "md-quote", "md-table-header", "md-table-cell--center",
                "md-table-cell--right", "md-code-block", "md-rule", "md-details", "md-html-div", "md-html-p", "md-blank-line",
            };
            Assert.That(classes.Where(name => page.Q(className: name) == null), Is.Empty, "Missing elements");

            List<string> text = VisibleText(page);
            Assert.That(text, Has.Some.Contains("a < b, and so does <3."), "A less-than sign is text");
            Assert.That(text, Has.Some.EqualTo("3.").And.Some.EqualTo("4."), "An ordered list keeps its start");
            Assert.That(text, Has.Some.EqualTo("var answer = 42; // <b>not bold</b>"), "Code shows as written");
            Assert.That(page.Query<Label>().ToList(), Has.Some.Matches<Label>(label => label.text.Contains("<link=\"https://example.com\">")));

            List<Image> images = page.Query<Image>(className: "md-image").ToList();
            Assert.That(images.Select(image => image.style.width.value.value), Is.EqualTo(new[] { 16f, 32f }), "Images keep their size or the width set");
            Assert.That(images[1].style.height.value.value, Is.EqualTo(32f), "The height follows the width");

            VisualElement div = page.Q(className: "md-html-div");
            Assert.That(div.style.backgroundColor.value, Is.EqualTo(new Color(1f, 128f / 255f, 0f, 0.2f)));
            Assert.That(div.Q(className: "md-list"), Is.Not.Null, "Markdown inside a div renders inside it");

            var details = page.Q<Foldout>(className: "md-details");
            Assert.That(details.text, Is.EqualTo("Click to expand"));
            Assert.That(VisibleText(details), Has.Some.EqualTo("Hidden content."));
        }

        [Test]
        public void UnsupportedHtml_ShowsAsWritten_AndIsReported()
        {
            var problems = new List<string>();
            VisualElement page = MarkdownRenderer.Render(File.ReadAllText(k_Fixtures + "Unsupported.md"), problems);

            Assert.That(VisibleText(page), Is.EqualTo(new[]
            {
                "<table><tr><td>cell</td></tr></table>",
                "A <video src=\"clip.mp4\"> tag and a stray </span> close.",
                "floats",
                "never closed",
            }));
            Assert.That(problems, Has.Count.EqualTo(7));
            Assert.That(problems, Has.Some.Contains("float: left").And.Some.Contains("Add </div>"));
        }

        private static List<string> VisibleText(VisualElement root) =>
            root.Query<Label>().ToList()
                .Where(label => label.ClassListContains("md-paragraph") || label.ClassListContains("md-tight") ||
                    label.ClassListContains("md-html") || label.ClassListContains("md-code-block__text") ||
                    label.ClassListContains("md-list-item__marker"))
                .Select(label => label.enableRichText ? RichText.Visible(label.text) : label.text)
                .ToList();
    }
}

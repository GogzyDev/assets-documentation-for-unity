using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// An object's rendered documentation: its Markdown, then its generated sections. Shared by every place that shows a
    /// page, so the popup and the Project Documentation window read the same.
    /// </summary>
    internal static class DocumentationPage
    {
        /// <summary>A scrolling page for <paramref name="id"/>, saying so when nothing is written or generated.</summary>
        public static ScrollView Create(DocumentId id)
        {
            var scroll = new ScrollView().WithClass("ad-grow");
            DocumentationEntry entry = DocumentationStore.Read(id);
            VisualElement generated = GeneratedSectionsView.Create(id);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.Markdown))
            {
                scroll.Add(MarkdownRenderer.Render(entry.Markdown));
            }
            else if (generated == null)
            {
                scroll.Add(new Label("No documentation written yet.").WithClass("ad-empty"));
            }

            if (generated != null)
            {
                scroll.Add(generated);
            }

            return scroll;
        }
    }
}

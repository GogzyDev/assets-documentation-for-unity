using System.Collections.Generic;

namespace AssetsDocumentation
{
    /// <summary>
    /// The documentation of one object, as stored in its companion file: the Markdown a user wrote, and the object's
    /// name, kept so pages and lists can name an object without loading it.
    /// </summary>
    internal sealed class DocumentationEntry
    {
        public DocumentationEntry(DocumentId id, string name, string markdown)
        {
            Id = id;
            Name = name ?? string.Empty;
            Markdown = markdown ?? string.Empty;
        }

        public DocumentId Id { get; }

        /// <summary>The object's name when it was last seen.</summary>
        public string Name { get; set; }

        /// <summary>The authored Markdown.</summary>
        public string Markdown { get; set; }

        /// <summary>Front matter fields this version doesn't use, written back unchanged.</summary>
        internal List<KeyValuePair<string, string>> OtherFields { get; } = new List<KeyValuePair<string, string>>();
    }
}

using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Hooks for code that reacts to documentation: add default postprocessors or template text to whatever gets
    /// documented, keep something in step with the pages, or publish an export. Raised for changes from every source:
    /// the Inspector and editor windows, <see cref="Documentation"/>, and the command line.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Events are raised on the main thread after the change is stored. A handler may call <see cref="Documentation"/>,
    /// which raises its own events from inside the handler. An exception in a handler is logged and doesn't stop the
    /// change or the other handlers.
    /// </para>
    /// <para>
    /// Subscribe from an <c>[OnCodeLoaded]</c> method and unsubscribe in <c>[OnCodeUnloading]</c>, on a <c>partial</c>
    /// class, so handlers are in place before anything is documented and are removed when scripts reload.
    /// </para>
    /// </remarks>
    /// <example><code>
    /// // Every prefab documented from now on starts with the Components section.
    /// static partial class DefaultSections
    /// {
    ///     [OnCodeLoaded]
    ///     static void Subscribe() => DocumentationEvents.Documented += OnDocumented;
    ///
    ///     [OnCodeUnloading]
    ///     static void Unsubscribe() => DocumentationEvents.Documented -= OnDocumented;
    ///
    ///     static void OnDocumented(DocumentedEventArgs args)
    ///     {
    ///         // A prefab asset: its root GameObject, documented for the first time.
    ///         if (!args.Moved &amp;&amp; args.Id.IsAsset &amp;&amp; args.Target is GameObject)
    ///         {
    ///             Documentation.AddPostprocessor(args.Id, new ComponentsPostprocessor());
    ///         }
    ///     }
    /// }
    /// </code></example>
    public static class DocumentationEvents
    {
        /// <summary>
        /// Raised when an object gets documentation: documented in the Inspector, through <see cref="Documentation"/> or
        /// the command line, or by saving the edit window of documentation that was removed meanwhile.
        /// </summary>
        public static event Action<DocumentedEventArgs> Documented;

        /// <summary>
        /// Raised when an object's documentation is removed: by the user, through <see cref="Documentation"/>, by Remove
        /// Orphans, or because its asset was deleted.
        /// </summary>
        public static event Action<UndocumentedEventArgs> Undocumented;

        /// <summary>Raised when the written text of documentation is saved with new content. Not raised for renames.</summary>
        public static event Action<SavedEventArgs> Saved;

        /// <summary>
        /// Raised when the postprocessors of documentation are saved: added, removed, reordered or with changed settings.
        /// Not raised when they're removed with their documentation.
        /// </summary>
        public static event Action<PostprocessorsChangedEventArgs> PostprocessorsChanged;

        /// <summary>Raised when the generated sections of a page were generated and cached.</summary>
        public static event Action<SectionsGeneratedEventArgs> SectionsGenerated;

        /// <summary>
        /// Raised when an export starts, before anything is collected or written, so a handler can prepare files or
        /// stop it with <see cref="ExportStartingEventArgs.Fail"/>.
        /// </summary>
        public static event Action<ExportStartingEventArgs> ExportStarting;

        /// <summary>Raised when an export ends, whether it succeeded or not.</summary>
        public static event Action<ExportResult> ExportFinished;

        internal static void RaiseDocumented(DocumentId id, Object target, bool moved) =>
            Raise(Documented, new DocumentedEventArgs(id, target, moved), nameof(Documented));

        internal static void RaiseUndocumented(DocumentId id, bool moved) =>
            Raise(Undocumented, new UndocumentedEventArgs(id, moved), nameof(Undocumented));

        internal static void RaiseSaved(DocumentId id, string markdown) => Raise(Saved, new SavedEventArgs(id, markdown), nameof(Saved));

        internal static void RaisePostprocessorsChanged(DocumentId id) =>
            Raise(PostprocessorsChanged, new PostprocessorsChangedEventArgs(id), nameof(PostprocessorsChanged));

        internal static void RaiseSectionsGenerated(DocumentId id) =>
            Raise(SectionsGenerated, new SectionsGeneratedEventArgs(id), nameof(SectionsGenerated));

        internal static void RaiseExportStarting(ExportStartingEventArgs args) => Raise(ExportStarting, args, nameof(ExportStarting));

        internal static void RaiseExportFinished(ExportResult result) => Raise(ExportFinished, result, nameof(ExportFinished));

        private static void Raise<T>(Action<T> handlers, T argument, string name)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(argument);
                }
                catch (Exception exception)
                {
                    Debug.LogException(new Exception($"Assets Documentation: a {name} handler ({handler.Method.DeclaringType}.{handler.Method.Name}) failed.", exception));
                }
            }
        }
    }

    /// <summary>About an object that got documentation, for <see cref="DocumentationEvents.Documented"/>.</summary>
    public sealed class DocumentedEventArgs
    {
        internal DocumentedEventArgs(DocumentId id, Object target, bool moved)
        {
            Id = id;
            Target = target;
            Moved = moved;
        }

        /// <summary>The documented object.</summary>
        public DocumentId Id { get; }

        /// <summary>The object, when it's loaded; null when it's in a closed scene. <see cref="Documentation"/> takes the id either way.</summary>
        public Object Target { get; }

        /// <summary>
        /// Whether the documentation came from another id because its GameObject moved to another scene, with its text
        /// and postprocessors; automation that sets up new documentation usually skips these.
        /// </summary>
        public bool Moved { get; }
    }

    /// <summary>About an object whose documentation was removed, for <see cref="DocumentationEvents.Undocumented"/>.</summary>
    public sealed class UndocumentedEventArgs
    {
        internal UndocumentedEventArgs(DocumentId id, bool moved)
        {
            Id = id;
            Moved = moved;
        }

        /// <summary>The object that no longer has documentation.</summary>
        public DocumentId Id { get; }

        /// <summary>Whether the documentation moved to another id with its GameObject rather than being removed.</summary>
        public bool Moved { get; }
    }

    /// <summary>About saved text, for <see cref="DocumentationEvents.Saved"/>.</summary>
    public sealed class SavedEventArgs
    {
        internal SavedEventArgs(DocumentId id, string markdown)
        {
            Id = id;
            Markdown = markdown;
        }

        /// <summary>The documented object.</summary>
        public DocumentId Id { get; }

        /// <summary>The text as saved, without the generated sections.</summary>
        public string Markdown { get; }
    }

    /// <summary>About saved postprocessors, for <see cref="DocumentationEvents.PostprocessorsChanged"/>.</summary>
    public sealed class PostprocessorsChangedEventArgs
    {
        internal PostprocessorsChangedEventArgs(DocumentId id) => Id = id;

        /// <summary>The documented object; <see cref="Documentation.GetPostprocessors"/> gives its postprocessors.</summary>
        public DocumentId Id { get; }
    }

    /// <summary>About generated sections, for <see cref="DocumentationEvents.SectionsGenerated"/>.</summary>
    public sealed class SectionsGeneratedEventArgs
    {
        internal SectionsGeneratedEventArgs(DocumentId id) => Id = id;

        /// <summary>The documented object; <see cref="Documentation.GetMarkdown(DocumentId, bool)"/> gives its page.</summary>
        public DocumentId Id { get; }
    }

    /// <summary>About an export that's starting, for <see cref="DocumentationEvents.ExportStarting"/>.</summary>
    public sealed class ExportStartingEventArgs
    {
        internal ExportStartingEventArgs(string outputFolder) => OutputFolder = outputFolder;

        /// <summary>Where the pages will be written: relative to the project folder, or absolute.</summary>
        public string OutputFolder { get; }

        /// <summary>Why a handler stopped the export, or null.</summary>
        internal string FailureMessage { get; private set; }

        /// <summary>
        /// Stops the export once every handler has run: nothing is written, the previous pages stay, and the export
        /// fails with this message (batchmode exits with the failure code).
        /// </summary>
        /// <param name="message">What went wrong and how to fix it.</param>
        public void Fail(string message)
        {
            FailureMessage = FailureMessage == null ? message : $"{FailureMessage} {message}";
        }
    }
}

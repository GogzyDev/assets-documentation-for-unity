using System;
using UnityEditor;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Base class for postprocessors: generators that add a section to an object's documentation, such as the fields of
    /// a ScriptableObject, so the page stays true to the object without being written by hand.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A user adds a postprocessor to one object's documentation in its edit window, and the instance is saved with
    /// that documentation, so its serialized fields are its settings: mark the class <c>[Serializable]</c> and give it
    /// a parameterless constructor. Rename a class with <c>[MovedFrom]</c> to keep instances that use it.
    /// </para>
    /// <para>
    /// Output is cached and generated again only when something it read changed. Declare everything
    /// <see cref="Generate"/> reads besides its target through <see cref="PostprocessContext"/>; the target's asset and
    /// the postprocessor's own script are always dependencies.
    /// </para>
    /// </remarks>
    [Serializable]
    public abstract class DocumentationPostprocessor
    {
        /// <summary>The name shown when adding the postprocessor and above its settings.</summary>
        public virtual string DisplayName => ObjectNames.NicifyVariableName(GetType().Name.Replace("Postprocessor", string.Empty));

        /// <summary>One line on what the postprocessor adds, shown when adding it.</summary>
        public virtual string Description => string.Empty;

        /// <summary>The icon shown beside the name when adding the postprocessor; null shows a script icon.</summary>
        public virtual UnityEngine.Texture Icon => null;

        /// <summary>Whether this postprocessor can describe <paramref name="target"/>; only those that can are offered.</summary>
        public abstract bool AppliesTo(Object target);

        /// <summary>
        /// Called once on a new postprocessor when a user adds it to <see cref="PostprocessContext.Target"/>'s
        /// documentation, before it's shown: override it to fit its settings to the target, such as choosing defaults
        /// by the target's type. Changes are part of the edit window's unsaved changes. Does nothing by default.
        /// </summary>
        public virtual void OnAdded(PostprocessContext context)
        {
        }

        /// <summary>
        /// Returns the Markdown of this postprocessor's section for <see cref="PostprocessContext.Target"/>. It must not
        /// change the target or anything else in the project.
        /// </summary>
        public abstract string Generate(PostprocessContext context);
    }
}

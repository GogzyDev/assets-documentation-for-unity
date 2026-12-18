using System;
using System.Reflection;

namespace AssetsDocumentation
{
    /// <summary>
    /// What optional integration assemblies (compiled only when another package is installed, such as Easy DocFX) plug
    /// into, so this assembly never references those packages and works without them.
    /// </summary>
    internal static class OptionalIntegrations
    {
        /// <summary>
        /// Opens the documentation site's page of a type or member, given its DocFX uid, its type and its member (null for
        /// a type link). Returns false when the site has no page for it, and the script opens instead.
        /// </summary>
        public static Func<string, Type, MemberInfo, bool> OpenCodePage { get; set; }

        /// <summary>
        /// A note about an export folder from a tool that reads it, such as which documentation sites show its pages;
        /// null when there's nothing to say.
        /// </summary>
        public static Func<string, FolderNote> DescribeOutputFolder { get; set; }
    }

    /// <summary>A note about the export folder for the settings page, from <see cref="OptionalIntegrations.DescribeOutputFolder"/>.</summary>
    internal readonly struct FolderNote
    {
        public FolderNote(string message, bool isWarning)
        {
            Message = message;
            IsWarning = isWarning;
        }

        public string Message { get; }

        public bool IsWarning { get; }
    }
}

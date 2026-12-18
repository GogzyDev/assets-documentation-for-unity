using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>How the export writes links to assets and files.</summary>
    internal enum AssetLinkStyle
    {
        /// <summary>A relative path to the target's page: works on any Markdown site, GitHub included.</summary>
        RelativePath = 0,

        /// <summary>A DocFX <c>xref:</c> to the uid in the target page's front matter.</summary>
        Xref = 1,
    }

    /// <summary>How the export writes links to types and members.</summary>
    internal enum CodeLinkStyle
    {
        /// <summary>A DocFX <c>xref:</c> to the uid DocFX and Easy DocFX give the type or member.</summary>
        Xref = 0,

        /// <summary>A URL made from <see cref="ExportSettings.CodeUrlPattern"/>.</summary>
        UrlPattern = 1,

        /// <summary>The link's text only.</summary>
        PlainText = 2,
    }

    /// <summary>What the export does with images and file links that point at files in the project.</summary>
    internal enum ProjectFileHandling
    {
        /// <summary>Copies the file into the export and links the copy, for sites built from the export folder alone.</summary>
        Copy = 0,

        /// <summary>Links the file where it is in the project, for sites that can reach the project's files.</summary>
        LinkToOriginal = 1,
    }

    /// <summary>
    /// What the export writes and how: the output folder, which documentation, and how links, files and pages are
    /// written. The project has one, in <see cref="ExportSettings"/>; tests make their own.
    /// </summary>
    [System.Serializable]
    internal sealed class ExportProfile
    {
        public const string DEFAULT_OUTPUT_FOLDER = "Docs/Assets";

        [Tooltip("Where the pages are written, relative to the project folder; outside Assets/ so Unity doesn't import them. "
            + "The folder may hold your own pages too: the export only deletes files it wrote.")]
        [SerializeField] private string m_OutputFolder = DEFAULT_OUTPUT_FOLDER;

        [Tooltip("Only documentation in these project folders is exported, such as Assets/Game. Empty exports everything.")]
        [SerializeField] private List<string> m_IncludeFolders = new List<string>();

        [Tooltip("Documentation in these project folders is never exported, such as Assets/Prototypes.")]
        [SerializeField] private List<string> m_ExcludeFolders = new List<string>();

        [Tooltip("How links to assets, scene objects and files are written: a relative path to the page works on any "
            + "Markdown site; xref needs DocFX.")]
        [SerializeField] private AssetLinkStyle m_AssetLinks = AssetLinkStyle.RelativePath;

        [Tooltip("How links to types and members are written: xref to the API pages DocFX (and Easy DocFX) generate, a URL "
            + "pattern, or plain text.")]
        [SerializeField] private CodeLinkStyle m_CodeLinks = CodeLinkStyle.Xref;

        [Tooltip("The URL of a type or member's page when Code Links is URL Pattern: {name} is replaced by its full name, "
            + "such as Game.Player or Game.Player.Jump.")]
        [SerializeField] private string m_CodeUrlPattern = "https://example.com/api/{name}.html";

        [Tooltip("What happens to images and file links that point at files in the project: copied into the export, or "
            + "linked where they are, for a site that can reach them.")]
        [SerializeField] private ProjectFileHandling m_ProjectFiles = ProjectFileHandling.Copy;

        [Tooltip("Write a toc.yml for DocFX. Leave it off with Easy DocFX, whose Folder section builds the table of "
            + "contents from the folders.")]
        [SerializeField] private bool m_WriteToc;

        [Tooltip("Start each page with its object's name as a heading.")]
        [SerializeField] private bool m_NameHeadings = true;

        [Tooltip("Give documented objects inside assets, such as scene objects and prefab children, their own pages. Off, "
            + "only assets and folders are exported.")]
        [SerializeField] private bool m_SubObjectPages = true;

        [Tooltip("Leave out pages that have neither written nor generated content.")]
        [SerializeField] private bool m_SkipEmptyPages;

        [Tooltip("How many folder levels get an index page when the folder isn't documented itself, counted from the "
            + "export's top. 0 adds them at every level.")]
        [Min(0)]
        [SerializeField] private int m_FolderIndexDepth;

        public string OutputFolder => m_OutputFolder;
        public IReadOnlyList<string> IncludeFolders => m_IncludeFolders;
        public IReadOnlyList<string> ExcludeFolders => m_ExcludeFolders;
        public AssetLinkStyle AssetLinks => m_AssetLinks;
        public CodeLinkStyle CodeLinks => m_CodeLinks;
        public string CodeUrlPattern => m_CodeUrlPattern;
        public ProjectFileHandling ProjectFiles => m_ProjectFiles;
        public bool WriteToc => m_WriteToc;
        public bool NameHeadings => m_NameHeadings;
        public bool SubObjectPages => m_SubObjectPages;
        public bool SkipEmptyPages => m_SkipEmptyPages;
        public int FolderIndexDepth => m_FolderIndexDepth;

        /// <summary>Changes settings, for tests that export with their own profile.</summary>
        internal ExportProfile With(
            string outputFolder = null,
            AssetLinkStyle? assetLinks = null,
            CodeLinkStyle? codeLinks = null,
            ProjectFileHandling? projectFiles = null,
            bool? writeToc = null,
            IEnumerable<string> includeFolders = null,
            IEnumerable<string> excludeFolders = null)
        {
            m_OutputFolder = outputFolder ?? m_OutputFolder;
            m_AssetLinks = assetLinks ?? m_AssetLinks;
            m_CodeLinks = codeLinks ?? m_CodeLinks;
            m_ProjectFiles = projectFiles ?? m_ProjectFiles;
            m_WriteToc = writeToc ?? m_WriteToc;
            m_IncludeFolders = includeFolders != null ? new List<string>(includeFolders) : m_IncludeFolders;
            m_ExcludeFolders = excludeFolders != null ? new List<string>(excludeFolders) : m_ExcludeFolders;
            return this;
        }
    }

    /// <summary>
    /// The project's export profile, kept in <c>ProjectSettings/</c> so the team, batchmode and CI export the same pages.
    /// Export is optional: nothing here matters to a project that only reads documentation in the editor.
    /// </summary>
    [FilePath("ProjectSettings/AssetsDocumentationSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ExportSettings : ScriptableSingleton<ExportSettings>
    {
        [SerializeField] private ExportProfile m_Export = new ExportProfile();

        public ExportProfile Export => m_Export;

        private void OnEnable()
        {
            // ScriptableSingleton objects are read-only by default; the settings page edits this one.
            hideFlags = HideFlags.HideAndDontSave & ~HideFlags.NotEditable;
            m_Export ??= new ExportProfile();
        }

        /// <summary>Writes the settings file; call after every change.</summary>
        public void SaveSettings() => Save(true);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// States how a texture is imported: its size, type and sampling, and its format and size limit per platform.
    /// These decide how it looks and what it costs, and they're scattered across the import settings.
    /// </summary>
    /// <remarks>
    /// Shows the import settings rather than the imported result: memory size and the format in use follow the active
    /// build target, which would make the section change with whichever platform someone last switched to.
    /// </remarks>
    [Serializable]
    public sealed class TexturePostprocessor : BuiltInPostprocessor
    {
        // Build target names the importer's platform settings know; only those with overrides are shown.
        private static readonly string[] s_Platforms = { "Standalone", "Android", "iPhone", "tvOS", "VisionOS", "WebGL", "PS4", "PS5", "XboxOne", "GameCoreXboxSeries", "GameCoreXboxOne", "Switch" };

        [Tooltip("Show the texture itself, this many pixels wide. 0 shows none.")]
        [Min(0)]
        [SerializeField] private int m_Thumbnail = 128;

        [Tooltip("Show the format and size limit of each platform with its own settings.")]
        [SerializeField] private bool m_Platforms = true;

        public TexturePostprocessor()
            : base("Texture")
        {
        }

        public override string DisplayName => "Texture";

        public override string Description => "its size, import settings and per-platform formats";

        public override Texture Icon => TypeIcon(typeof(Texture2D));

        public override bool AppliesTo(Object target) => target is Texture && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(target)) is TextureImporter;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var texture = (Texture)context.Target;
            string path = AssetDatabase.GetAssetPath(texture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (m_Thumbnail > 0)
            {
                // The image is the file at its path, so a move breaks it.
                context.DependsOnAssetPath(texture);
                text.Append($"<img src=\"{path}\" width=\"{m_Thumbnail}\" alt=\"{Escape(texture.name)}\">\n\n");
            }

            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            AppendFact(text, "Size", width == texture.width && height == texture.height ? $"{width} × {height}" : $"{width} × {height}, imported at {texture.width} × {texture.height}");
            AppendFact(text, "Type", ObjectNames.NicifyVariableName(importer.textureType.ToString()) + (importer.textureShape == TextureImporterShape.Texture2D ? string.Empty : ", " + ObjectNames.NicifyVariableName(importer.textureShape.ToString())));
            AppendFact(text, "sRGB", YesNo(importer.sRGBTexture));
            AppendFact(text, "Alpha", importer.alphaSource == TextureImporterAlphaSource.None ? "none" : ObjectNames.NicifyVariableName(importer.alphaSource.ToString()) + (importer.alphaIsTransparency ? ", is transparency" : string.Empty));
            AppendFact(text, "Mipmaps", YesNo(importer.mipmapEnabled));
            AppendFact(text, "Read/Write", YesNo(importer.isReadable));
            AppendFact(text, "Wrap", ObjectNames.NicifyVariableName(importer.wrapMode.ToString()));
            AppendFact(text, "Filter", ObjectNames.NicifyVariableName(importer.filterMode.ToString()) + (importer.anisoLevel > 1 ? $", aniso {importer.anisoLevel}" : string.Empty));
            text.Append('\n');

            if (m_Platforms)
            {
                var rows = new List<IReadOnlyList<string>> { PlatformRow("Default", importer.GetDefaultPlatformTextureSettings()) };
                rows.AddRange(s_Platforms.Select(importer.GetPlatformTextureSettings).Where(s => s.overridden).Select(s => PlatformRow(s.name, s)));
                AppendTable(text, new[] { "Platform", "Max size", "Format", "Compression" }, rows);
            }
        }

        private static IReadOnlyList<string> PlatformRow(string name, TextureImporterPlatformSettings settings) => new[]
        {
            Escape(name),
            settings.maxTextureSize.ToString(),
            settings.format == TextureImporterFormat.Automatic ? "automatic" : Escape(settings.format.ToString()),
            ObjectNames.NicifyVariableName(settings.textureCompression.ToString()) + (settings.crunchedCompression ? $", crunched ({settings.compressionQuality})" : string.Empty),
        };
    }
}

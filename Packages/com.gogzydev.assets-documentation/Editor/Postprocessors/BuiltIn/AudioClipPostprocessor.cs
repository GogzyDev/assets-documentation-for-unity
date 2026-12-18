using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// States an audio clip's length and format, and how it's loaded and compressed on each platform: what decides
    /// its memory use and when it can play.
    /// </summary>
    [Serializable]
    public sealed class AudioClipPostprocessor : BuiltInPostprocessor
    {
        private static readonly string[] s_Platforms = { "Standalone", "Android", "iOS", "tvOS", "VisionOS", "WebGL", "PS4", "PS5", "XboxOne", "GameCoreXboxSeries", "Switch" };

        [Tooltip("Show the settings of each platform with its own settings.")]
        [SerializeField] private bool m_Platforms = true;

        public AudioClipPostprocessor()
            : base("Audio")
        {
        }

        public override string DisplayName => "Audio Clip";

        public override string Description => "its length, format, and load and compression settings";

        public override Texture Icon => TypeIcon(typeof(AudioClip));

        public override bool AppliesTo(Object target) => target is AudioClip && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(target)) is AudioImporter;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var clip = (AudioClip)context.Target;
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            AppendFact(text, "Length", Number(clip.length) + " s");
            AppendFact(text, "Channels", clip.channels == 1 ? "mono" : clip.channels == 2 ? "stereo" : clip.channels.ToString());
            AppendFact(text, "Frequency", clip.frequency.ToString("N0", CultureInfo.InvariantCulture) + " Hz");
            AppendFact(text, "Force to mono", YesNo(importer.forceToMono));
            AppendFact(text, "Load in background", YesNo(importer.loadInBackground));
            AppendFact(text, "Ambisonic", YesNo(importer.ambisonic));
            text.Append('\n');

            var rows = new List<IReadOnlyList<string>> { Row("Default", importer.defaultSampleSettings) };
            if (m_Platforms)
            {
                rows.AddRange(s_Platforms.Where(importer.ContainsSampleSettingsOverride).Select(p => Row(p, importer.GetOverrideSampleSettings(p))));
            }

            AppendTable(text, new[] { "Platform", "Load type", "Compression", "Quality", "Sample rate" }, rows);
        }

        private static IReadOnlyList<string> Row(string platform, AudioImporterSampleSettings settings) => new[]
        {
            Escape(platform),
            ObjectNames.NicifyVariableName(settings.loadType.ToString()),
            ObjectNames.NicifyVariableName(settings.compressionFormat.ToString()),
            settings.compressionFormat == AudioCompressionFormat.Vorbis ? Mathf.RoundToInt(settings.quality * 100) + "%" : "—",
            settings.sampleRateSetting == AudioSampleRateSetting.OverrideSampleRate ? settings.sampleRateOverride.ToString("N0", CultureInfo.InvariantCulture) + " Hz" : ObjectNames.NicifyVariableName(settings.sampleRateSetting.ToString()),
        };
    }
}

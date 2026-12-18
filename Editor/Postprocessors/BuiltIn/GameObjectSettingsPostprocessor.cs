using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// States a GameObject's tag, layer, static flags and active state: settings that change how other code finds
    /// and treats it, and that aren't visible from its components.
    /// </summary>
    [Serializable]
    public sealed class GameObjectSettingsPostprocessor : BuiltInPostprocessor
    {
        [SerializeField] private bool m_Tag = true;
        [SerializeField] private bool m_Layer = true;
        [SerializeField] private bool m_Static = true;
        [SerializeField] private bool m_Active = true;

        public GameObjectSettingsPostprocessor()
            : base("Settings")
        {
        }

        public override string DisplayName => "GameObject Settings";

        public override string Description => "its tag, layer, static flags and active state";

        public override Texture Icon => TypeIcon(typeof(GameObject));

        public override bool AppliesTo(Object target) => target is GameObject;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var gameObject = (GameObject)context.Target;
            if (m_Tag || m_Layer)
            {
                // Tag and layer names live in the project's settings; the object stores only a reference to them.
                context.DependsOnProjectSettings("TagManager");
            }

            if (m_Tag)
            {
                AppendFact(text, "Tag", Escape(gameObject.tag));
            }

            if (m_Layer)
            {
                string layer = LayerMask.LayerToName(gameObject.layer);
                AppendFact(text, "Layer", string.IsNullOrEmpty(layer) ? $"{gameObject.layer} *(unnamed)*" : Escape(layer));
            }

            if (m_Static)
            {
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(gameObject);
                string[] names = s_StaticFlags.Where(flag => (flags & flag.Flag) == flag.Flag).Select(flag => flag.Name).ToArray();
                AppendFact(text, "Static", names.Length == 0 ? "no" : string.Join(", ", names));
            }

            if (m_Active)
            {
                AppendFact(text, "Active", gameObject.activeSelf ? "yes" : "no, it starts inactive");
            }
        }

        // As the Inspector names them. Listed rather than read from the enum, which has obsolete aliases.
        private static readonly (StaticEditorFlags Flag, string Name)[] s_StaticFlags =
        {
            (StaticEditorFlags.ContributeGI, "Contribute GI"),
            (StaticEditorFlags.OccluderStatic, "Occluder Static"),
            (StaticEditorFlags.OccludeeStatic, "Occludee Static"),
            (StaticEditorFlags.BatchingStatic, "Batching Static"),
            (StaticEditorFlags.ReflectionProbeStatic, "Reflection Probe Static"),
        };
    }
}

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
    /// Describes an animation clip: length, frame rate, looping, the events it sends and the properties it animates.
    /// Events and animated properties tie a clip to code and object names, which is what renames break.
    /// </summary>
    [Serializable]
    public sealed class AnimationClipPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("List the events, which call methods on the animated object.")]
        [SerializeField] private bool m_Events = true;

        [Tooltip("List the animated properties, by object path.")]
        [SerializeField] private bool m_Properties = true;

        public AnimationClipPostprocessor()
            : base("Animation")
        {
        }

        public override string DisplayName => "Animation Clip";

        public override string Description => "its length, looping, events and animated properties";

        public override Texture Icon => TypeIcon(typeof(AnimationClip));

        public override bool AppliesTo(Object target) =>
            target is AnimationClip clip && EditorUtility.IsPersistent(clip) && !clip.name.StartsWith("__preview__", StringComparison.Ordinal);

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var clip = (AnimationClip)context.Target;
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            AppendFact(text, "Length", $"{Number(clip.length)} s ({Mathf.RoundToInt(clip.length * clip.frameRate)} frames)");
            AppendFact(text, "Frame rate", Number(clip.frameRate));
            AppendFact(text, "Loops", YesNo(settings.loopTime));
            if (clip.legacy)
            {
                AppendFact(text, "Legacy", "yes");
            }

            text.Append('\n');
            if (m_Events)
            {
                AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);
                if (events.Length > 0)
                {
                    text.Append("**Events:**\n\n");
                    AppendTable(text, new[] { "Time", "Method", "Parameter" }, events.Select(e => (IReadOnlyList<string>)new[] { Number(e.time) + " s", $"`{e.functionName}`", Parameter(context, e) }));
                }
            }

            if (m_Properties)
            {
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)).ToArray();
                if (bindings.Length > 0)
                {
                    text.Append("**Animated properties:**\n\n");
                    foreach (IGrouping<string, EditorCurveBinding> group in bindings.GroupBy(b => b.path).OrderBy(g => g.Key))
                    {
                        string properties = string.Join(", ", group.Select(b => $"{b.type.Name}.{CurveName(b.propertyName)}").Distinct());
                        text.Append("- ").Append(string.IsNullOrEmpty(group.Key) ? "*(the animated object)*" : Escape(group.Key)).Append(": ").Append(Escape(properties)).Append('\n');
                    }

                    text.Append('\n');
                }
            }
        }

        // "m_LocalPosition.x" is one of three curves of a vector: show the property once.
        private static string CurveName(string propertyName)
        {
            int dot = propertyName.LastIndexOf('.');
            string name = dot > 0 && propertyName.Length - dot == 2 && "xyzwrgba".IndexOf(propertyName[dot + 1]) >= 0 ? propertyName.Substring(0, dot) : propertyName;
            switch (name)
            {
                case "m_LocalPosition":
                    return "Position";
                case "m_LocalRotation":
                case "localEulerAngles":
                case "localEulerAnglesRaw":
                case "localEulerAnglesBaked":
                    return "Rotation";
                case "m_LocalScale":
                    return "Scale";
            }

            return ObjectNames.NicifyVariableName(name);
        }

        private static string Parameter(PostprocessContext context, AnimationEvent e)
        {
            if (e.objectReferenceParameter != null)
            {
                return context.Link(e.objectReferenceParameter);
            }

            if (!string.IsNullOrEmpty(e.stringParameter))
            {
                return $"\"{Escape(e.stringParameter)}\"";
            }

            return e.intParameter != 0 ? e.intParameter.ToString(System.Globalization.CultureInfo.InvariantCulture) : e.floatParameter != 0 ? Number(e.floatParameter) : "—";
        }
    }
}

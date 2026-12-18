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
    /// Lists a GameObject's components, linked to their scripts or to Unity's Scripting API, so a page says what an
    /// object is made of without anyone keeping that list by hand.
    /// </summary>
    [Serializable]
    public sealed class ComponentsPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("List the Transform too, which every GameObject has.")]
        [SerializeField] private bool m_Transform;

        [Tooltip("List the components of every object under it too, each under its path.")]
        [SerializeField] private bool m_Children;

        [Tooltip("Leave out components whose type's namespace starts with one of these, such as UnityEngine.")]
        [SerializeField] private List<string> m_HiddenNamespaces = new List<string>();

        public ComponentsPostprocessor()
            : base("Components")
        {
        }

        public override string DisplayName => "Components";

        public override string Description => "its components, linked to their scripts";

        public override Texture Icon => NamedIcon("cs Script Icon");

        public override bool AppliesTo(Object target) => target is GameObject;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var root = (GameObject)context.Target;
            if (!m_Children)
            {
                AppendComponents(context, text, root, string.Empty);
                return;
            }

            context.DependsOnPrefabsIn(root);
            foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
            {
                string path = transform == root.transform ? root.name : root.name + "/" + AnimationUtility.CalculateTransformPath(transform, root.transform);
                text.Append("- **").Append(Escape(path)).Append("**\n");
                AppendComponents(context, text, transform.gameObject, "  ");
            }
        }

        private void AppendComponents(PostprocessContext context, StringBuilder text, GameObject gameObject, string indent)
        {
            int listed = 0;
            foreach (Component component in gameObject.GetComponents<Component>())
            {
                if (component == null)
                {
                    text.Append(indent).Append("- *Missing script*\n");
                    listed++;
                    continue;
                }

                Type type = component.GetType();
                if (component is Transform && !m_Transform || m_HiddenNamespaces.Any(ns => !string.IsNullOrWhiteSpace(ns) && (type.Namespace ?? string.Empty).StartsWith(ns.Trim(), StringComparison.Ordinal)))
                {
                    continue;
                }

                text.Append(indent).Append("- ").Append(context.Link(type));
                if (EditorUtility.GetObjectEnabled(component) == 0)
                {
                    text.Append(" *(disabled)*");
                }

                text.Append('\n');
                listed++;
            }

            if (listed == 0)
            {
                text.Append(indent).Append("- *No other components*\n");
            }
        }
    }
}

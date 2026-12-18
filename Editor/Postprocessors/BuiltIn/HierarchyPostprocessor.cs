using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Shows the tree of objects under a GameObject, linking those that are documented, so readers can find their way
    /// around a prefab or a part of a scene.
    /// </summary>
    [Serializable]
    public sealed class HierarchyPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("How many levels to show. 0 shows all of them.")]
        [Min(0)]
        [SerializeField] private int m_MaxDepth = 3;

        [Tooltip("Show each object's components after its name.")]
        [SerializeField] private bool m_Components;

        [Tooltip("Leave out objects that start inactive.")]
        [SerializeField] private bool m_SkipInactive;

        public HierarchyPostprocessor()
            : base("Hierarchy")
        {
        }

        public override string DisplayName => "Hierarchy";

        public override string Description => "the objects under it, linked when documented";

        public override Texture Icon => TypeIcon(typeof(Transform));

        public override bool AppliesTo(Object target) => target is GameObject gameObject && gameObject.transform.childCount > 0;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var root = (GameObject)context.Target;
            context.DependsOnPrefabsIn(root);
            context.DependsOnDocumentation(root);
            int written = AppendChildren(context, text, root.transform, 0);
            if (written == 0)
            {
                text.Append("*No objects under it.*\n");
            }
        }

        private int AppendChildren(PostprocessContext context, StringBuilder text, Transform parent, int depth)
        {
            int written = 0;
            foreach (Transform child in parent)
            {
                GameObject gameObject = child.gameObject;
                if (m_SkipInactive && !gameObject.activeSelf)
                {
                    continue;
                }

                text.Append(new string(' ', depth * 2)).Append("- ").Append(NameOf(context, gameObject));
                if (PrefabUtility.IsAnyPrefabInstanceRoot(gameObject) && PrefabOf(gameObject) is { } source)
                {
                    text.Append(" *(").Append(context.Link(source)).Append(")*");
                }

                if (!gameObject.activeSelf)
                {
                    text.Append(" *(inactive)*");
                }

                if (m_Components)
                {
                    string[] components = gameObject.GetComponents<Component>().Where(c => c != null && c is not Transform).Select(c => c.GetType().Name).ToArray();
                    if (components.Length > 0)
                    {
                        text.Append(" — ").Append(Escape(string.Join(", ", components)));
                    }
                }

                text.Append('\n');
                written++;
                if (m_MaxDepth == 0 || depth + 1 < m_MaxDepth)
                {
                    AppendChildren(context, text, child, depth + 1);
                }
                else if (child.childCount > 0)
                {
                    text.Append(new string(' ', (depth + 1) * 2)).Append("- …\n");
                }
            }

            return written;
        }

        private static string NameOf(PostprocessContext context, GameObject gameObject) =>
            DocumentId.TryGet(gameObject, out DocumentId id, out _) && DocumentationStore.Exists(id)
                ? context.Link(gameObject)
                : Escape(gameObject.name);
    }
}

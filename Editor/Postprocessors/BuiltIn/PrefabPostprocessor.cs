using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Explains where a prefab or a prefab instance comes from and how it differs: a variant's bases, an instance's
    /// prefab and overrides, and the prefabs nested in it. That's what readers need to know before changing one.
    /// </summary>
    [Serializable]
    public sealed class PrefabPostprocessor : BuiltInPostprocessor
    {
        /// <summary>How much of an instance's overrides to show.</summary>
        internal enum OverrideDetail
        {
            None = 0,
            Summary = 1,
            Objects = 2,
            Properties = 3,
        }

        [Tooltip("For an instance or a variant: how much of its overrides to show.")]
        [SerializeField] private OverrideDetail m_Overrides = OverrideDetail.Objects;

        [Tooltip("List the prefabs nested in it.")]
        [SerializeField] private bool m_Nested = true;

        public PrefabPostprocessor()
            : base("Prefab")
        {
        }

        public override string DisplayName => "Prefab";

        public override string Description => "its prefab or base prefabs, overrides and nested prefabs";

        public override Texture Icon => NamedIcon("Prefab Icon");

        public override bool AppliesTo(Object target) =>
            target is GameObject gameObject
            && (IsAssetRoot(gameObject) || PrefabUtility.IsAnyPrefabInstanceRoot(gameObject));

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var gameObject = (GameObject)context.Target;
            List<GameObject> sources = SourcesOf(gameObject);
            if (IsAssetRoot(gameObject))
            {
                PrefabAssetType type = PrefabUtility.GetPrefabAssetType(gameObject);
                AppendFact(text, "Kind", type == PrefabAssetType.Variant ? "prefab variant" : type == PrefabAssetType.Model ? "model prefab" : "prefab");
                if (type == PrefabAssetType.Variant && sources.Count > 0)
                {
                    AppendFact(text, sources.Count == 1 ? "Base" : "Bases", string.Join(" ← ", sources.Select(source => context.Link(source))));
                }
            }
            else if (sources.Count > 0)
            {
                AppendFact(text, "Prefab", context.Link(sources[0]));
                if (sources.Count > 1)
                {
                    AppendFact(text, "Its bases", string.Join(" ← ", sources.Skip(1).Select(source => context.Link(source))));
                }
            }

            if (m_Overrides != OverrideDetail.None && PrefabUtility.IsAnyPrefabInstanceRoot(gameObject))
            {
                AppendOverrides(context, text, gameObject);
            }

            if (m_Nested)
            {
                AppendNested(context, text, gameObject);
            }
        }

        private static bool IsAssetRoot(GameObject gameObject) =>
            gameObject.transform.parent == null
            && (PrefabUtility.IsPartOfPrefabAsset(gameObject) || PrefabStageUtility.GetPrefabStage(gameObject) != null);

        // The prefab roots it comes from, nearest first: its prefab, then that prefab's bases.
        private static List<GameObject> SourcesOf(GameObject gameObject)
        {
            var sources = new List<GameObject>();
            for (GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(gameObject); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source))
            {
                sources.Add(source.transform.root.gameObject);
            }

            return sources;
        }

        private void AppendOverrides(PostprocessContext context, StringBuilder text, GameObject root)
        {
            List<ObjectOverride> changed = PrefabUtility.GetObjectOverrides(root, false);
            List<AddedComponent> addedComponents = PrefabUtility.GetAddedComponents(root);
            List<RemovedComponent> removedComponents = PrefabUtility.GetRemovedComponents(root);
            List<AddedGameObject> addedObjects = PrefabUtility.GetAddedGameObjects(root);
            if (changed.Count + addedComponents.Count + removedComponents.Count + addedObjects.Count == 0)
            {
                AppendFact(text, "Overrides", "none");
                return;
            }

            if (m_Overrides == OverrideDetail.Summary)
            {
                var parts = new List<string>();
                Count(parts, changed.Count, "changed object");
                Count(parts, addedComponents.Count, "added component");
                Count(parts, removedComponents.Count, "removed component");
                Count(parts, addedObjects.Count, "added object");
                AppendFact(text, "Overrides", string.Join(", ", parts));
                return;
            }

            text.Append("\n**Overrides:**\n\n");
            foreach (ObjectOverride change in changed)
            {
                Object instance = change.instanceObject;
                text.Append("- Changed ").Append(Describe(root, instance)).Append('\n');
                if (m_Overrides == OverrideDetail.Properties)
                {
                    using var serialized = new SerializedObject(instance);
                    foreach (PropertyModification modification in ModificationsOf(root, instance))
                    {
                        // An array's size is implied by its changed items.
                        if (modification.propertyPath.EndsWith(".Array.size", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        SerializedProperty property = serialized.FindProperty(modification.propertyPath);
                        string value = modification.objectReference != null ? context.Link(modification.objectReference)
                            : property?.propertyType == SerializedPropertyType.Boolean ? YesNo(modification.value == "1")
                            : property?.propertyType == SerializedPropertyType.Enum && int.TryParse(modification.value, out int index) && index >= 0 && index < property.enumDisplayNames.Length ? $"`{property.enumDisplayNames[index]}`"
                            : Escape(modification.value);
                        text.Append("  - ").Append(Escape(Readable(modification.propertyPath))).Append(": ").Append(value).Append('\n');
                    }
                }
            }

            foreach (AddedComponent added in addedComponents)
            {
                text.Append("- Added ").Append(Describe(root, added.instanceComponent)).Append('\n');
            }

            foreach (RemovedComponent removed in removedComponents)
            {
                text.Append("- Removed ").Append(Escape(removed.assetComponent.GetType().Name)).Append(" from ").Append(Escape(PathOf(root, removed.containingInstanceGameObject))).Append('\n');
            }

            foreach (AddedGameObject added in addedObjects)
            {
                text.Append("- Added the object ").Append(Escape(PathOf(root, added.instanceGameObject))).Append('\n');
            }

            text.Append('\n');
        }

        private static IEnumerable<PropertyModification> ModificationsOf(GameObject root, Object instance)
        {
            Object source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            return (PrefabUtility.GetPropertyModifications(root) ?? Array.Empty<PropertyModification>())
                .Where(modification => modification.target == source && !PrefabUtility.IsDefaultOverride(modification));
        }

        // "m_Materials.Array.data[0]" reads as "Materials[0]", "m_LocalScale.x" as "Local Scale.x".
        private static string Readable(string propertyPath)
        {
            string path = propertyPath.Replace(".Array.data[", "[");
            return string.Join(".", path.Split('.').Select(part =>
            {
                int bracket = part.IndexOf('[');
                string name = bracket < 0 ? part : part.Substring(0, bracket);
                string nice = name.Length <= 1 ? name : ObjectNames.NicifyVariableName(name);
                return bracket < 0 ? nice : nice + part.Substring(bracket);
            }));
        }

        private static void Count(List<string> parts, int count, string what)
        {
            if (count > 0)
            {
                parts.Add($"{count} {what}{(count == 1 ? string.Empty : "s")}");
            }
        }

        // "Transform of Lid", or "Lid" for the GameObject itself.
        private static string Describe(GameObject root, Object instance)
        {
            if (instance is Component component)
            {
                return $"{Escape(component.GetType().Name)} on {Escape(PathOf(root, component.gameObject))}";
            }

            return instance is GameObject gameObject ? Escape(PathOf(root, gameObject)) : Escape(instance != null ? instance.name : "?");
        }

        private static string PathOf(GameObject root, GameObject gameObject) =>
            gameObject == null ? "?" : gameObject == root ? root.name : root.name + "/" + AnimationUtility.CalculateTransformPath(gameObject.transform, root.transform);

        private static bool InNestedPrefab(GameObject root, GameObject gameObject)
        {
            for (Transform parent = gameObject.transform.parent; parent != null && parent.gameObject != root; parent = parent.parent)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(parent.gameObject))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AppendNested(PostprocessContext context, StringBuilder text, GameObject root)
        {
            // Prefabs nested in a nested prefab are listed on that prefab's page.
            List<GameObject> nested = root.GetComponentsInChildren<Transform>(true)
                .Select(t => t.gameObject)
                .Where(g => g != root && PrefabUtility.IsAnyPrefabInstanceRoot(g) && !InNestedPrefab(root, g))
                .ToList();
            if (nested.Count == 0)
            {
                return;
            }

            text.Append("\n**Nested prefabs:**\n\n");
            foreach (GameObject instance in nested)
            {
                GameObject source = PrefabOf(instance);
                text.Append("- ").Append(Escape(PathOf(root, instance)));
                if (source != null)
                {
                    text.Append(": ").Append(context.Link(source));
                }

                text.Append('\n');
            }

            text.Append('\n');
        }
    }
}

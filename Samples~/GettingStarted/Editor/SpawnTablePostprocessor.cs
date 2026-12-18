using System;
using System.Text;
using UnityEngine;

namespace AssetsDocumentation.Samples.GettingStarted
{
    /// <summary>
    /// A postprocessor of your own: adds a section listing a <see cref="SpawnTable"/>'s enemies, with links to their
    /// pages and their chance of being picked. Its serialized fields are its settings in the edit window.
    /// </summary>
    [Serializable]
    public sealed class SpawnTablePostprocessor : DocumentationPostprocessor
    {
        [Tooltip("Show each enemy's chance of being picked.")]
        [SerializeField] private bool m_ShowChances = true;

        public override string Description => "the enemies it spawns";

        public override bool AppliesTo(UnityEngine.Object target) => target is SpawnTable;

        public override string Generate(PostprocessContext context)
        {
            var table = (SpawnTable)context.Target;
            float total = 0;
            foreach (SpawnEntry entry in table.Entries)
            {
                total += entry.Weight;
            }

            var text = new StringBuilder("## Spawns\n\n");
            foreach (SpawnEntry entry in table.Entries)
            {
                if (entry.Enemy == null)
                {
                    continue;
                }

                // Declares the enemy prefab too, so renaming it updates the link's text.
                text.Append("- ").Append(context.Link(entry.Enemy));
                text.Append(m_ShowChances && total > 0 ? $": {entry.Weight / total:P0}\n" : "\n");
            }

            return text.ToString();
        }
    }
}

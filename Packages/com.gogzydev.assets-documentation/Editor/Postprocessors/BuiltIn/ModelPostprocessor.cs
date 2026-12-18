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
    /// Describes what a model brings in: meshes and their size, materials, rig and animation clips, and its scale.
    /// It's what an artist and a programmer need to agree on, and none of it shows without opening the model.
    /// </summary>
    [Serializable]
    public sealed class ModelPostprocessor : BuiltInPostprocessor
    {
        [SerializeField] private bool m_Meshes = true;
        [SerializeField] private bool m_Materials = true;
        [SerializeField] private bool m_Rig = true;
        [SerializeField] private bool m_Animations = true;

        public ModelPostprocessor()
            : base("Model")
        {
        }

        public override string DisplayName => "Model";

        public override string Description => "its meshes, materials, rig and animation clips";

        public override Texture Icon => NamedIcon("PrefabModel Icon");

        public override bool AppliesTo(Object target) =>
            target is GameObject && EditorUtility.IsPersistent(target) && AssetDatabase.IsMainAsset(target)
            && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(target)) is ModelImporter;

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            string path = AssetDatabase.GetAssetPath(context.Target);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            Object[] parts = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
            AppendFact(text, "Scale", Number(importer.globalScale) + (importer.useFileScale ? " × the file's unit scale" : string.Empty));
            text.Append('\n');

            if (m_Meshes)
            {
                List<Mesh> meshes = parts.OfType<Mesh>().OrderBy(m => m.name).ToList();
                text.Append("**Meshes:**\n\n");
                if (meshes.Count == 0)
                {
                    text.Append("*None.*\n\n");
                }
                else
                {
                    AppendTable(text, new[] { "Mesh", "Vertices", "Triangles", "Submeshes", "Blend shapes" }, meshes.Select(mesh => (IReadOnlyList<string>)new[]
                    {
                        Escape(mesh.name),
                        mesh.vertexCount.ToString("N0", CultureInfo.InvariantCulture),
                        Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i) / 3).ToString("N0", CultureInfo.InvariantCulture),
                        mesh.subMeshCount.ToString(),
                        mesh.blendShapeCount.ToString(),
                    }));
                }
            }

            if (m_Materials)
            {
                AppendMaterials(context, text, importer, parts);
            }

            if (m_Rig)
            {
                AppendFact(text, "Rig", ObjectNames.NicifyVariableName(importer.animationType.ToString()));
                if (importer.animationType != ModelImporterAnimationType.None && importer.sourceAvatar != null)
                {
                    // The avatar is copied from another model, whose changes don't change this one.
                    context.DependsOnAsset(importer.sourceAvatar);
                    AppendFact(text, "Avatar", "copied from " + context.Link(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(importer.sourceAvatar))));
                }

                text.Append('\n');
            }

            if (m_Animations)
            {
                List<AnimationClip> clips = parts.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).OrderBy(c => c.name).ToList();
                if (clips.Count > 0)
                {
                    text.Append("**Animation clips:**\n\n");
                    AppendTable(text, new[] { "Clip", "Length", "Frame rate", "Loops" }, clips.Select(clip => (IReadOnlyList<string>)new[]
                    {
                        Escape(clip.name),
                        Number(clip.length) + " s",
                        Number(clip.frameRate),
                        YesNo(clip.isLooping),
                    }));
                }
            }
        }

        private static void AppendMaterials(PostprocessContext context, StringBuilder text, ModelImporter importer, Object[] parts)
        {
            AppendFact(text, "Materials", importer.materialImportMode == ModelImporterMaterialImportMode.None ? "not imported" : ObjectNames.NicifyVariableName(importer.materialImportMode.ToString()));
            var materials = new List<string>();
            foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> remap in importer.GetExternalObjectMap().Where(r => r.Value is Material).OrderBy(r => r.Key.name))
            {
                materials.Add($"{Escape(remap.Key.name)} → {context.Link(remap.Value)}");
            }

            materials.AddRange(parts.OfType<Material>().Select(m => Escape(m.name) + " *(embedded)*"));
            foreach (string material in materials)
            {
                text.Append("  - ").Append(material).Append('\n');
            }

            text.Append('\n');
        }
    }
}

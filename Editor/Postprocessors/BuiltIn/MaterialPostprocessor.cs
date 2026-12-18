using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Describes a material: its shader, render queue, keywords and property values, by default only those changed
    /// from the shader's defaults, which are the material's actual choices.
    /// </summary>
    [Serializable]
    public sealed class MaterialPostprocessor : BuiltInPostprocessor
    {
        [Tooltip("List only properties whose value differs from the shader's default.")]
        [SerializeField] private bool m_OnlyChanged = true;

        [Tooltip("List the enabled shader keywords.")]
        [SerializeField] private bool m_Keywords = true;

        public MaterialPostprocessor()
            : base("Material")
        {
        }

        public override string DisplayName => "Material";

        public override string Description => "its shader, keywords and property values";

        public override Texture Icon => TypeIcon(typeof(Material));

        public override bool AppliesTo(Object target) => target is Material && EditorUtility.IsPersistent(target);

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            var material = (Material)context.Target;
            Shader shader = material.shader;

            // Property names and defaults come from the shader; Unity's own shaders have no asset and change only with Unity.
            context.DependsOnAsset(shader);
            string shaderPath = shader != null ? AssetDatabase.GetAssetPath(shader) : string.Empty;
            bool shaderAsset = shaderPath.StartsWith("Assets/", StringComparison.Ordinal) || shaderPath.StartsWith("Packages/", StringComparison.Ordinal);
            AppendFact(text, "Shader", shader == null ? "*missing*" : shaderAsset ? context.Link(shader, shader.name) : Escape(shader.name));
            AppendFact(text, "Render queue", material.renderQueue + (material.renderQueue == shader?.renderQueue ? " (from the shader)" : string.Empty));
            if (m_Keywords)
            {
                string[] keywords = material.enabledKeywords.Select(k => k.name).OrderBy(k => k).ToArray();
                AppendFact(text, "Keywords", keywords.Length == 0 ? "none" : string.Join(", ", keywords.Select(k => $"`{k}`")));
            }

            text.Append('\n');
            if (shader == null)
            {
                return;
            }

            var rows = new List<IReadOnlyList<string>>();
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if ((shader.GetPropertyFlags(i) & (ShaderPropertyFlags.HideInInspector | ShaderPropertyFlags.PerRendererData)) != 0)
                {
                    continue;
                }

                string value = Value(context, material, shader, i, out bool isDefault);
                if (!m_OnlyChanged || !isDefault)
                {
                    rows.Add(new[] { Escape(shader.GetPropertyDescription(i)), $"`{shader.GetPropertyName(i)}`", value });
                }
            }

            if (rows.Count == 0)
            {
                text.Append(m_OnlyChanged ? "*Every property has the shader's default value.*\n" : "*The shader has no properties.*\n");
                return;
            }

            AppendTable(text, new[] { "Property", "Name", "Value" }, rows);
        }

        private static string Value(PostprocessContext context, Material material, Shader shader, int index, out bool isDefault)
        {
            string name = shader.GetPropertyName(index);
            switch (shader.GetPropertyType(index))
            {
                case ShaderPropertyType.Color:
                    Color color = material.GetColor(name);
                    isDefault = color == (Color)shader.GetPropertyDefaultVectorValue(index);
                    return Swatch(color);
                case ShaderPropertyType.Vector:
                    Vector4 vector = material.GetVector(name);
                    isDefault = vector == shader.GetPropertyDefaultVectorValue(index);
                    return $"({Number(vector.x)}, {Number(vector.y)}, {Number(vector.z)}, {Number(vector.w)})";
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    float number = material.GetFloat(name);
                    isDefault = Mathf.Approximately(number, shader.GetPropertyDefaultFloatValue(index));
                    return Number(number);
                case ShaderPropertyType.Int:
                    int integer = material.GetInteger(name);
                    isDefault = integer == shader.GetPropertyDefaultIntValue(index);
                    return integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case ShaderPropertyType.Texture:
                    Texture texture = material.GetTexture(name);
                    Vector2 scale = material.GetTextureScale(name);
                    Vector2 offset = material.GetTextureOffset(name);
                    isDefault = texture == null && scale == Vector2.one && offset == Vector2.zero;
                    string tiling = scale == Vector2.one && offset == Vector2.zero ? string.Empty : $", tiling ({Number(scale.x)}, {Number(scale.y)}), offset ({Number(offset.x)}, {Number(offset.y)})";
                    return (texture == null ? "none" : EditorUtility.IsPersistent(texture) ? context.Link(texture) : Escape(texture.name)) + tiling;
                default:
                    isDefault = true;
                    return string.Empty;
            }
        }
    }
}

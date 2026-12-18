using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Describes the sprites of a texture, or one sprite: their rects, pivots and 9-slice borders, pixels per unit,
    /// and the atlas each is packed in. Layout and packing are what break when sprites are edited.
    /// </summary>
    [Serializable]
    public sealed class SpritePostprocessor : BuiltInPostprocessor
    {
        [Tooltip("List each sprite of a texture with several, not only how many there are.")]
        [SerializeField] private bool m_ListSprites = true;

        [Tooltip("Show the sprite atlas each sprite is packed in.")]
        [SerializeField] private bool m_Atlas = true;

        public SpritePostprocessor()
            : base("Sprites")
        {
        }

        public override string DisplayName => "Sprite";

        public override string Description => "its sprites' rects, pivots, borders and atlases";

        public override Texture Icon => TypeIcon(typeof(Sprite));

        public override bool AppliesTo(Object target) =>
            target is Sprite && EditorUtility.IsPersistent(target)
            || target is Texture2D && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(target)) is TextureImporter { textureType: TextureImporterType.Sprite };

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            string path = AssetDatabase.GetAssetPath(context.Target);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            List<Sprite> sprites = context.Target is Sprite single
                ? new List<Sprite> { single }
                : AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToList();

            if (importer != null)
            {
                AppendFact(text, "Sprite mode", ObjectNames.NicifyVariableName(importer.spriteImportMode.ToString()));
                AppendFact(text, "Pixels per unit", Number(importer.spritePixelsPerUnit));
            }

            AppendFact(text, "Sprites", sprites.Count.ToString());
            text.Append('\n');

            Dictionary<Sprite, SpriteAtlas> atlases = m_Atlas ? AtlasesOf(context, sprites) : new Dictionary<Sprite, SpriteAtlas>();
            if (m_ListSprites || sprites.Count == 1)
            {
                AppendTable(text, m_Atlas ? new[] { "Sprite", "Rect", "Pivot", "Border", "Atlas" } : new[] { "Sprite", "Rect", "Pivot", "Border" }, sprites.Select(sprite => Row(context, sprite, atlases)));
            }
        }

        private IReadOnlyList<string> Row(PostprocessContext context, Sprite sprite, Dictionary<Sprite, SpriteAtlas> atlases)
        {
            Rect rect = sprite.rect;
            Vector2 pivot = new Vector2(sprite.pivot.x / rect.width, sprite.pivot.y / rect.height);
            Vector4 border = sprite.border;
            var row = new List<string>
            {
                Escape(sprite.name),
                $"{Number(rect.x)}, {Number(rect.y)}, {Number(rect.width)} × {Number(rect.height)}",
                $"{Number(pivot.x)}, {Number(pivot.y)}",
                border == Vector4.zero ? "none" : $"L {Number(border.x)}, B {Number(border.y)}, R {Number(border.z)}, T {Number(border.w)}",
            };
            if (m_Atlas)
            {
                row.Add(atlases.TryGetValue(sprite, out SpriteAtlas atlas) ? context.Link(atlas) : "none");
            }

            return row;
        }

        // Atlases list what they pack, not the other way round, so every atlas is read; there are usually few.
        private static Dictionary<Sprite, SpriteAtlas> AtlasesOf(PostprocessContext context, List<Sprite> sprites)
        {
            context.DependsOnAssetsOfType(typeof(SpriteAtlas));
            var found = new Dictionary<Sprite, SpriteAtlas>();
            foreach (string guid in AssetDatabase.FindAssets("t:SpriteAtlas"))
            {
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AssetDatabase.GUIDToAssetPath(guid));
                if (atlas == null)
                {
                    continue;
                }

                HashSet<Object> packed = new HashSet<Object>(atlas.GetPackables());
                foreach (Sprite sprite in sprites.Where(s => !found.ContainsKey(s)))
                {
                    Object texture = sprite.texture;
                    string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(sprite))?.Replace('\\', '/');
                    if (packed.Contains(sprite) || packed.Contains(texture) || packed.OfType<DefaultAsset>().Any(f => folder != null && (folder + "/").StartsWith(AssetDatabase.GetAssetPath(f) + "/", StringComparison.Ordinal)))
                    {
                        found[sprite] = atlas;
                    }
                }
            }

            return found;
        }
    }
}

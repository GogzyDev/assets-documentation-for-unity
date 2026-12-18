using System;
using System.IO;
using System.Linq;
using System.Text;
using AssetsDocumentation.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Runs each built-in postprocessor on an asset of the kind it describes, made in a copy of the fixtures, and checks
    /// a line of what it writes: they read many Unity APIs, which this keeps honest across Unity versions.
    /// </summary>
    internal sealed class BuiltInPostprocessorTests
    {
        private const string k_Copy = "Assets/TestFixtures/BuiltInCopy";

        // What postprocessors.asset stores for each built-in: its class name and its fields' names. Renaming either
        // loses users' settings without an error (a class rename needs [MovedFrom], a field rename
        // [FormerlySerializedAs]), so this list only grows.
        [TestCase("AnimationClipPostprocessor", "m_Heading m_Events m_Properties")]
        [TestCase("AudioClipPostprocessor", "m_Heading m_Platforms")]
        [TestCase("ComponentsPostprocessor", "m_Heading m_Transform m_Children m_HiddenNamespaces")]
        [TestCase("DocumentedObjectsPostprocessor", "m_Heading m_FirstLine")]
        [TestCase("FolderContentsPostprocessor", "m_Heading m_Nested m_GroupByKind m_Kinds")]
        [TestCase("GameObjectSettingsPostprocessor", "m_Heading m_Tag m_Layer m_Static m_Active")]
        [TestCase("HierarchyPostprocessor", "m_Heading m_MaxDepth m_Components m_SkipInactive")]
        [TestCase("MaterialPostprocessor", "m_Heading m_OnlyChanged m_Keywords")]
        [TestCase("ModelPostprocessor", "m_Heading m_Meshes m_Materials m_Rig m_Animations")]
        [TestCase("PrefabPostprocessor", "m_Heading m_Overrides m_Nested")]
        [TestCase("SerializedFieldsPostprocessor", "m_Heading m_Component m_Type m_FileId m_Values m_Fields")]
        [TestCase("SpritePostprocessor", "m_Heading m_ListSprites m_Atlas")]
        [TestCase("TexturePostprocessor", "m_Heading m_Thumbnail m_Platforms")]
        public void BuiltIn_KeepsTheNamesItIsSavedUnder(string className, string fields)
        {
            Type type = PostprocessorStore.Types.SingleOrDefault(t => t.FullName == "AssetsDocumentation." + className && t.Assembly.GetName().Name == "AssetsDocumentation.Editor");
            Assert.That(type, Is.Not.Null, $"{className} was renamed or moved: saved postprocessors of it no longer load.");
            string json = JsonUtility.ToJson(Activator.CreateInstance(type));
            foreach (string field in fields.Split(' '))
            {
                Assert.That(json, Does.Contain($"\"{field}\":"), $"{className}.{field} was renamed: its saved setting no longer loads.");
            }
        }

        private string m_PreviousRoot;

        [OneTimeSetUp]
        public void CreateFixtures()
        {
            m_PreviousRoot = DocumentationStore.Root;
            DocumentationStore.Root = Path.Combine("Temp", "AssetsDocumentationTests", Guid.NewGuid().ToString("N"));
            Assert.That(AssetDatabase.CopyAsset("Assets/TestFixtures/Documentation", k_Copy), Is.True, "Couldn't copy the fixtures.");
            AssetDatabase.CopyAsset("Assets/TestFixtures/Rendering/Swatch.png", $"{k_Copy}/Swatch.png");
            AssetDatabase.CopyAsset("Assets/TestFixtures/Rendering/Swatch.png", $"{k_Copy}/Sprite.png");
            var spriteImporter = (TextureImporter)AssetImporter.GetAtPath($"{k_Copy}/Sprite.png");
            spriteImporter.textureType = TextureImporterType.Sprite;
            spriteImporter.SaveAndReimport();

            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            AssetDatabase.CreateAsset(material, $"{k_Copy}/Material.mat");

            File.WriteAllBytes($"{k_Copy}/Beep.wav", Wave(8000, 800));
            File.WriteAllText($"{k_Copy}/Cube.obj", "o Cube\nv 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\nvn 0 0 1\nf 1//1 2//1 3//1\nf 1//1 3//1 4//1\nf 1//1 4//1 2//1\nf 2//1 4//1 3//1\n");
            AssetDatabase.ImportAsset($"{k_Copy}/Beep.wav");
            AssetDatabase.ImportAsset($"{k_Copy}/Cube.obj");

            var clip = new AnimationClip { frameRate = 30 };
            clip.SetCurve("Lid", typeof(Transform), "localPosition.y", AnimationCurve.Linear(0, 0, 1, 1));
            AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { time = 0.5f, functionName = "Open" } });
            AssetDatabase.CreateAsset(clip, $"{k_Copy}/Open.anim");

            var settings = ScriptableObject.CreateInstance<FixtureSettings>();
            settings.Notes = AssetDatabase.LoadAssetAtPath<TextAsset>($"{k_Copy}/Notes.txt");
            AssetDatabase.CreateAsset(settings, $"{k_Copy}/Settings.asset");

            GameObject contents = PrefabUtility.LoadPrefabContents($"{k_Copy}/Crate.prefab");
            contents.AddComponent<FixtureBehaviour>();
            PrefabUtility.SaveAsPrefabAsset(contents, $"{k_Copy}/Crate.prefab");
            PrefabUtility.UnloadPrefabContents(contents);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Copy}/Crate.prefab"));
            instance.transform.Find("Lid").localScale = new Vector3(2, 1, 1);
            PrefabUtility.SaveAsPrefabAsset(instance, $"{k_Copy}/Crate Variant.prefab");
            Object.DestroyImmediate(instance);
        }

        [OneTimeTearDown]
        public void DeleteFixtures()
        {
            AssetDatabase.DeleteAsset(k_Copy);
            if (Directory.Exists(DocumentationStore.Root))
            {
                Directory.Delete(DocumentationStore.Root, true);
            }

            DocumentationStore.Root = m_PreviousRoot;
        }

        [TestCase(typeof(ComponentsPostprocessor), "Crate.prefab", "- [FixtureBehaviour](type:AssetsDocumentation.TestFixtures.FixtureBehaviour)")]
        [TestCase(typeof(PrefabPostprocessor), "Crate Variant.prefab", "- Changed Transform on Crate Variant/Lid")]
        [TestCase(typeof(PrefabPostprocessor), "Stack.prefab", "- Stack/Crate: [Crate](asset:")]
        [TestCase(typeof(HierarchyPostprocessor), "Stack.prefab", "- Crate *([Crate](asset:")]
        [TestCase(typeof(GameObjectSettingsPostprocessor), "Crate.prefab", "- **Layer:** Default")]
        [TestCase(typeof(TexturePostprocessor), "Swatch.png", "| Default | 2048 | automatic | Compressed |")]
        [TestCase(typeof(SpritePostprocessor), "Sprite.png", "| Sprite\\_0 | 0, 0, 16 × 16 | 0.5, 0.5 | none | none |")]
        [TestCase(typeof(ModelPostprocessor), "Cube.obj", "| default | 4 | 4 | 1 | 0 |")]
        [TestCase(typeof(MaterialPostprocessor), "Material.mat", "- **Shader:** Hidden/InternalErrorShader")]
        [TestCase(typeof(AudioClipPostprocessor), "Beep.wav", "- **Frequency:** 8,000 Hz")]
        [TestCase(typeof(AnimationClipPostprocessor), "Open.anim", "| 0.5 s | `Open` | — |")]
        [TestCase(typeof(DocumentedObjectsPostprocessor), "Crate.prefab", "- [Lid](asset:")]
        [TestCase(typeof(FolderContentsPostprocessor), "", "**Scenes:**\n\n- Level.unity\n- Other.unity")]
        public void BuiltIn_DescribesItsKindOfAsset(Type type, string file, string expected)
        {
            Object target = AssetDatabase.LoadMainAssetAtPath(file.Length == 0 ? k_Copy : $"{k_Copy}/{file}");
            if (type == typeof(DocumentedObjectsPostprocessor))
            {
                DocumentationStore.Document(((GameObject)target).transform.Find("Lid").gameObject, out _);
            }

            Assert.That(Generate(type, target), Does.Contain(expected));
        }

        [Test]
        public void Prefab_OnAnInstance_ListsOnlyItsOwnNestedPrefabs_EachLinkedToItsPrefab()
        {
            // Tower holds Stack, which holds Crate: an instance of Tower in a scene.
            var tower = new GameObject("Tower");
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Copy}/Stack.prefab"), tower.transform);
            GameObject towerPrefab = PrefabUtility.SaveAsPrefabAsset(tower, $"{k_Copy}/Tower.prefab");
            Object.DestroyImmediate(tower);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
            try
            {
                string prefab = Generate(typeof(PrefabPostprocessor), instance);
                Assert.That(prefab, Does.Contain("- Tower/Stack: [Stack](asset:" + AssetDatabase.AssetPathToGUID($"{k_Copy}/Stack.prefab") + ")"));
                Assert.That(prefab, Does.Not.Contain("Tower/Stack/Crate"), "Crate is nested in Stack and listed on its page.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void SerializedFields_ListTheChosenFields_OfAnAssetOrAScript()
        {
            var settings = AssetDatabase.LoadAssetAtPath<FixtureSettings>($"{k_Copy}/Settings.asset");
            string all = Generate(typeof(SerializedFieldsPostprocessor), settings);
            Assert.That(all, Does.Contain("| Speed | `float` | How fast it moves. | 2.5 |"));
            Assert.That(all, Does.Contain("| Temper | [`Mood`](type:AssetsDocumentation.Tests.FixtureSettings.Mood) |  | `Angry` |"));
            Assert.That(all, Does.Contain("| Names | `List`&lt;`string`&gt; |  | **2 items:** \"a\", \"b\" |"), "Generic names stay readable.");
            Assert.That(all, Does.Contain("[Notes](asset:" + AssetDatabase.AssetPathToGUID($"{k_Copy}/Notes.txt") + ")"));

            var chosen = new SerializedFieldsPostprocessor();
            JsonUtility.FromJsonOverwrite("{\"m_Values\":false,\"m_Fields\":[\"Temper\"]}", chosen);
            string one = chosen.Generate(new PostprocessContext(settings, AssetDatabase.AssetPathToGUID(k_Copy), chosen));
            Assert.That(one, Does.Contain("| Field | Type | Description |\n").And.Contain("| Temper |").And.Not.Contain("Speed"));

            // On a GameObject, adding it chooses the object's script, which it then finds by its file id.
            string script = Generate(typeof(SerializedFieldsPostprocessor), AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Copy}/Crate.prefab"));
            Assert.That(script, Does.Contain("Fields of [FixtureBehaviour](type:").And.Contain("| Delay | `float` | Seconds before the lid opens. | 1.5 |"));
        }

        // As when a user adds it: applies, is told it was added, then generates.
        private static string Generate(Type type, Object target)
        {
            var postprocessor = (DocumentationPostprocessor)Activator.CreateInstance(type);
            Assert.That(postprocessor.AppliesTo(target), Is.True, $"{type.Name} doesn't apply to {target.name}.");
            var context = new PostprocessContext(target, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(target)), postprocessor);
            postprocessor.OnAdded(context);
            return postprocessor.Generate(context);
        }

        // A mono 16-bit PCM WAV file of a sine tone.
        private static byte[] Wave(int sampleRate, int samples)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(samples * 2);
            for (int i = 0; i < samples; i++)
            {
                writer.Write((short)(Math.Sin(i * 0.3) * 8000));
            }

            return stream.ToArray();
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Documents copies of the fixtures in <c>Assets/TestFixtures/Documentation</c> and checks that documentation
    /// follows its objects through renames, moves and deletes without touching the project, and that links lead to
    /// their targets until those are deleted.
    /// </summary>
    internal sealed class DocumentationStoreTests
    {
        private const string k_Fixtures = "Assets/TestFixtures/Documentation";
        private const string k_Copy = "Assets/TestFixtures/DocumentationCopy";

        private readonly List<Scene> m_OpenedScenes = new List<Scene>();
        private string m_PreviousRoot;

        [SetUp]
        public void SetUp()
        {
            m_PreviousRoot = DocumentationStore.Root;
            DocumentationStore.Root = Path.Combine("Temp", "AssetsDocumentationTests", Guid.NewGuid().ToString("N"));
            Assert.That(AssetDatabase.CopyAsset(k_Fixtures, k_Copy), Is.True, "Couldn't copy the fixtures.");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Scene scene in m_OpenedScenes.Where(scene => scene.IsValid()))
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            m_OpenedScenes.Clear();
            AssetDatabase.DeleteAsset(k_Copy);
            if (Directory.Exists(DocumentationStore.Root))
            {
                Directory.Delete(DocumentationStore.Root, true);
            }

            DocumentationStore.Root = m_PreviousRoot;
        }

        [TestCase("Door", "# Door\n\nText.\n", "# Door\n\nText.\n")]
        [TestCase(" Spaced ", "---\nnot front matter\n---\n", "---\nnot front matter\n---\n")]
        [TestCase("Key: Value #1", "", "")]
        [TestCase("\"Quoted\" \\ back\nslash", "Windows\r\nline endings", "Windows\nline endings")]
        public void CompanionFormat_RoundTripsNameAndMarkdown(string name, string markdown, string expectedMarkdown)
        {
            var id = DocumentId.ForAsset("0123456789abcdef0123456789abcdef");
            string text = CompanionFormat.Write(new DocumentationEntry(id, name, markdown));
            DocumentationEntry read = CompanionFormat.Read(id, text);

            Assert.That(read.Name, Is.EqualTo(name));
            Assert.That(read.Markdown, Is.EqualTo(expectedMarkdown));
            Assert.That(text, Does.Not.Contain("\r"));
            if (name == "Door")
            {
                Assert.That(text, Does.StartWith("---\nname: Door\n---\n"), "A plain name is written without quotes.");
            }
        }

        [Test]
        public void Document_EachKindOfObject_IsStoredOutsideTheProject()
        {
            Scene level = OpenScene("Level.unity");
            DateTime sceneWritten = File.GetLastWriteTimeUtc(level.path);
            string[] assetsBefore = AssetDatabase.FindAssets(string.Empty, new[] { k_Copy });

            var targets = new Dictionary<Object, string>
            {
                { Load<TextAsset>("Notes.txt"), "Notes" },
                { AssetDatabase.LoadMainAssetAtPath(k_Copy), "DocumentationCopy" },
                { Find(level, "Door/Hinge"), "Hinge" },
                { Load<GameObject>("Crate.prefab").transform.Find("Lid").gameObject, "Lid" },
            };

            foreach (KeyValuePair<Object, string> target in targets)
            {
                DocumentationEntry entry = DocumentationStore.Document(target.Key, out string targetProblem);
                Assert.That(targetProblem, Is.Null);
                entry.Markdown = $"About {target.Value}.";
                DocumentationStore.Write(entry);

                DocumentationEntry read = DocumentationStore.Read(entry.Id);
                Assert.That(read.Name, Is.EqualTo(target.Value));
                Assert.That(read.Markdown, Is.EqualTo($"About {target.Value}."));
                Assert.That(DocumentationStore.PathOf(entry.Id), Does.StartWith(DocumentationStore.Root));
            }

            Assert.That(DocumentationStore.Document(Find(level, "Door").transform, out string problem), Is.Null, "Components aren't documented.");
            Assert.That(problem, Does.Contain("GameObject"));
            Assert.That(AssetDatabase.FindAssets(string.Empty, new[] { k_Copy }), Is.EquivalentTo(assetsBefore), "Documenting added assets.");
            Assert.That(level.isDirty, Is.False, "Documenting a scene object changed its scene.");
            Assert.That(File.GetLastWriteTimeUtc(level.path), Is.EqualTo(sceneWritten), "Documenting a scene object wrote its scene.");
        }

        [Test]
        public void DocumentTargets_FindTheObjectOfEachId_WhileItIsLoaded()
        {
            Scene level = OpenScene("Level.unity");
            GameObject stack = Load<GameObject>("Stack.prefab");
            Object[] targets =
            {
                Load<TextAsset>("Notes.txt"),
                AssetDatabase.LoadAssetAtPath<DefaultAsset>(k_Copy),
                FindIn(stack, "Stack/Crate/Lid"),
                Find(level, "Door/Hinge"),
                Find(level, "Crate/Lid"),
            };

            foreach (Object target in targets)
            {
                Assert.That(DocumentTargets.Find(IdOf(target)), Is.SameAs(target), target.name);
            }

            DocumentId hinge = IdOf(targets[3]);
            EditorSceneManager.CloseScene(level, true);
            Assert.That(DocumentTargets.Find(hinge), Is.Null, "An object of a closed scene isn't loaded.");
        }

        [Test]
        public void PrefabObjects_HaveTheSameIdInTheProjectWindowAndInPrefabMode()
        {
            AssertSameIds("Crate.prefab", "Crate", "Crate/Lid");
            AssertSameIds("Stack.prefab", "Stack", "Stack/Crate", "Stack/Crate/Lid");

            void AssertSameIds(string prefab, params string[] paths)
            {
                GameObject asset = Load<GameObject>(prefab);
                GameObject contents = PrefabUtility.LoadPrefabContents($"{k_Copy}/{prefab}");
                try
                {
                    foreach (string path in paths)
                    {
                        DocumentId inAsset = IdOf(FindIn(asset, path));
                        DocumentId inPrefabMode = IdOf(FindIn(contents, path));
                        Assert.That(inPrefabMode, Is.EqualTo(inAsset), path);
                        Assert.That(inAsset.IsAsset, Is.EqualTo(path == paths[0]), $"{path}: only the root is the prefab asset.");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }

        [Test]
        public void RenamesAndMoves_KeepDocumentation_AndUpdateNames()
        {
            Scene level = OpenScene("Level.unity");
            DocumentId notes = Document(Load<TextAsset>("Notes.txt"));
            DocumentId hinge = Document(Find(level, "Door/Hinge"));
            DocumentId lid = Document(Load<GameObject>("Crate.prefab").transform.Find("Lid").gameObject);

            AssetDatabase.CreateFolder(k_Copy, "Box");
            DocumentId box = Document(AssetDatabase.LoadMainAssetAtPath($"{k_Copy}/Box"));

            Assert.That(AssetDatabase.RenameAsset($"{k_Copy}/Notes.txt", "Readme"), Is.Empty);
            Assert.That(AssetDatabase.MoveAsset($"{k_Copy}/Readme.txt", $"{k_Copy}/Box/Readme.txt"), Is.Empty);
            Assert.That(AssetDatabase.RenameAsset($"{k_Copy}/Box", "Archive"), Is.Empty);

            Find(level, "Door/Hinge").name = "Pivot";
            EditorSceneManager.SaveScene(level);

            GameObject crate = PrefabUtility.LoadPrefabContents($"{k_Copy}/Crate.prefab");
            crate.transform.Find("Lid").name = "Cover";
            PrefabUtility.SaveAsPrefabAsset(crate, $"{k_Copy}/Crate.prefab");
            PrefabUtility.UnloadPrefabContents(crate);

            Assert.That(DocumentationStore.Read(notes)?.Name, Is.EqualTo("Readme"));
            Assert.That(DocumentationStore.Read(box)?.Name, Is.EqualTo("Archive"));
            Assert.That(DocumentationStore.Read(hinge)?.Name, Is.EqualTo("Pivot"));
            Assert.That(DocumentationStore.Read(lid)?.Name, Is.EqualTo("Cover"));
        }

        [UnityTest]
        public IEnumerator MovingAGameObjectToAnotherScene_MovesItsDocumentation()
        {
            Scene level = OpenScene("Level.unity");
            Scene other = OpenScene("Other.unity");
            GameObject door = Find(level, "Door");
            DocumentId doorInLevel = Document(door);
            DocumentId hingeInLevel = Document(Find(level, "Door/Hinge"));

            Undo.MoveGameObjectToScene(door, other, "Move Door");
            yield return null;
            yield return null;

            Assert.That(DocumentationStore.Exists(doorInLevel), Is.False);
            Assert.That(DocumentationStore.Exists(hingeInLevel), Is.False);
            Assert.That(DocumentationStore.Exists(IdOf(door)), Is.True);
            Assert.That(DocumentationStore.Exists(IdOf(door.transform.Find("Hinge").gameObject)), Is.True);
            Assert.That(IdOf(door).AssetGuid, Is.EqualTo(AssetDatabase.AssetPathToGUID(other.path)));
        }

        [Test]
        public void Deletes_RemoveAssetDocumentation_AndOrphansAreFoundOnRequest()
        {
            AssetDatabase.CreateFolder(k_Copy, "Box");
            Assert.That(AssetDatabase.MoveAsset($"{k_Copy}/Notes.txt", $"{k_Copy}/Box/Notes.txt"), Is.Empty);
            DocumentId box = Document(AssetDatabase.LoadMainAssetAtPath($"{k_Copy}/Box"));
            DocumentId notes = Document(AssetDatabase.LoadMainAssetAtPath($"{k_Copy}/Box/Notes.txt"));
            DocumentId lid = Document(Load<GameObject>("Crate.prefab").transform.Find("Lid").gameObject);
            Scene level = OpenScene("Level.unity");
            DocumentId door = Document(Find(level, "Door"));
            DocumentId hinge = Document(Find(level, "Door/Hinge"));
            var deletedOutsideUnity = DocumentId.ForAsset("00000000000000000000000000000abc");
            DocumentationStore.Write(new DocumentationEntry(deletedOutsideUnity, "Gone", "Its asset no longer exists."));

            Assert.That(AssetDatabase.DeleteAsset($"{k_Copy}/Box"), Is.True);
            Object.DestroyImmediate(Find(level, "Door/Hinge"));
            EditorSceneManager.SaveScene(level);
            GameObject crate = PrefabUtility.LoadPrefabContents($"{k_Copy}/Crate.prefab");
            Object.DestroyImmediate(crate.transform.Find("Lid").gameObject);
            PrefabUtility.SaveAsPrefabAsset(crate, $"{k_Copy}/Crate.prefab");
            PrefabUtility.UnloadPrefabContents(crate);

            Assert.That(DocumentationStore.Exists(box) || DocumentationStore.Exists(notes), Is.False, "Deleting a folder keeps documentation of it or its contents.");
            Assert.That(DocumentationStore.Exists(hinge) && DocumentationStore.Exists(lid), Is.True, "Documentation of a deleted object is removed only on request.");
            Assert.That(DocumentationStore.FindOrphans(), Is.EquivalentTo(new[] { hinge, lid, deletedOutsideUnity }));
            Assert.That(DocumentationStore.RemoveOrphans(), Is.EqualTo(3));
            Assert.That(DocumentationStore.Exists(door), Is.True);
            Assert.That(DocumentationStore.GetDocumentedAssets(), Is.EquivalentTo(new[] { door.AssetGuid }));
        }

        private T Load<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{k_Copy}/{name}");

        [TestCase("asset:18044f776a9609a189a16c37330f9023", true)]
        [TestCase("asset:18044f776a9609a189a16c37330f9023/2061453613180281307", true)]
        [TestCase("type:Game.Pool`1", true)]
        [TestCase("member:Game.Player.#ctor", true)]
        [TestCase("file:Docs/User guide.md", true)]
        [TestCase("asset:not-a-guid", false)]
        [TestCase("asset:18044f776a9609a189a16c37330f9023/0", false)]
        [TestCase("https://unity.com", false)]
        [TestCase("type:", false)]
        public void Link_ParsesOnlyItsOwnSchemes_AndWritesBackTheSameUrl(string url, bool isLink)
        {
            Assert.That(Link.TryParse(url, out Link link), Is.EqualTo(isLink));
            if (isLink)
            {
                Assert.That(link.Url, Is.EqualTo(url));
            }
        }

        [Test]
        public void Links_LeadToTheirTargets_AndShowAsBrokenOnceTheyAreDeleted()
        {
            Scene level = OpenScene("Level.unity");
            Object[] objects = { Load<TextAsset>("Notes.txt"), Load<GameObject>("Crate.prefab").transform.Find("Lid").gameObject, Find(level, "Door/Hinge") };
            Link[] objectLinks = objects.Select(target => Parsed(LinkAuthoring.LinkFor(target, out _, out string problem) ?? throw new AssertionException(problem))).ToArray();
            Link type = Parsed(Link.ForType(typeof(LinkedType)));
            Link member = Parsed(Link.ForMember(typeof(LinkedType).GetMethod(nameof(LinkedType.Jump))));
            Link file = Parsed(Link.ForFile($"{k_Copy}/Notes.txt"));

            for (int i = 0; i < objects.Length; i++)
            {
                Assert.That(LinkTargets.Find(objectLinks[i]), Is.SameAs(objects[i]), objects[i].name);
            }

            Assert.That(new[] { type, member, file }.Concat(objectLinks).Where(link => !LinkTargets.Exists(link, out _)), Is.Empty);
            MonoScript script = ProjectTypes.ScriptOf(typeof(LinkedType), out int line);
            Assert.That(AssetDatabase.GetAssetPath(script), Does.EndWith("DocumentationStoreTests.cs"));
            Assert.That(line, Is.GreaterThan(0), "A type declared beside others is found by its declaration.");

            AssetDatabase.DeleteAsset($"{k_Copy}/Notes.txt");
            Object.DestroyImmediate(Find(level, "Door/Hinge"));
            EditorSceneManager.SaveScene(level);
            EditorSceneManager.CloseScene(level, true);
            GameObject crate = PrefabUtility.LoadPrefabContents($"{k_Copy}/Crate.prefab");
            Object.DestroyImmediate(crate.transform.Find("Lid").gameObject);
            PrefabUtility.SaveAsPrefabAsset(crate, $"{k_Copy}/Crate.prefab");
            PrefabUtility.UnloadPrefabContents(crate);
            Link missingType = Parsed(Link.TryParse("type:AssetsDocumentation.Tests.NoSuchType", out Link parsed) ? parsed : default);

            Assert.That(objectLinks.Append(file).Append(missingType).Where(link => LinkTargets.Exists(link, out _)), Is.Empty, "Links to deleted targets still resolve.");
            var problems = new List<string>();
            MarkdownRenderer.Render(LinkAuthoring.Markdown("Notes", objectLinks[0]) + " and " + LinkAuthoring.Markdown("Player", type), problems);
            Assert.That(problems, Has.Count.EqualTo(1).And.Some.Contains("is broken: its asset no longer exists"));

            static Link Parsed(Link link) => Link.TryParse(link.Url, out Link read) ? read : throw new AssertionException("Couldn't read back " + link.Url);
        }

        /// <summary>A type for links to point at; declared beside the tests, so finding its script needs the source scan.</summary>
        internal sealed class LinkedType
        {
            public void Jump()
            {
            }
        }

        private Scene OpenScene(string name)
        {
            Scene scene = EditorSceneManager.OpenScene($"{k_Copy}/{name}", OpenSceneMode.Additive);
            m_OpenedScenes.Add(scene);
            return scene;
        }

        private static GameObject Find(Scene scene, string path)
        {
            string[] names = path.Split('/');
            GameObject root = scene.GetRootGameObjects().First(gameObject => gameObject.name == names[0]);
            return FindIn(root, path);
        }

        private static GameObject FindIn(GameObject root, string path)
        {
            string childPath = string.Join("/", path.Split('/').Skip(1));
            return childPath.Length == 0 ? root : root.transform.Find(childPath).gameObject;
        }

        private static DocumentId IdOf(Object target)
        {
            Assert.That(DocumentId.TryGet(target, out DocumentId id, out string problem), Is.True, problem);
            return id;
        }

        private static DocumentId Document(Object target)
        {
            DocumentationEntry entry = DocumentationStore.Document(target, out string problem);
            Assert.That(entry, Is.Not.Null, problem);
            return entry.Id;
        }
    }
}

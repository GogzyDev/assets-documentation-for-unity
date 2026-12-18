using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Documents copies of the fixtures in <c>Assets/TestFixtures/Documentation</c> and checks that documentation
    /// follows its objects through renames, moves and deletes without touching the project, that links lead to their
    /// targets until those are deleted, and that generated sections go out of date only when what they read changes.
    /// </summary>
    internal sealed class DocumentationStoreTests
    {
        private const string k_Fixtures = "Assets/TestFixtures/Documentation";
        private const string k_Copy = "Assets/TestFixtures/DocumentationCopy";

        private readonly List<Scene> m_OpenedScenes = new List<Scene>();
        private string m_PreviousRoot;
        private string m_PreviousGenerated;

        [SetUp]
        public void SetUp()
        {
            m_PreviousRoot = DocumentationStore.Root;
            DocumentationStore.Root = Path.Combine("Temp", "AssetsDocumentationTests", Guid.NewGuid().ToString("N"));
            m_PreviousGenerated = GeneratedSections.Folder;
            GeneratedSections.Folder = Path.Combine(DocumentationStore.Root, "Generated");
            Assert.That(AssetDatabase.CopyAsset(k_Fixtures, k_Copy), Is.True, "Couldn't copy the fixtures.");
        }

        [TearDown]
        public void TearDown()
        {
            CloseScenes();
            AssetDatabase.DeleteAsset(k_Copy);
            if (Directory.Exists(DocumentationStore.Root))
            {
                Directory.Delete(DocumentationStore.Root, true);
            }

            DocumentationStore.Root = m_PreviousRoot;
            GeneratedSections.Folder = m_PreviousGenerated;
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

        // The public API end to end, as a tool would use it, for a loaded prefab and an object in a closed scene.
        [Test]
        public void PublicApi_DocumentsWritesReadsAndRemoves_LoadedObjectsAndObjectsInClosedScenes()
        {
            var crate = Load<GameObject>("Crate.prefab");
            GameObject lid = crate.transform.Find("Lid").gameObject;
            Assert.That(Documentation.IsDocumented(crate), Is.False);

            DocumentId id = Documentation.Document(crate);
            Assert.That(Documentation.GetMarkdown(id), Is.Empty);
            Assert.That(DocumentId.TryParse(id.ToString(), out DocumentId parsed) && parsed == id, Is.True, "An id doesn't read back from its link form.");

            Documentation.SetMarkdown(crate, $"Holds {Documentation.Link(lid)}.");
            Assert.That(Documentation.GetMarkdown(crate), Does.StartWith("Holds [Lid](asset:" + id.AssetGuid + "/"));
            Documentation.AddPostprocessor(crate, new ComponentsPostprocessor());
            Assert.Throws<ArgumentException>(() => Documentation.AddPostprocessor(crate, new TexturePostprocessor()), "A postprocessor that doesn't apply was added.");
            Assert.That(Documentation.HasOutOfDateSections(id) && Documentation.RefreshGeneratedSections(id), Is.True);
            Assert.That(Documentation.GetMarkdown(id, includeGenerated: true), Does.Contain("Holds [Lid]").And.Contain("## Components"));

            // An object in a closed scene: found and named through its scene, loaded in the background.
            DocumentId hinge = DocumentId.TryGet(Find(OpenScene("Level.unity"), "Door/Hinge"), out DocumentId hingeId, out _) ? hingeId : default;
            CloseScenes();
            Documentation.SetMarkdown(hinge, "Squeaks.");
            Documentation.AddPostprocessor(hinge, new GameObjectSettingsPostprocessor());
            Assert.That(Documentation.Find(hinge), Is.Null);
            Assert.That(Documentation.GetName(hinge), Is.EqualTo("Hinge"));
            Assert.That(Documentation.GetPostprocessors(hinge).Single(), Is.InstanceOf<GameObjectSettingsPostprocessor>());
            Assert.That(Documentation.GetDocumented(k_Copy), Is.EquivalentTo(new[] { id, hinge }));
            Assert.That(Documentation.GetDocumented($"{k_Copy}/Crate.prefab"), Is.EqualTo(new[] { id }));

            Documentation.SetPostprocessors(id, Array.Empty<DocumentationPostprocessor>());
            Assert.That(Documentation.GetPostprocessors(id), Is.Empty);
            Assert.That(Documentation.Remove(crate) && !Documentation.IsDocumented(id) && !Documentation.Remove(id), Is.True);
            Assert.Throws<ArgumentException>(() => Documentation.Document(default(DocumentId)));
            Assert.That(Documentation.Link(typeof(Transform).GetProperty("position")), Does.Contain("ScriptReference/Transform-position.html"));
        }

        // The CI gate: what fails Check, what fails it only with -warningsAsErrors, and that fixing everything passes it.
        [Test]
        public void Check_FailsOnBrokenLinks_AndOnOrphansAndStaleSectionsOnlyWithWarningsAsErrors()
        {
            LogAssert.ignoreFailingMessages = true;
            var crate = Load<GameObject>("Crate.prefab");
            Documentation.SetMarkdown(crate, "Uses [nothing](type:Game.Missing) and [notes](file:Assets/Missing.txt).");
            Documentation.AddPostprocessor(crate, new ComponentsPostprocessor());
            var orphan = DocumentId.ForAsset("00000000000000000000000000000abc");
            DocumentationStore.Write(new DocumentationEntry(orphan, "Gone", string.Empty));

            List<ExportProblem> problems = DocumentationCheck.Run();
            Assert.That(problems.Count(p => p.Level == ExportProblemLevel.Error), Is.EqualTo(2), string.Join("\n", problems));
            Assert.That(problems.Count(p => p.Level == ExportProblemLevel.Warning), Is.EqualTo(2), string.Join("\n", problems));
            Assert.That(DocumentationCommandLine.RunCheck(Array.Empty<string>()), Is.EqualTo(DocumentationCommandLine.EXIT_FAILED));

            Documentation.SetMarkdown(crate, "Fine.");
            Assert.That(DocumentationCommandLine.RunCheck(Array.Empty<string>()), Is.EqualTo(DocumentationCommandLine.EXIT_SUCCEEDED), "Warnings fail the check.");
            Assert.That(DocumentationCommandLine.RunCheck(new[] { "-warningsAsErrors" }), Is.EqualTo(DocumentationCommandLine.EXIT_FAILED));

            Documentation.RefreshGeneratedSections();
            Documentation.Remove(orphan);
            Assert.That(DocumentationCheck.Run(), Is.Empty);
        }

        // The events contract: what's raised for each change and in what order, handlers that call the API (the
        // default-postprocessors use case), a failing handler, the move pair, and an export a handler stops. Also that an
        // open edit window with unsaved text keeps a postprocessor a handler added when it saves.
        [UnityTest]
        public IEnumerator Events_AreRaisedForEveryChange_AndHandlersMayCallTheApi()
        {
            var log = new List<string>();
            bool thrown = false;
            Action<DocumentedEventArgs> failing = _ =>
            {
                if (!thrown)
                {
                    thrown = true;
                    throw new InvalidOperationException("A broken handler.");
                }
            };
            Action<DocumentedEventArgs> documented = e =>
            {
                log.Add($"Documented {Documentation.GetName(e.Id)} moved:{e.Moved} target:{e.Target != null}");
                if (!e.Moved && e.Target is GameObject)
                {
                    Documentation.AddPostprocessor(e.Id, new ComponentsPostprocessor());
                }
            };
            Action<UndocumentedEventArgs> undocumented = e => log.Add($"Undocumented moved:{e.Moved}");
            Action<SavedEventArgs> saved = e => log.Add($"Saved {e.Markdown}");
            Action<PostprocessorsChangedEventArgs> postprocessors = e => log.Add($"Postprocessors {Documentation.GetPostprocessors(e.Id).Count}");
            Action<SectionsGeneratedEventArgs> generated = e => log.Add("Generated");
            Action<ExportStartingEventArgs> starting = e => e.Fail("Not today.");
            Action<ExportResult> finished = r => log.Add($"Finished {r.Succeeded}");
            DocumentationEvents.Documented += failing;
            DocumentationEvents.Documented += documented;
            DocumentationEvents.Undocumented += undocumented;
            DocumentationEvents.Saved += saved;
            DocumentationEvents.PostprocessorsChanged += postprocessors;
            DocumentationEvents.SectionsGenerated += generated;
            DocumentationEvents.ExportStarting += starting;
            DocumentationEvents.ExportFinished += finished;
            DocumentationEditWindow window = null;
            try
            {
                LogAssert.Expect(LogType.Exception, new Regex("A broken handler"));
                var crate = Load<GameObject>("Crate.prefab");
                DocumentId id = Documentation.Document(crate);
                Documentation.SetMarkdown(id, "Text.");
                Documentation.SetMarkdown(id, "Text.");
                Documentation.RefreshGeneratedSections(id);
                DocumentId moved = DocumentId.ForAsset(AssetDatabase.AssetPathToGUID($"{k_Copy}/Notes.txt"));
                Assert.That(DocumentationStore.Move(id, moved), Is.True);
                Assert.That(Documentation.GetPostprocessors(moved), Has.Count.EqualTo(1), "Postprocessors don't move with the documentation.");
                Documentation.Remove(moved);
                Assert.That(DocumentationExporter.Export().Succeeded, Is.False);
                Assert.That(DocumentationExporter.LastResult.Message, Does.Contain("Not today."));
                Assert.That(log, Is.EqualTo(new[]
                {
                    "Documented Crate moved:False target:True",
                    "Postprocessors 1",
                    "Saved Text.",
                    "Generated",
                    "Documented Crate moved:True target:True",
                    "Undocumented moved:True",
                    "Undocumented moved:False",
                    "Finished False",
                }));

                // A postprocessor added by code while the edit window has unsaved postprocessor changes survives Save.
                DocumentId again = Documentation.Document(crate);
                window = DocumentationEditWindow.Open(again);
                Button remove = window.rootVisualElement.Query<Button>().Where(b => b.tooltip == "Remove").First();
                remove.Focus();
                remove.SendEvent(NavigationSubmitEvent.GetPooled());
                for (int frame = 0; frame < 10 && !window.hasUnsavedChanges; frame++)
                {
                    window.Repaint();
                    yield return null;
                }

                Assert.That(window.hasUnsavedChanges, Is.True);
                Documentation.AddPostprocessor(again, new ComponentsPostprocessor());
                window.SaveChanges();
                Assert.That(Documentation.GetPostprocessors(again), Has.Count.EqualTo(1), "Saving the window drops a postprocessor added meanwhile.");
            }
            finally
            {
                if (window != null)
                {
                    window.Close();
                }

                DocumentationEvents.Documented -= failing;
                DocumentationEvents.Documented -= documented;
                DocumentationEvents.Undocumented -= undocumented;
                DocumentationEvents.Saved -= saved;
                DocumentationEvents.PostprocessorsChanged -= postprocessors;
                DocumentationEvents.SectionsGenerated -= generated;
                DocumentationEvents.ExportStarting -= starting;
                DocumentationEvents.ExportFinished -= finished;
            }
        }

        // What the CLI's --target accepts. Expected is the name the object is documented under, or null when the target
        // is refused; resolving the id's own asset: link must give it back.
        [TestCase("Crate.prefab", "Crate")]
        [TestCase("Crate.prefab#Lid", "Lid")]
        [TestCase("Level.unity#Door/Hinge", "Hinge")]
        [TestCase("Level.unity#Hinge", null)]
        [TestCase("Crate.prefab#Nothing", null)]
        [TestCase("Notes.txt#Lid", null)]
        [TestCase("Missing.prefab", null)]
        [TestCase("asset:not-a-guid", null)]
        [TestCase("", null)]
        public void Target_ResolvesPathsHierarchyPathsAndLinks(string target, string expected)
        {
            string text = target.Length == 0 || target.StartsWith("asset:") ? target : $"{k_Copy}/{target}";
            bool resolved = DocumentTarget.TryResolve(text, out DocumentId id, out string problem);
            Assert.That(resolved, Is.EqualTo(expected != null), problem);
            if (!resolved)
            {
                Assert.That(problem, Is.Not.Empty);
                return;
            }

            Documentation.Document(id);
            Assert.That(Documentation.GetName(id), Is.EqualTo(expected));
            Assert.That(DocumentTarget.TryResolve(id.ToString(), out DocumentId again, out _) && again == id, Is.True);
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

        [Test]
        public void GeneratedSections_GoOutOfDateOnlyWhenWhatTheyReadChanges_FoundWithoutLoadingTheScene()
        {
            string notes = $"{k_Copy}/Notes.txt";
            Scene level = OpenScene("Level.unity");
            string levelPath = level.path;
            DocumentId door = Document(Find(level, "Door"));
            DocumentId hinge = Document(Find(level, "Door/Hinge"));
            // The copied scene still places the original prefab: copies keep their references. Place the copy.
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Crate.prefab"), level);
            EditorSceneManager.SaveScene(level);
            DocumentId crate = Document(placed);
            PostprocessorStore.Add(door, new ReadsAssetPostprocessor { Path = notes });
            PostprocessorStore.Add(hinge, new ReadsAssetPostprocessor());
            PostprocessorStore.Add(crate, new ReadsAssetPostprocessor());
            CloseScenes();
            string scene = door.AssetGuid;

            Assert.That(GeneratedSections.FindStale(scene), Is.EquivalentTo(new[] { door, hinge, crate }), "Nothing was generated yet.");
            Assert.That(GeneratedSections.Refresh(scene), Is.True, "Generating loads the closed scene.");
            Assert.That(GeneratedSections.FindStale(scene), Is.Empty);
            Assert.That(SectionOf(door), Does.Contain("Door read: A text asset to document."));

            // What a section read changed: only that section, found from hashes with the scene closed.
            int previewScenes = EditorSceneManager.previewSceneCount;
            File.WriteAllText(notes, "Changed.");
            AssetDatabase.ImportAsset(notes);
            PostprocessorStore.Forget(scene);
            Assert.That(GeneratedSections.FindStale(scene), Is.EqualTo(new[] { door }), "Postprocessors read back from disk.");
            Assert.That(SectionOf(door), Does.Contain("A text asset to document."), "Checking generated nothing.");
            Assert.That(SceneManager.GetSceneByPath(levelPath).isLoaded, Is.False, "Checking opened the scene.");
            Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(previewScenes), "Checking left a preview scene open.");

            // A prefab placed in the scene changed, which doesn't change the scene itself.
            GameObject contents = PrefabUtility.LoadPrefabContents($"{k_Copy}/Crate.prefab");
            contents.AddComponent<BoxCollider>();
            PrefabUtility.SaveAsPrefabAsset(contents, $"{k_Copy}/Crate.prefab");
            PrefabUtility.UnloadPrefabContents(contents);
            Assert.That(GeneratedSections.FindStale(scene), Is.EquivalentTo(new[] { door, crate }));

            // Settings changed.
            ((ReadsAssetPostprocessor)PostprocessorStore.Get(hinge)[0]).Setting = 2;
            PostprocessorStore.Save(scene);
            Assert.That(GeneratedSections.FindStale(scene), Is.EquivalentTo(new[] { door, hinge, crate }));

            Assert.That(GeneratedSections.Refresh(scene), Is.True);
            Assert.That(GeneratedSections.FindStale(scene), Is.Empty);
            Assert.That(SectionOf(door), Does.Contain("Door read: Changed."));
        }

        [Test]
        public void EachKindOfDependency_StalesOnlyTheSectionThatDeclaredIt()
        {
            AssetDatabase.CreateFolder(k_Copy, "Sub");
            string settings = Path.Combine(DocumentationStore.Root, "Settings.asset");
            Directory.CreateDirectory(DocumentationStore.Root);
            File.WriteAllText(settings, "a");
            DocumentId notes = Document(Load<TextAsset>("Notes.txt"));
            var declared = new Dictionary<string, string>
            {
                { "link", $"{k_Copy}/Crate.prefab" },
                { "folder", $"{k_Copy}/Sub" },
                { "documentation", $"{k_Copy}/Crate.prefab" },
                { "file", settings },
                { "materials", null },
            };
            foreach (KeyValuePair<string, string> pair in declared)
            {
                PostprocessorStore.Add(notes, new DeclaresPostprocessor { Kind = pair.Key, Path = pair.Value });
            }

            Assert.That(GeneratedSections.Refresh(notes.AssetGuid), Is.True);
            ExpectStale();

            AssetDatabase.RenameAsset($"{k_Copy}/Crate.prefab", "Box");
            ExpectStale("link");
            File.WriteAllText($"{k_Copy}/Sub/New.txt", "new");
            AssetDatabase.ImportAsset($"{k_Copy}/Sub/New.txt");
            ExpectStale("folder");
            Document(Load<GameObject>("Box.prefab"));
            ExpectStale("documentation");
            File.WriteAllText(settings, "b");
            ExpectStale("file");
            AssetDatabase.CreateAsset(new Material(Shader.Find("Hidden/InternalErrorShader")), $"{k_Copy}/New.mat");
            ExpectStale("materials");

            // Each section's text is its kind; generating again makes all of them current.
            void ExpectStale(params string[] kinds)
            {
                Assert.That(GeneratedSections.Get(notes).Where(section => section.Stale).Select(section => section.Markdown), Is.EquivalentTo(kinds));
                GeneratedSections.Refresh(notes.AssetGuid);
            }
        }

        /// <summary>Declares one kind of dependency, named by <see cref="Kind"/>. Never offered: it applies to nothing.</summary>
        [Serializable]
        internal sealed class DeclaresPostprocessor : DocumentationPostprocessor
        {
            public string Kind;
            public string Path;

            public override bool AppliesTo(Object target) => false;

            public override string Generate(PostprocessContext context)
            {
                switch (Kind)
                {
                    case "link":
                        context.Link(AssetDatabase.LoadMainAssetAtPath(Path));
                        break;
                    case "folder":
                        context.DependsOnFolder(Path);
                        break;
                    case "documentation":
                        context.DependsOnDocumentation(AssetDatabase.LoadMainAssetAtPath(Path));
                        break;
                    case "file":
                        context.DependsOnFile(Path);
                        break;
                    case "materials":
                        context.DependsOnAssetsOfType(typeof(Material));
                        break;
                }

                return Kind;
            }
        }

        /// <summary>A postprocessor that reads an asset, to test dependency tracking. Never offered: it applies to nothing.</summary>
        [Serializable]
        internal sealed class ReadsAssetPostprocessor : DocumentationPostprocessor
        {
            public string Path;
            public int Setting;

            public override bool AppliesTo(Object target) => false;

            public override string Generate(PostprocessContext context)
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(Path ?? string.Empty);
                context.DependsOnAsset(asset);
                return $"{context.Target.name} read: {(asset != null ? asset.text.Trim() : "nothing")} ({Setting})";
            }
        }

        private static string SectionOf(DocumentId id) => GeneratedSections.Get(id).Single().Markdown;

        private void CloseScenes()
        {
            foreach (Scene scene in m_OpenedScenes.Where(scene => scene.IsValid()))
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            m_OpenedScenes.Clear();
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

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Exports documentation of the fixtures in <c>Assets/TestFixtures/Documentation</c> and checks the files and
    /// links each link style writes, and that a later export deletes only the pages it no longer has.
    /// </summary>
    internal sealed class ExportTests
    {
        private const string k_Fixtures = "Assets/TestFixtures/Documentation";
        private const string k_Image = "Assets/TestFixtures/Rendering/Swatch.png";
        private const string k_Notes = k_Fixtures + "/Notes.txt";

        private string m_PreviousRoot;
        private string m_PreviousGenerated;
        private string m_PreviousReport;
        private string m_Output;
        private DocumentId m_Folder;
        private DocumentId m_Crate;
        private DocumentId m_Spawn;
        private DocumentId m_Exit;

        [SetUp]
        public void SetUp()
        {
            m_PreviousRoot = DocumentationStore.Root;
            m_PreviousGenerated = GeneratedSections.Folder;
            m_PreviousReport = ExportReport.LastReportPath;
            DocumentationStore.Root = Path.Combine("Temp", "AssetsDocumentationTests", Guid.NewGuid().ToString("N"));
            GeneratedSections.Folder = Path.Combine(DocumentationStore.Root, "Generated");
            ExportReport.LastReportPath = Path.Combine(DocumentationStore.Root, "LastExport.json");

            // In the project folder, so links to the original files have a known relative path; Temp is refused.
            m_Output = "ExportTests-" + Guid.NewGuid().ToString("N");

            string level = AssetDatabase.AssetPathToGUID(k_Fixtures + "/Level.unity");
            string stack = AssetDatabase.AssetPathToGUID(k_Fixtures + "/Stack.prefab");
            m_Folder = DocumentId.ForAsset(AssetDatabase.AssetPathToGUID(k_Fixtures));
            m_Crate = DocumentId.ForAsset(AssetDatabase.AssetPathToGUID(k_Fixtures + "/Crate.prefab"));
            DocumentId.TryParse(level, "1001", out m_Spawn);
            DocumentId.TryParse(level, "1002", out m_Exit);

            Write(m_Folder, "Documentation", "# Fixtures\n\nThe folder's own page.");
            Write(m_Crate, "Crate", "Spawns at [the spawn](asset:" + level + "/1001). "
                + "Not [Stack](asset:" + stack + "), which has no page. "
                + "Scripted by [ExportTests](type:AssetsDocumentation.Tests.ExportTests), "
                + "see [SetUp](member:AssetsDocumentation.Tests.ExportTests.SetUp) and [Notes](file:" + k_Notes + ").\n\n"
                + "![Swatch](" + k_Image + ")\n\n`[code](asset:" + stack + ")` stays.");
            Write(m_Spawn, "Spawn", "Where the player starts.");
            Write(m_Exit, "Exit", "Where the level ends.");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(DocumentationStore.Root))
            {
                Directory.Delete(DocumentationStore.Root, true);
            }

            if (Directory.Exists(m_Output))
            {
                Directory.Delete(m_Output, true);
            }

            DocumentationStore.Root = m_PreviousRoot;
            GeneratedSections.Folder = m_PreviousGenerated;
            ExportReport.LastReportPath = m_PreviousReport;
        }

        // {crate}, {spawn} stand for the uids and {spawn-id} for the spawn's id in links, since GUIDs differ per checkout.
        [TestCase(AssetLinkStyle.RelativePath, CodeLinkStyle.Xref, ProjectFileHandling.Copy, new[]
        {
            "[the spawn](Level/Spawn.md)",
            "Not Stack, which",
            "[ExportTests](xref:AssetsDocumentation.Tests.ExportTests)",
            "[SetUp](xref:AssetsDocumentation.Tests.ExportTests.SetUp*)",
            "[Notes](../../media/TestFixtures/Documentation/Notes.txt)",
            "![Swatch](../../media/TestFixtures/Rendering/Swatch.png)",
            "`[code](asset:",
        })]
        [TestCase(AssetLinkStyle.Xref, CodeLinkStyle.UrlPattern, ProjectFileHandling.LinkToOriginal, new[]
        {
            "[the spawn](xref:{spawn})",
            "[ExportTests](https://example.com/api/AssetsDocumentation.Tests.ExportTests.html)",
            "[SetUp](https://example.com/api/AssetsDocumentation.Tests.ExportTests.SetUp.html)",
            "[Notes](../../../" + k_Notes + ")",
            "![Swatch](../../../" + k_Image + ")",
        })]
        [TestCase(AssetLinkStyle.RelativePath, CodeLinkStyle.PlainText, ProjectFileHandling.Copy, new[]
        {
            "Scripted by ExportTests, see SetUp and",
        })]
        public void Export_WritesAPagePerDocumentedObject_WithLinksInTheChosenStyle(AssetLinkStyle assetLinks, CodeLinkStyle codeLinks, ProjectFileHandling files, string[] expected)
        {
            ExportProfile profile = Profile().With(assetLinks: assetLinks, codeLinks: codeLinks, projectFiles: files, writeToc: true);

            ExportReport report = Exporter.Run(profile);

            Assert.That(report.Succeeded, Is.True, report.Message);
            Assert.That(report.Errors, Is.Zero, string.Join("\n", report.Problems));
            var pages = new[]
            {
                "index.md",
                "TestFixtures/index.md",
                "TestFixtures/Documentation/index.md",
                "TestFixtures/Documentation/Crate.md",
                "TestFixtures/Documentation/Level/index.md",
                "TestFixtures/Documentation/Level/Spawn.md",
                "TestFixtures/Documentation/Level/Exit.md",
                "toc.yml",
            };
            var copies = new[] { "media/TestFixtures/Rendering/Swatch.png", "media/TestFixtures/Documentation/Notes.txt" };
            Assert.That(Files(), Is.EquivalentTo(files == ProjectFileHandling.Copy ? pages.Concat(copies) : pages));

            string crate = File.ReadAllText(Path.Combine(m_Output, "TestFixtures/Documentation/Crate.md"));
            Assert.That(crate, Does.StartWith($"---\nuid: asset.{m_Crate.AssetGuid}\ntitle: \"Crate\"\n---\n\n# Crate\n\n"));
            foreach (string text in expected)
            {
                Assert.That(crate, Does.Contain(text.Replace("{spawn}", $"asset.{m_Spawn.AssetGuid}.{m_Spawn.Key}")));
            }

            // The folder's page opens with its own title, so it gets no second one; the scene's page is generated.
            string folder = File.ReadAllText(Path.Combine(m_Output, "TestFixtures/Documentation/index.md"));
            Assert.That(folder, Does.Contain("---\n\n# Fixtures\n\nThe folder's own page."));
            string level = File.ReadAllText(Path.Combine(m_Output, "TestFixtures/Documentation/Level/index.md"));
            Assert.That(level, Does.Contain("- [Exit](Exit.md)\n- [Spawn](Spawn.md)"));
            Assert.That(report.Problems.Single().Message, Does.Contain("Stack.prefab, which has no exported page"));
        }

        [Test]
        public void ExportAgain_AfterADelete_DeletesOnlyThatPage_AndLeavesOtherFilesAlone()
        {
            ExportProfile profile = Profile();
            Exporter.Run(profile);
            string handWritten = Path.Combine(m_Output, "TestFixtures/Documentation/Level/Notes.md");
            File.WriteAllText(handWritten, "Written by hand.");
            string[] before = Files();

            DocumentationStore.Delete(m_Exit);
            ExportReport report = Exporter.Run(profile);

            Assert.That(report.Deleted, Is.EqualTo(new[] { "TestFixtures/Documentation/Level/Exit.md" }));
            Assert.That(report.Written, Is.EqualTo(new[] { "TestFixtures/Documentation/Level/index.md" }), "Only the list of the scene's pages changed.");
            Assert.That(Files(), Is.EquivalentTo(before.Where(f => f != "TestFixtures/Documentation/Level/Exit.md")));
            Assert.That(File.ReadAllText(handWritten), Is.EqualTo("Written by hand."));
        }

        private ExportProfile Profile() => new ExportProfile().With(outputFolder: m_Output, includeFolders: new[] { k_Fixtures });

        private string[] Files() => Directory.EnumerateFiles(m_Output, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(m_Output, f).Replace('\\', '/'))
            .Where(f => f != Exporter.MANIFEST_FILE)
            .ToArray();

        private static void Write(DocumentId id, string name, string markdown) => DocumentationStore.Write(new DocumentationEntry(id, name, markdown));
    }
}

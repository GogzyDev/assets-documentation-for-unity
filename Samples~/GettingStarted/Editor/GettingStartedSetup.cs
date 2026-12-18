using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace AssetsDocumentation.Samples.GettingStarted
{
    /// <summary>
    /// Copies the sample's documentation into the project. Documentation lives in the AssetsDocumentation folder next to
    /// Assets, which a sample can't import into, so the sample carries it in Pages~ (a folder Unity doesn't import) and
    /// copies it on request. The sample's assets keep their GUIDs when imported, so the pages find them.
    /// </summary>
    internal static partial class GettingStartedSetup
    {
        private const string k_Menu = "Window/Assets Documentation/Samples/Set Up Getting Started";
        private const string k_ProjectFolder = "AssetsDocumentation";
        private const string k_Assembly = "AssetsDocumentation.Samples.GettingStarted";

        // Per project, so declining in one project doesn't stop the question in another.
        private static string DeclinedKey => $"AssetsDocumentation.Samples.GettingStarted.Declined:{Path.GetFullPath(".")}";

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            // Inside Packages/ this is the package's own copy, not an imported sample.
            string sample = SampleFolder();
            if (Application.isBatchMode || sample == null || !sample.StartsWith("Assets/") || EditorPrefs.GetBool(DeclinedKey))
            {
                return;
            }

            if (MissingFiles(sample).Count > 0)
            {
                EditorApplication.delayCall += Ask;
            }
        }

        private static void Ask()
        {
            if (EditorUtility.DisplayDialog("Assets Documentation Sample",
                "The Getting Started sample comes with documentation for its assets. Copy it into this project's "
                + "AssetsDocumentation folder now?\n\nYou can do it later from " + k_Menu.Replace("/", " > ") + ".",
                "Set Up", "Not Now"))
            {
                SetUp();
            }
            else
            {
                EditorPrefs.SetBool(DeclinedKey, true);
            }
        }

        [MenuItem(k_Menu)]
        private static void SetUp()
        {
            string sample = SampleFolder();
            List<string> missing = MissingFiles(sample);
            foreach (string file in missing)
            {
                string target = Path.Combine(k_ProjectFolder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(Path.Combine(sample, "Pages~", file), target);
            }

            Debug.Log(missing.Count > 0
                ? $"Copied the Getting Started sample's documentation ({missing.Count} files) into {k_ProjectFolder}/. "
                  + "Select the sample's assets to read it, or open Window > Assets Documentation > Project Documentation."
                : "The Getting Started sample's documentation is already in this project.");
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.ExecuteMenuItem("Window/Assets Documentation/Project Documentation");
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath($"{sample}/Data/Forest Spawns.asset");
        }

        /// <summary>The sample's files not yet in the project; files already there are never replaced.</summary>
        private static List<string> MissingFiles(string sample)
        {
            string pages = Path.Combine(sample, "Pages~");
            if (!Directory.Exists(pages))
            {
                return new List<string>();
            }

            return Directory.GetFiles(pages, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(pages, file))
                .Where(file => !File.Exists(Path.Combine(k_ProjectFolder, file)))
                .ToList();
        }

        /// <summary>The sample's folder relative to the project, wherever it was imported; its Runtime folder holds the assembly definition.</summary>
        private static string SampleFolder()
        {
            string definition = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(k_Assembly);
            return definition == null ? null : Path.GetDirectoryName(Path.GetDirectoryName(definition))?.Replace('\\', '/');
        }
    }
}

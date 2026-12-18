using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EasyDocFX;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// Connects the export to Easy DocFX when it's installed: every site build exports the pages first when its profile
    /// shows the export folder, so the site never has stale pages; the settings say which profiles show the folder; and
    /// type links open their API pages. Uses only Easy DocFX's public API; the folder path set in both packages is the
    /// only link between them.
    /// </summary>
    internal static partial class EasyDocFXIntegration
    {
        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            EasyDocFXEvents.GenerationStarting += OnGenerationStarting;
            OptionalIntegrations.OpenCodePage = OpenCodePage;
            OptionalIntegrations.DescribeOutputFolder = DescribeOutputFolder;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EasyDocFXEvents.GenerationStarting -= OnGenerationStarting;
            OptionalIntegrations.OpenCodePage = null;
            OptionalIntegrations.DescribeOutputFolder = null;
        }

        private static void OnGenerationStarting(GenerationStartingEventArgs args)
        {
            ExportProfile export = ExportSettings.instance.Export;
            if (!Shows(EasyDocFXGenerator.GetProfile(args.Profile), export.OutputFolder))
            {
                return;
            }

            ExportReport report = Exporter.Run(export);
            string summary = $"Assets Documentation: {report.Message} {report.Errors} errors, {report.Warnings} warnings.";
            if (!report.Succeeded || report.Errors > 0)
            {
                args.Fail($"{summary} The site wasn't built, so it doesn't show stale asset pages; see Window > Assets Documentation > Export Report.");
            }
            else if (report.Warnings > 0)
            {
                Debug.LogWarning(summary + " See Window > Assets Documentation > Export Report.");
            }
            else
            {
                Debug.Log(summary);
            }
        }

        private static FolderNote DescribeOutputFolder(string folder)
        {
            List<string> showing = EasyDocFXGenerator.Profiles.Where(name => Shows(EasyDocFXGenerator.GetProfile(name), folder)).ToList();
            if (showing.Count == 0)
            {
                return new FolderNote($"No Easy DocFX profile has a Folder section reading {folder}, so its site won't show these pages. "
                    + "Add one in Project Settings > Easy DocFX, with this folder.", true);
            }

            string profiles = string.Join(", ", showing.Select(name => $"\"{name}\""));
            return new FolderNote($"Easy DocFX shows these pages in {profiles}, and exports them before each build.", false);
        }

        private static bool OpenCodePage(string uid, Type type, MemberInfo member)
        {
            // DocsHelpURLAttribute resolves a uid in the active profile's site: the published one when it has a Site URL,
            // otherwise the local preview. A member without a page of its own opens its type's.
            string url = Url(uid);
            if (string.IsNullOrEmpty(url) && member != null)
            {
                url = Url(Exporter.DocfxUid(type.FullName?.Replace('+', '.'), type, null));
            }

            if (string.IsNullOrEmpty(url))
            {
                return false;
            }

            Application.OpenURL(url);
            return true;
        }

        private static string Url(string uid) => new DocsHelpURLAttribute(uid).URL;

        private static bool Shows(ProfileInfo profile, string folder)
        {
            string path = FullPath(folder);
            // Paths differ in case only on Linux.
            StringComparison comparison = Application.platform == RuntimePlatform.LinuxEditor ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            return path != null && profile.Sections.Any(section => section.Kind == SectionKind.Folder && string.Equals(FullPath(section.Folder), path, comparison));
        }

        private static string FullPath(string folder)
        {
            return string.IsNullOrWhiteSpace(folder) ? null : Path.GetFullPath(folder).Replace('\\', '/').TrimEnd('/');
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// Adds a Documentation row under the Inspector's header, so documentation is found where the object is: a toggle
    /// that documents the selection or removes its documentation, a tint when it's documented, an Edit button, the
    /// documentation popup on hover or with a button, and a Refresh button for generated sections.
    /// </summary>
    /// <remarks>
    /// The header hook is IMGUI (<see cref="Editor.finishedDefaultHeaderGUI"/>), so the row is IMGUI; the popup it opens
    /// is UI Toolkit. Each repaint reads only file existence and remembered staleness, never the documentation itself.
    /// </remarks>
    internal static partial class InspectorHeader
    {
        private static readonly GUIContent s_Label = new GUIContent("Documentation");
        private static readonly GUIContent s_Edit = new GUIContent("Edit", "Edit the documentation.");
        private static readonly GUIContent s_Docs = new GUIContent("Docs", "Show the documentation.");
        private static readonly GUIContent s_Refresh = new GUIContent("Refresh", "Generate this object's sections again, and any out of date in its asset.");
        private static GUIContent s_RefreshStale;

        private static DocumentationPopup s_Popup;
        private static EditorWindow s_PopupInspector;
        private static bool s_OverHeader;
        private static DocumentId? s_Pending;
        private static double s_OpenAt = -1;
        private static double s_CloseAt = -1;

        [OnCodeLoaded]
        private static void Load()
        {
            Editor.finishedDefaultHeaderGUI += OnHeaderGUI;
            DocumentationPopup.Closed += OnPopupClosed;
            DocumentationPreferences.Changed += RepaintAll;
        }

        [OnCodeUnloading]
        private static void Unload()
        {
            Editor.finishedDefaultHeaderGUI -= OnHeaderGUI;
            DocumentationPopup.Closed -= OnPopupClosed;
            DocumentationPreferences.Changed -= RepaintAll;
            EditorApplication.update -= UpdatePopup;
            ClosePopup();
        }

        private static void RepaintAll() => UnityEditorInternal.InternalEditorUtility.RepaintAllViews();

        /// <summary>The object documentation is about: an importer stands for its asset.</summary>
        private static Object Subject(Object target) =>
            target is AssetImporter importer ? AssetDatabase.LoadMainAssetAtPath(importer.assetPath) : target;

        // An imported asset (a texture, a model, a text file) shows two headers: its import settings, then the imported
        // object. The row goes on the first only.
        private static bool IsUnderItsImporter(Editor editor)
        {
            if (editor.target is AssetImporter || !EditorUtility.IsPersistent(editor.target))
            {
                return false;
            }

            // A folder's importer editor is hidden (visibility -1) and draws no header.
            string path = AssetDatabase.GetAssetPath(editor.target);
            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            Editor[] editors = tracker.activeEditors;
            for (int i = 0; i < editors.Length; i++)
            {
                if (editors[i].target is AssetImporter importer && importer.assetPath == path && tracker.GetVisible(i) != -1)
                {
                    return true;
                }
            }

            return false;
        }

        private static void OnHeaderGUI(Editor editor)
        {
            if (IsUnderItsImporter(editor))
            {
                return;
            }

            Object[] targets = editor.targets.Where(t => t != null).Select(Subject).Where(t => t != null && t is not Component).ToArray();
            if (targets.Length == 0)
            {
                return;
            }

            if (targets.Length > 1)
            {
                MultipleTargetsGUI(targets);
                return;
            }

            bool canDocument = DocumentId.TryGet(targets[0], out DocumentId id, out string problem);
            bool documented = canDocument && DocumentationStore.Exists(id);

            EditorGUILayout.Space(2);
            Rect row = EditorGUILayout.BeginHorizontal();
            if (documented && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(row, DocumentationPreferences.Tint);
            }

            using (new EditorGUI.DisabledScope(!canDocument))
            {
                var label = new GUIContent(s_Label) { tooltip = canDocument ? "Whether this object is documented." : problem };
                bool wanted = EditorGUILayout.ToggleLeft(label, documented);
                if (wanted != documented)
                {
                    SetDocumented(new[] { targets[0] }, wanted);
                }

                using (new EditorGUI.DisabledScope(!documented))
                {
                    if (GUILayout.Button(s_Edit, EditorStyles.miniButton, GUILayout.Width(40)))
                    {
                        DocumentationEditWindow.Open(id);
                    }

                    if (DocumentationPreferences.OpenMethod == PopupOpenMethod.Button && GUILayout.Button(s_Docs, EditorStyles.miniButton, GUILayout.Width(44)))
                    {
                        ClosePopup();
                        OpenPopup(id, ToScreen(row));
                    }

                    if (documented && PostprocessorStore.Has(id))
                    {
                        s_RefreshStale ??= new GUIContent("Refresh", EditorGUIUtility.IconContent("console.warnicon.sml").image, "Some generated sections are out of date. Generate them again.");
                        GUIContent refresh = GeneratedSections.IsStale(id) ? s_RefreshStale : s_Refresh;
                        if (GUILayout.Button(refresh, EditorStyles.miniButton, GUILayout.Width(refresh == s_Refresh ? 56 : 70), GUILayout.Height(EditorGUIUtility.singleLineHeight)))
                        {
                            GeneratedSections.Refresh(id.AssetGuid, all: true);
                        }
                    }
                }
            }

            GUILayout.Space(4);
            EditorGUILayout.EndHorizontal();

            if (documented && DocumentationPreferences.OpenMethod == PopupOpenMethod.Hover)
            {
                HoverGUI(id, row);
            }
        }

        private static void MultipleTargetsGUI(Object[] targets)
        {
            var ids = new List<DocumentId>();
            foreach (Object target in targets)
            {
                if (DocumentId.TryGet(target, out DocumentId id, out _))
                {
                    ids.Add(id);
                }
            }

            if (ids.Count == 0)
            {
                return;
            }

            int documented = ids.Count(DocumentationStore.Exists);
            EditorGUILayout.Space(2);
            Rect row = EditorGUILayout.BeginHorizontal();
            if (documented == ids.Count && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(row, DocumentationPreferences.Tint);
            }

            EditorGUI.showMixedValue = documented > 0 && documented < ids.Count;
            EditorGUI.BeginChangeCheck();
            bool wanted = EditorGUILayout.ToggleLeft(s_Label, documented == ids.Count);
            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck())
            {
                SetDocumented(targets, wanted);
            }

            GUILayout.Space(4);
            EditorGUILayout.EndHorizontal();
        }

        private static void SetDocumented(Object[] targets, bool documented)
        {
            if (documented)
            {
                DocumentationEntry first = null;
                foreach (Object target in targets)
                {
                    first ??= DocumentationStore.Document(target, out _);
                }

                if (targets.Length == 1 && first != null)
                {
                    DocumentationEditWindow.Open(first.Id);
                }

                return;
            }

            List<DocumentId> ids = targets.Select(t => DocumentId.TryGet(t, out DocumentId id, out _) ? id : (DocumentId?)null)
                .Where(id => id.HasValue && DocumentationStore.Exists(id.Value)).Select(id => id.Value).ToList();
            string what = ids.Count == 1 ? "this object" : $"these {ids.Count} objects";
            if (ids.Count == 0 || !EditorUtility.DisplayDialog("Remove Documentation", $"Remove the documentation of {what}? This can't be undone, except through version control.", "Remove", "Cancel"))
            {
                return;
            }

            foreach (DocumentId id in ids)
            {
                DocumentationEditWindow.CloseFor(id);
                DocumentationStore.Delete(id);
            }

            ClosePopup();
        }

        private static Rect ToScreen(Rect rect) => new Rect(GUIUtility.GUIToScreenPoint(rect.position), rect.size);

        // Hover: open after the pointer rests on the row for the open delay; UpdatePopup closes it after the pointer has
        // been off both the row and the popup for the close delay.
        private static void HoverGUI(DocumentId id, Rect row)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            bool over = row.Contains(Event.current.mousePosition);
            bool isOpen = s_Popup != null && s_Popup.Id.Equals(id);
            if (isOpen)
            {
                s_OverHeader = over;
                return;
            }

            if (!over)
            {
                if (s_Pending.Equals(id))
                {
                    s_Pending = null;
                }

                return;
            }

            if (!s_Pending.Equals(id))
            {
                s_Pending = id;
                s_OpenAt = EditorApplication.timeSinceStartup + DocumentationPreferences.OpenDelay;
            }

            if (EditorApplication.timeSinceStartup < s_OpenAt)
            {
                // Keep repainting while the pointer rests, so the delay can end without the pointer moving.
                EditorWindow.mouseOverWindow?.Repaint();
                return;
            }

            s_Pending = null;
            ClosePopup();
            OpenPopup(id, ToScreen(row));
            s_OverHeader = true;
        }

        private static void OpenPopup(DocumentId id, Rect header)
        {
            s_PopupInspector = EditorWindow.mouseOverWindow ?? EditorWindow.focusedWindow;
            s_Popup = DocumentationPopup.Open(id, header, s_PopupInspector);
            s_CloseAt = -1;
            if (DocumentationPreferences.OpenMethod == PopupOpenMethod.Hover)
            {
                EditorApplication.update -= UpdatePopup;
                EditorApplication.update += UpdatePopup;
            }
        }

        private static void UpdatePopup()
        {
            if (s_Popup == null)
            {
                EditorApplication.update -= UpdatePopup;
                return;
            }

            EditorWindow over = EditorWindow.mouseOverWindow;
            if (over == s_Popup || over == s_PopupInspector && s_OverHeader)
            {
                s_CloseAt = -1;
                return;
            }

            if (s_CloseAt < 0)
            {
                s_CloseAt = EditorApplication.timeSinceStartup + DocumentationPreferences.CloseDelay;
            }
            else if (EditorApplication.timeSinceStartup >= s_CloseAt)
            {
                ClosePopup();
            }
        }

        private static void ClosePopup()
        {
            DocumentationPopup popup = s_Popup;
            s_Popup = null;
            if (popup != null)
            {
                popup.Close();
            }
        }

        private static void OnPopupClosed(DocumentationPopup popup)
        {
            if (popup != s_Popup)
            {
                return;
            }

            s_Popup = null;
            s_OverHeader = false;
            EditorApplication.update -= UpdatePopup;
        }
    }
}

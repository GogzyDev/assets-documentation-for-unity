using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// A small window that shows an object's rendered documentation next to the Inspector, so it can be read without
    /// opening anything. Opened by <see cref="InspectorHeader"/> on hover or with its button.
    /// </summary>
    internal sealed class DocumentationPopup : EditorWindow
    {
        private const float k_Height = 300f;
        private const float k_SideWidth = 360f;

        [SerializeField] private string m_Guid;
        [SerializeField] private string m_Key;

        /// <summary>Raised when a popup closes, however it was closed.</summary>
        public static event Action<DocumentationPopup> Closed;

        public DocumentId Id => DocumentId.TryParse(m_Guid, m_Key, out DocumentId id) ? id : default;

        /// <summary>
        /// Opens a popup for <paramref name="id"/> next to <paramref name="header"/>, a rectangle in screen space, of
        /// the Inspector <paramref name="inspector"/>. Placement follows the preferences.
        /// </summary>
        public static DocumentationPopup Open(DocumentId id, Rect header, EditorWindow inspector)
        {
            var popup = CreateInstance<DocumentationPopup>();
            popup.m_Guid = id.AssetGuid;
            popup.m_Key = id.Key;

            Rect rect = new Rect(header.x, header.yMax, Mathf.Max(header.width, 260f), k_Height);
            if (DocumentationPreferences.Placement == PopupPlacement.BesideInspector && inspector != null)
            {
                Rect window = inspector.position;
                Rect main = EditorGUIUtility.GetMainWindowPosition();
                bool left = window.x - main.x >= k_SideWidth || main.xMax - window.xMax < k_SideWidth;
                rect = new Rect(left ? window.x - k_SideWidth : window.xMax, header.y, k_SideWidth, k_Height);
            }

            if (DocumentationPreferences.OpenMethod == PopupOpenMethod.Button)
            {
                popup.ShowAsDropDown(new Rect(rect.x, rect.y, rect.width, 0f), rect.size);
            }
            else
            {
                popup.position = rect;
                popup.ShowPopup();
            }

            return popup;
        }

        private void OnEnable() => GeneratedSections.Changed += OnSectionsChanged;

        private void OnDisable() => GeneratedSections.Changed -= OnSectionsChanged;

        private void OnSectionsChanged(string assetGuid)
        {
            if (assetGuid == null || assetGuid == m_Guid)
            {
                rootVisualElement.Clear();
                CreateGUI();
            }
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            rootVisualElement.AddToClassList("ad-popup");
            DocumentId id = Id;
            DocumentationEntry entry = DocumentationStore.Read(id);

            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-popup__toolbar");
            toolbar.Add(new Label(entry?.Name ?? "Documentation").WithClass("ad-popup__title").WithClass("ad-grow"));
            toolbar.Add(new Button(() =>
            {
                DocumentationEditWindow.Open(id);
                Close();
            }) { text = "Edit" });
            rootVisualElement.Add(toolbar);

            var scroll = new ScrollView().WithClass("ad-grow");
            VisualElement generated = GeneratedSectionsView.Create(id);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.Markdown))
            {
                scroll.Add(MarkdownRenderer.Render(entry.Markdown));
            }
            else if (generated == null)
            {
                scroll.Add(new Label("No documentation written yet.").WithClass("ad-empty"));
            }

            if (generated != null)
            {
                scroll.Add(generated);
            }

            rootVisualElement.Add(scroll);
        }

        private void OnDestroy() => Closed?.Invoke(this);
    }
}

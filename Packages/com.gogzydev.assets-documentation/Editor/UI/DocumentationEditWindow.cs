using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Writes one object's documentation: Markdown on the left with the object's postprocessors under it, the rendered
    /// page on the right as you type, and what renders differently from what was written (unsupported HTML, images not
    /// in the project) under that.
    /// </summary>
    /// <remarks>
    /// One window per document. Changes to the Markdown and to the postprocessors are one draft: saved together with
    /// the Save button or Ctrl+S, or discarded together; closing with unsaved changes asks first, and the draft
    /// survives a domain reload.
    /// </remarks>
    internal sealed class DocumentationEditWindow : EditorWindow
    {
        private const long k_PreviewDelayMs = 200;
        private const string k_InsertLinkShortcut = "Assets Documentation/Insert Link";

        [SerializeField] private string m_Guid;
        [SerializeField] private string m_Key;
        [SerializeField] private string m_Draft;
        [SerializeField] private bool m_HasDraft;

        // The postprocessors being edited: a copy of the saved ones, saved and discarded with the Markdown.
        [SerializeReference] private List<DocumentationPostprocessor> m_DraftPostprocessors = new List<DocumentationPostprocessor>();
        [SerializeField] private string m_SavedPostprocessors;
        [SerializeField] private bool m_PostprocessorsChanged;

        private TextField m_Source;
        private ScrollView m_Preview;
        private VisualElement m_Problems;
        private Label m_Title;
        private Button m_Save;
        private IVisualElementScheduledItem m_PendingPreview;
        private string m_Saved;
        private LinkAuthoring m_Links;
        private PostprocessorPanel m_Postprocessors;
        private ToolbarButton m_InsertLink;
        private double m_LastInsertLink;

        /// <summary>The document this window edits; settings drawers use it to find the documented object.</summary>
        internal DocumentId Id => DocumentId.TryParse(m_Guid, m_Key, out DocumentId id) ? id : default;

        /// <summary>Opens the edit window of <paramref name="id"/>, or focuses it when it's already open.</summary>
        public static DocumentationEditWindow Open(DocumentId id)
        {
            DocumentationEditWindow window = FindFor(id);
            if (window == null)
            {
                // Set the document before showing: showing builds the UI (CreateGUI) at once, and it needs the id.
                window = CreateInstance<DocumentationEditWindow>();
                window.m_Guid = id.AssetGuid;
                window.m_Key = id.Key;
                window.minSize = new Vector2(480, 240);
                window.Show();
            }

            window.Focus();
            return window;
        }

        /// <summary>Closes the edit window of <paramref name="id"/> without saving, as when its documentation is removed.</summary>
        public static void CloseFor(DocumentId id)
        {
            DocumentationEditWindow window = FindFor(id);
            if (window != null)
            {
                window.m_PostprocessorsChanged = false;
                window.SetDraft(null);
                window.Close();
            }
        }

        private static DocumentationEditWindow FindFor(DocumentId id) =>
            Resources.FindObjectsOfTypeAll<DocumentationEditWindow>().FirstOrDefault(window => window.Id.Equals(id));

        private void OnEnable()
        {
            saveChangesMessage = "This documentation has unsaved changes. Save them?";
            DocumentationStore.Changed += OnStoreChanged;
            PostprocessorStore.Changed += OnPostprocessorsStored;
            GeneratedSections.Changed += OnSectionsChanged;
            ShortcutManager.instance.shortcutBindingChanged += OnShortcutBindingChanged;
        }

        private void OnDisable()
        {
            DocumentationStore.Changed -= OnStoreChanged;
            PostprocessorStore.Changed -= OnPostprocessorsStored;
            GeneratedSections.Changed -= OnSectionsChanged;
            ShortcutManager.instance.shortcutBindingChanged -= OnShortcutBindingChanged;
        }

        private void OnSectionsChanged(string assetGuid)
        {
            if (m_Preview != null && (assetGuid == null || assetGuid == m_Guid))
            {
                UpdatePreview();
            }
        }

        [Shortcut(k_InsertLinkShortcut, typeof(DocumentationEditWindow), KeyCode.K, ShortcutModifiers.Action)]
        private static void InsertLinkShortcut(ShortcutArguments args) => (args.context as DocumentationEditWindow)?.InsertLink();

        // Both the Shortcut Manager and the window's own key handler may see the same press; act once.
        private void InsertLink()
        {
            if (m_Links == null || EditorApplication.timeSinceStartup - m_LastInsertLink < 0.3)
            {
                return;
            }

            m_LastInsertLink = EditorApplication.timeSinceStartup;
            m_Links.ShowInsertMenu(m_InsertLink);
        }

        // The Shortcut Manager leaves key presses alone while a text field is being edited, so the field checks the
        // binding itself; reading the binding keeps it rebindable in Edit > Shortcuts.
        private static bool IsInsertLinkKey(KeyDownEvent evt)
        {
            List<KeyCombination> sequence = ShortcutManager.instance.GetShortcutBinding(k_InsertLinkShortcut).keyCombinationSequence.ToList();
            return sequence.Count == 1
                && sequence[0].keyCode == evt.keyCode
                && sequence[0].action == evt.actionKey
                && sequence[0].shift == evt.shiftKey
                && sequence[0].alt == evt.altKey;
        }

        private void OnShortcutBindingChanged(ShortcutBindingChangedEventArgs args)
        {
            if (args.shortcutId == k_InsertLinkShortcut)
            {
                UpdateInsertLinkLabel();
            }
        }

        private void UpdateInsertLinkLabel()
        {
            if (m_InsertLink == null)
            {
                return;
            }

            ShortcutBinding binding = ShortcutManager.instance.GetShortcutBinding(k_InsertLinkShortcut);
            m_InsertLink.text = binding.Equals(ShortcutBinding.empty) ? "Insert Link" : $"Insert Link ({binding})";
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");

            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-window__toolbar");
            m_Title = new Label().WithClass("ad-edit__title").WithClass("ad-grow");
            toolbar.Add(m_Title);
            m_InsertLink = new ToolbarButton(InsertLink)
            {
                tooltip = "Link to an asset, a type, a member or a file. You can also drag assets, scene objects and scripts into the text.",
            };
            toolbar.Add(m_InsertLink);
            UpdateInsertLinkLabel();
            toolbar.Add(new Button(() => DocumentTargets.Reveal(Id)) { text = "Select", tooltip = "Select the documented object." });
            m_Save = new Button(SaveChanges) { text = "Save", tooltip = "Save the documentation (Ctrl+S)." };
            toolbar.Add(m_Save);
            var help = new ToolbarButton(SyntaxReferenceWindow.Open) { tooltip = "Markdown reference: what you can write, and how it shows." }.WithClass("ad-help-button");
            help.Add(new Image { image = EditorGUIUtility.IconContent("_Help").image }.WithClass("ad-help-button__icon"));
            toolbar.Add(help);
            rootVisualElement.Add(toolbar);

            var split = new TwoPaneSplitView(0, 360, TwoPaneSplitViewOrientation.Horizontal).WithClass("ad-grow");
            m_Source = new TextField { multiline = true, verticalScrollerVisibility = ScrollerVisibility.Auto }.WithClass("ad-edit__source");
            m_Source.RegisterValueChangedCallback(evt =>
            {
                SetDraft(evt.newValue);
                m_PendingPreview?.Pause();
                m_PendingPreview = m_Preview.schedule.Execute(UpdatePreview).StartingIn(k_PreviewDelayMs);
            });
            var left = new VisualElement();
            left.Add(m_Source);
            split.Add(left);
            m_Links = LinkAuthoring.Attach(this, m_Source);
            if (!string.IsNullOrEmpty(m_Guid))
            {
                m_Postprocessors = new PostprocessorPanel(this, Id, nameof(m_DraftPostprocessors), () => m_DraftPostprocessors, OnPostprocessorsChanged);
                left.Add(m_Postprocessors);
            }

            var right = new VisualElement();
            m_Preview = new ScrollView().WithClass("ad-grow");
            right.Add(m_Preview);
            m_Problems = new VisualElement().WithClass("ad-edit__problems");
            right.Add(m_Problems);
            split.Add(right);
            rootVisualElement.Add(split);

            rootVisualElement.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.S && evt.actionKey)
                {
                    SaveChanges();
                    evt.StopPropagation();
                }
                else if (IsInsertLinkKey(evt))
                {
                    InsertLink();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            Load();
        }

        // Shows the saved documentation, or the draft kept across a domain reload.
        private void Load()
        {
            if (m_Source == null || string.IsNullOrEmpty(m_Guid))
            {
                return;
            }

            DocumentationEntry entry = DocumentationStore.Read(Id);
            m_Saved = entry?.Markdown;
            string name = entry?.Name ?? "Missing documentation";
            titleContent = new GUIContent(name, "Documentation of " + name);
            string path = DocumentTargets.AssetPathOf(Id);
            m_Title.text = Id.IsAsset || path == null ? name : $"{name}  ({path})";
            m_Source.SetValueWithoutNotify(m_HasDraft ? m_Draft : entry?.Markdown ?? string.Empty);
            m_Source.SetEnabled(entry != null || m_HasDraft);
            LoadPostprocessors();
            UpdateState();
            UpdatePreview();
        }

        // Copies the saved postprocessors into the draft; leaves the panel alone when nothing changed on disk, so a click
        // that focuses the window lands on the field under it. A draft with changes keeps them, and postprocessors added
        // since it was loaded (by code, such as a Documented handler) join it, so saving keeps both.
        private void LoadPostprocessors()
        {
            IReadOnlyList<DocumentationPostprocessor> saved = PostprocessorStore.Get(Id);
            string described = PostprocessorStore.Describe(saved);
            if (described == m_SavedPostprocessors)
            {
                return;
            }

            if (m_PostprocessorsChanged)
            {
                List<string> before = (m_SavedPostprocessors ?? string.Empty).Split('\n').ToList();
                foreach (DocumentationPostprocessor postprocessor in saved.Where(p => p != null))
                {
                    if (!before.Remove(PostprocessorStore.Describe(new[] { postprocessor })))
                    {
                        m_DraftPostprocessors.Add(PostprocessorStore.Copy(postprocessor));
                    }
                }

                m_SavedPostprocessors = described;
                m_PostprocessorsChanged = PostprocessorStore.Describe(m_DraftPostprocessors) != m_SavedPostprocessors;
            }
            else
            {
                m_DraftPostprocessors = saved.Select(PostprocessorStore.Copy).ToList();
                m_SavedPostprocessors = described;
            }

            m_Postprocessors?.Rebuild();
        }

        private void OnPostprocessorsStored(string assetGuid)
        {
            if (assetGuid != m_Guid || m_Source == null)
            {
                return;
            }

            LoadPostprocessors();
            UpdateState();
            UpdatePreview();
        }

        private void OnPostprocessorsChanged()
        {
            m_PostprocessorsChanged = PostprocessorStore.Describe(m_DraftPostprocessors) != m_SavedPostprocessors;
            UpdateState();
            UpdatePreview();
        }

        private void SetDraft(string draft)
        {
            m_HasDraft = draft != null && draft != m_Saved;
            m_Draft = m_HasDraft ? draft : null;
            UpdateState();
        }

        private void UpdateState()
        {
            hasUnsavedChanges = m_HasDraft || m_PostprocessorsChanged;
            m_Save?.SetEnabled(hasUnsavedChanges);
        }

        private void UpdatePreview()
        {
            var problems = new List<string>();
            m_Preview.Clear();
            m_Preview.Add(MarkdownRenderer.Render(m_Source.value, problems));
            VisualElement generated = GeneratedSectionsView.Create(Id, problems, m_PostprocessorsChanged ? m_DraftPostprocessors : null);
            if (generated != null)
            {
                m_Preview.Add(generated);
            }

            m_Problems.Clear();
            foreach (string problem in problems.Distinct())
            {
                m_Problems.Add(new Label(problem).WithClass("ad-edit__problem"));
            }
        }

        public override void SaveChanges()
        {
            if (!m_HasDraft && !m_PostprocessorsChanged)
            {
                return;
            }

            DocumentationEntry entry = DocumentationStore.Read(Id);
            if (entry == null || m_HasDraft)
            {
                // Removed while being edited: saving documents the object again.
                entry ??= new DocumentationEntry(Id, titleContent.text, string.Empty);
                if (m_HasDraft)
                {
                    entry.Markdown = m_Draft;
                    m_Saved = m_Draft;
                }

                m_HasDraft = false;
                m_Draft = null;
                DocumentationStore.Write(entry);
            }

            if (m_PostprocessorsChanged)
            {
                m_PostprocessorsChanged = false;
                PostprocessorStore.Replace(Id, m_DraftPostprocessors);
                m_SavedPostprocessors = PostprocessorStore.Describe(m_DraftPostprocessors);
                GeneratedSections.Refresh(m_Guid, mayLoadScene: false);
            }

            UpdateState();
            UpdatePreview();
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            m_HasDraft = false;
            m_Draft = null;
            m_PostprocessorsChanged = false;
            base.DiscardChanges();
        }

        // A file changed outside the editor (version control, a text editor) shows when the window is focused again.
        private void OnFocus()
        {
            if (!m_HasDraft)
            {
                Load();
            }
        }

        // Follows changes made in the editor (the Inspector, the project window, code through the API), keeping unsaved
        // text; LoadPostprocessors keeps unsaved postprocessors the same way.
        private void OnStoreChanged(string assetGuid)
        {
            if (assetGuid != m_Guid || m_Source == null)
            {
                return;
            }

            if (!DocumentationStore.Exists(Id))
            {
                if (!m_HasDraft && !m_PostprocessorsChanged)
                {
                    Close();
                }

                return;
            }

            if (!m_HasDraft)
            {
                Load();
            }
        }
    }
}

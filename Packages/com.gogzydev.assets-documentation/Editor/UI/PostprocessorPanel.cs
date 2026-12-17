using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// The postprocessors of one documented object, in its edit window: add one that applies to the object, change
    /// its settings, reorder or remove it. It edits the window's draft, which is saved or discarded with the Markdown.
    /// </summary>
    /// <remarks>
    /// A postprocessor whose type no longer exists keeps its settings only at its place in the saved list, so while an
    /// object has one, the order is locked: postprocessors can still be added at the end and changed, and the missing
    /// ones removed together.
    /// </remarks>
    internal sealed class PostprocessorPanel : VisualElement
    {
        private const long k_ChangeDelayMs = 300;

        private readonly EditorWindow m_Owner;
        private readonly DocumentId m_Id;
        private readonly string m_PropertyPath;
        private readonly Func<List<DocumentationPostprocessor>> m_Draft;
        private readonly Action m_Changed;
        private readonly Foldout m_Foldout;
        private readonly VisualElement m_List;
        private IVisualElementScheduledItem m_PendingChange;

        /// <param name="owner">The window holding the draft.</param>
        /// <param name="propertyPath">The draft's serialized field in <paramref name="owner"/>, bound to the settings fields.</param>
        /// <param name="draft">The draft list itself, for adding, moving and removing.</param>
        /// <param name="changed">Called after any change to the draft.</param>
        public PostprocessorPanel(EditorWindow owner, DocumentId id, string propertyPath, Func<List<DocumentationPostprocessor>> draft, Action changed)
        {
            m_Owner = owner;
            m_Id = id;
            m_PropertyPath = propertyPath;
            m_Draft = draft;
            m_Changed = changed;
            AddToClassList("ad-postprocessors");

            m_Foldout = new Foldout { text = "Generated Sections", value = true, viewDataKey = "ad-postprocessors" }.WithClass("ad-postprocessors__foldout");
            Add(m_Foldout);
            var scroll = new ScrollView().WithClass("ad-postprocessors__scroll");
            m_List = new VisualElement();
            scroll.Add(m_List);
            var add = new Button { text = "Add…", tooltip = "Add a postprocessor: a section generated from the object, such as its components or fields." }.WithClass("ad-postprocessors__add");
            add.clicked += () => ShowAddMenu(add);
            scroll.Add(add);
            m_Foldout.Add(scroll);
            Rebuild();
        }

        /// <summary>Shows the draft again, after the window replaced it.</summary>
        public void Rebuild()
        {
            m_PendingChange?.Pause();
            m_List.Unbind();
            m_List.Clear();

            List<DocumentationPostprocessor> draft = m_Draft();
            m_Foldout.text = draft.Count == 0 ? "Generated Sections" : $"Generated Sections ({draft.Count})";
            if (draft.Count == 0)
            {
                m_List.Add(new Label("None yet. Add one to generate a section from the object, such as its components or fields.").WithClass("ad-empty"));
                return;
            }

            bool locked = draft.Contains(null);
            if (locked)
            {
                m_List.Add(new Label("A postprocessor's type no longer exists. Its settings are kept in place, so the order is locked until you restore the type or remove it.").WithClass("ad-message"));
            }

            var serializedObject = new SerializedObject(m_Owner);
            SerializedProperty array = serializedObject.FindProperty(m_PropertyPath);
            for (int i = 0; i < array.arraySize; i++)
            {
                m_List.Add(ItemFor(array.GetArrayElementAtIndex(i), i, draft.Count, locked));
            }

            m_List.Bind(serializedObject);
            m_List.TrackSerializedObjectValue(serializedObject, _ =>
            {
                m_PendingChange?.Pause();
                m_PendingChange = m_List.schedule.Execute(m_Changed).StartingIn(k_ChangeDelayMs);
            });
        }

        private VisualElement ItemFor(SerializedProperty element, int index, int count, bool locked)
        {
            var postprocessor = element.managedReferenceValue as DocumentationPostprocessor;
            var item = new VisualElement().WithClass("ad-postprocessors__item");
            var header = new VisualElement().WithClass("ad-postprocessors__header");
            header.Add(new Label(postprocessor?.DisplayName ?? "Missing postprocessor").WithClass("ad-postprocessors__name").WithClass("ad-grow"));
            header.Add(SmallButton("▲", "Move up", () => MoveItem(index, -1), !locked && index > 0));
            header.Add(SmallButton("▼", "Move down", () => MoveItem(index, 1), !locked && index < count - 1));
            header.Add(postprocessor == null
                ? SmallButton("×", "Remove the missing postprocessors, and their settings.", RemoveMissing, true)
                : SmallButton("×", "Remove", () => RemoveItem(index), !locked));
            item.Add(header);

            if (postprocessor == null)
            {
                item.Add(new Label("Its type no longer exists, so it generates nothing. Restore the type, or remove it.").WithClass("ad-message"));
                return item;
            }

            SerializedProperty child = element.Copy();
            SerializedProperty end = element.GetEndProperty();
            for (bool next = child.NextVisible(true); next && !SerializedProperty.EqualContents(child, end); next = child.NextVisible(false))
            {
                item.Add(new PropertyField(child.Copy()));
            }

            return item;
        }

        private static Button SmallButton(string text, string tooltip, Action clicked, bool enabled)
        {
            var button = new Button(clicked) { text = text, tooltip = tooltip }.WithClass("ad-postprocessors__button");
            button.SetEnabled(enabled);
            return button;
        }

        private void ShowAddMenu(VisualElement anchor)
        {
            string path = DocumentTargets.AssetPathOf(m_Id);
            List<DocumentationPostprocessor> compatible = null;
            string name = null;
            if (path != null)
            {
                // Everything is read from the object inside the callback: an object of a closed scene lives in a
                // preview scene that's closed, destroying it, as soon as the callback returns.
                GeneratedSections.WithObjects(path, mayLoadScene: true, find =>
                {
                    Object target = find(m_Id);
                    if (target != null)
                    {
                        name = target.name;
                        compatible = PostprocessorStore.CompatibleWith(target);
                    }
                });
            }

            if (name == null)
            {
                EditorUtility.DisplayDialog("Add Postprocessor", "The documented object wasn't found, so nothing can be generated from it. It may have been deleted.", "OK");
                return;
            }

            if (compatible.Count == 0)
            {
                EditorUtility.DisplayDialog("Add Postprocessor", $"No postprocessor applies to {name}. Write one by extending DocumentationPostprocessor; see the manual.", "OK");
                return;
            }

            List<PickerItem> items = compatible.Select(p => new PickerItem(p.DisplayName, p.Description, p, IconOf(p))).ToList();
            var screen = new Rect(m_Owner.position.position + anchor.worldBound.position, anchor.worldBound.size);
            PickerPopup.Show(screen, "Add Postprocessor", items, picked =>
            {
                var postprocessor = (DocumentationPostprocessor)picked.Value;
                CallOnAdded(postprocessor, path);
                Change(draft => draft.Add(postprocessor));
            });
        }

        // The target is found again: a scene loaded to list compatible postprocessors closed while the user chose.
        private static Texture IconOf(DocumentationPostprocessor postprocessor)
        {
            Texture icon = null;
            try
            {
                icon = postprocessor.Icon;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            return icon != null ? icon : EditorGUIUtility.IconContent("cs Script Icon").image;
        }

        private void CallOnAdded(DocumentationPostprocessor postprocessor, string path)
        {
            GeneratedSections.WithObjects(path, mayLoadScene: true, find =>
            {
                Object target = find(m_Id);
                if (target == null)
                {
                    return;
                }

                try
                {
                    postprocessor.OnAdded(new PostprocessContext(target, m_Id.AssetGuid, postprocessor));
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    Debug.LogWarning($"{postprocessor.DisplayName} failed while being added, so it keeps its default settings.");
                }
            });
        }

        private void MoveItem(int index, int step) => Change(draft => (draft[index], draft[index + step]) = (draft[index + step], draft[index]));

        private void RemoveItem(int index) => Change(draft => draft.RemoveAt(index));

        private void RemoveMissing() => Change(draft => draft.RemoveAll(p => p == null));

        private void Change(Action<List<DocumentationPostprocessor>> change)
        {
            change(m_Draft());
            Rebuild();
            m_Changed();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>One choice in a <see cref="PickerPopup"/>.</summary>
    internal sealed class PickerItem
    {
        public PickerItem(string label, string detail, object value)
        {
            Label = label;
            Detail = detail;
            Value = value;
        }

        public string Label { get; }

        /// <summary>Shown greyed after the label, and searched too: a namespace, a member's kind.</summary>
        public string Detail { get; }

        public object Value { get; }
    }

    /// <summary>
    /// A searchable list in a dropdown window, used to pick a kind of link, a type or a member, from the keyboard alone:
    /// typing filters, the arrow and page keys move, Enter picks, Escape closes.
    /// </summary>
    /// <remarks>
    /// Built on a plain <see cref="ListView"/> rather than <c>AdvancedDropdown</c>, whose behaviour has changed
    /// between Unity versions (DocsForge's type picker built on it stopped working).
    /// </remarks>
    internal sealed class PickerPopup : EditorWindow
    {
        private const int k_MaxShown = 500;

        private IReadOnlyList<PickerItem> m_Items;
        private Action<PickerItem> m_Picked;
        private Action m_Cancelled;
        private bool m_Done;
        private readonly List<PickerItem> m_Shown = new List<PickerItem>();
        private ToolbarSearchField m_Search;
        private ListView m_List;
        private Label m_Count;

        /// <summary>
        /// Opens the picker under <paramref name="anchor"/>, a rectangle in screen space. <paramref name="cancelled"/>
        /// runs when it closes without a pick (Escape, or a click elsewhere).
        /// </summary>
        public static void Show(Rect anchor, string title, IReadOnlyList<PickerItem> items, Action<PickerItem> picked, Action cancelled = null)
        {
            var popup = CreateInstance<PickerPopup>();
            popup.titleContent = new GUIContent(title);
            popup.m_Items = items;
            popup.m_Picked = picked;
            popup.m_Cancelled = cancelled;
            float height = Mathf.Clamp(64f + items.Count * 18f, 120f, 360f);
            popup.ShowAsDropDown(anchor, new Vector2(Mathf.Max(anchor.width, 380f), height));
        }

        private void CreateGUI()
        {
            if (m_Items == null)
            {
                // Reopened after a domain reload: the callback is gone, so there's nothing to pick for.
                Close();
                return;
            }

            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            rootVisualElement.AddToClassList("ad-popup");
            rootVisualElement.Add(new Label(titleContent.text).WithClass("ad-popup__title").WithClass("ad-picker__title"));

            m_Search = new ToolbarSearchField().WithClass("ad-picker__search");
            m_Search.RegisterValueChangedCallback(_ => Filter());
            m_Search.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            rootVisualElement.Add(m_Search);

            m_List = new ListView(m_Shown, 18, MakeRow, BindRow) { selectionType = SelectionType.Single }.WithClass("ad-grow");
            m_List.itemsChosen += chosen => Pick(chosen.FirstOrDefault() as PickerItem);
            rootVisualElement.Add(m_List);
            m_Count = new Label().WithClass("ad-picker__count");
            rootVisualElement.Add(m_Count);

            Filter();
            m_Search.schedule.Execute(() => m_Search.Q<TextField>()?.Focus());
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ad-row");
            row.Add(new Label().WithClass("ad-picker__label"));
            row.Add(new Label().WithClass("ad-picker__detail"));
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            Label[] labels = row.Query<Label>().ToList().ToArray();
            labels[0].text = m_Shown[index].Label;
            labels[1].text = m_Shown[index].Detail;
        }

        // Every word must appear in the label or the detail, so "player jump" finds Game.Player.Jump.
        private void Filter()
        {
            string[] words = (m_Search.value ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<PickerItem> matches = m_Items.Where(item => words.All(word =>
                item.Label.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || (item.Detail?.IndexOf(word, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0));
            m_Shown.Clear();
            m_Shown.AddRange(matches.Take(k_MaxShown));
            m_List.RefreshItems();
            m_List.selectedIndex = m_Shown.Count > 0 ? 0 : -1;
            m_Count.text = m_Shown.Count == 0 ? "Nothing matches."
                : m_Shown.Count == k_MaxShown ? $"First {k_MaxShown} matches; type to narrow down." : $"{m_Shown.Count} of {m_Items.Count}";
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.DownArrow:
                case KeyCode.UpArrow:
                case KeyCode.PageDown:
                case KeyCode.PageUp:
                    int step = evt.keyCode switch { KeyCode.DownArrow => 1, KeyCode.UpArrow => -1, KeyCode.PageDown => 10, _ => -10 };
                    if (m_Shown.Count > 0)
                    {
                        m_List.selectedIndex = Mathf.Clamp(m_List.selectedIndex + step, 0, m_Shown.Count - 1);
                        m_List.ScrollToItem(m_List.selectedIndex);
                    }

                    break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Pick(m_List.selectedItem as PickerItem);
                    break;
                case KeyCode.Escape:
                    Close();
                    break;
                default:
                    return;
            }

            evt.StopPropagation();
        }

        private void Pick(PickerItem item)
        {
            if (item == null)
            {
                return;
            }

            m_Done = true;
            Action<PickerItem> picked = m_Picked;
            Close();

            // After this dropdown is gone, so the pick may open the next one.
            EditorApplication.delayCall += () => picked?.Invoke(item);
        }

        private void OnDestroy()
        {
            if (!m_Done && m_Items != null)
            {
                Action cancelled = m_Cancelled;
                EditorApplication.delayCall += () => cancelled?.Invoke();
            }
        }
    }
}

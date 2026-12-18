using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>The letter badge a <see cref="PickerItem"/> of code shows in place of an icon, as an IDE marks symbols.</summary>
    internal enum PickerBadge
    {
        None,
        Class,
        Struct,
        Interface,
        Enum,
        Delegate,
        Method,
        Property,
        Field,
        Event,
        Constructor,
    }

    /// <summary>One choice in a <see cref="PickerPopup"/>: something to pick, or a submenu that opens more choices.</summary>
    internal sealed class PickerItem
    {
        public PickerItem(string label, string detail, object value, Texture icon = null, PickerBadge badge = PickerBadge.None)
        {
            Label = label;
            Detail = detail;
            Value = value;
            Icon = icon;
            Badge = badge;
        }

        private PickerItem(string label, string detail, string title, Func<IReadOnlyList<PickerItem>> children, Texture icon, PickerBadge badge)
            : this(label, detail, null, icon, badge)
        {
            Title = title;
            Children = children;
        }

        public string Label { get; }

        /// <summary>Shown greyed after the label, and searched too: a namespace, a member's kind, a description.</summary>
        public string Detail { get; }

        public object Value { get; }

        public Texture Icon { get; }

        public PickerBadge Badge { get; }

        /// <summary>The submenu's choices, made when it opens; null for an item that's picked.</summary>
        public Func<IReadOnlyList<PickerItem>> Children { get; }

        /// <summary>The submenu's title.</summary>
        public string Title { get; }

        /// <summary>An item that opens <paramref name="children"/> in the same popup, titled <paramref name="title"/>.</summary>
        public static PickerItem Menu(string label, string detail, string title, Func<IReadOnlyList<PickerItem>> children, Texture icon = null, PickerBadge badge = PickerBadge.None) =>
            new PickerItem(label, detail, title, children, icon, badge);
    }

    /// <summary>
    /// A searchable menu in a dropdown window, laid out like Unity's Add Component menu, used to pick a postprocessor,
    /// a kind of link, a type or a member. Submenus open in the same window with a way back. It works from the keyboard
    /// alone: typing filters, the arrow and page keys move, Enter or Right opens or picks, Left or Backspace goes back,
    /// Escape closes.
    /// </summary>
    /// <remarks>
    /// Built on a plain <see cref="ListView"/> rather than <c>AdvancedDropdown</c>, whose behaviour has changed
    /// between Unity versions (DocsForge's type picker built on it stopped working).
    /// </remarks>
    internal sealed class PickerPopup : EditorWindow
    {
        private const int k_MaxShown = 500;
        private const float k_RowHeight = 20f;

        /// <summary>One level of the menu: its title, its choices, and what was typed and selected there.</summary>
        private sealed class Page
        {
            public string Title;
            public IReadOnlyList<PickerItem> Items;
            public string Search = string.Empty;
            public int Selected;
        }

        private readonly Stack<Page> m_Pages = new Stack<Page>();
        private Action<PickerItem> m_Picked;
        private Action m_Cancelled;
        private bool m_Done;
        private readonly List<PickerItem> m_Shown = new List<PickerItem>();
        private ToolbarSearchField m_Search;
        private Button m_Back;
        private Label m_Title;
        private ListView m_List;
        private Label m_Note;

        /// <summary>
        /// Opens the picker under <paramref name="anchor"/>, a rectangle in screen space. <paramref name="picked"/> gets
        /// the item picked, at any depth; <paramref name="cancelled"/> runs when it closes without a pick (Escape, or a
        /// click elsewhere).
        /// </summary>
        public static void Show(Rect anchor, string title, IReadOnlyList<PickerItem> items, Action<PickerItem> picked, Action cancelled = null)
        {
            var popup = CreateInstance<PickerPopup>();
            popup.titleContent = new GUIContent(title);
            popup.m_Pages.Push(new Page { Title = title, Items = items });
            popup.m_Picked = picked;
            popup.m_Cancelled = cancelled;

            // Submenus may be longer than the first page, so a menu that has them gets the full height from the start.
            int rows = items.Any(item => item.Children != null) ? 14 : items.Count;
            float height = Mathf.Clamp(58f + rows * k_RowHeight, 140f, 340f);
            popup.ShowAsDropDown(anchor, new Vector2(Mathf.Max(anchor.width, 360f), height));
        }

        private void CreateGUI()
        {
            if (m_Pages.Count == 0)
            {
                // Reopened after a domain reload: the callback is gone, so there's nothing to pick for.
                Close();
                return;
            }

            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            rootVisualElement.AddToClassList("ad-popup");
            rootVisualElement.AddToClassList("ad-picker");

            m_Search = new ToolbarSearchField().WithClass("ad-picker__search");
            m_Search.RegisterValueChangedCallback(_ => Filter(keepSelection: false));
            m_Search.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            rootVisualElement.Add(m_Search);

            var header = new VisualElement().WithClass("ad-picker__header");
            m_Back = new Button(GoBack) { tooltip = "Back (Left arrow)" }.WithClass("ad-picker__back");
            m_Back.Add(new VisualElement().WithClass("ad-picker__back-arrow"));
            header.Add(m_Back);
            m_Title = new Label().WithClass("ad-picker__title");
            header.Add(m_Title);
            rootVisualElement.Add(header);

            m_List = new ListView(m_Shown, k_RowHeight, MakeRow, BindRow) { selectionType = SelectionType.Single }.WithClass("ad-grow").WithClass("ad-picker__list");
            m_List.itemsChosen += chosen => Choose(chosen.FirstOrDefault() as PickerItem);
            rootVisualElement.Add(m_List);
            m_Note = new Label().WithClass("ad-picker__note");
            rootVisualElement.Add(m_Note);

            ShowPage();
            m_Search.schedule.Execute(() => m_Search.Q<TextField>()?.Focus());
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ad-picker__row");
            row.Add(new Image().WithClass("ad-picker__icon"));
            row.Add(new Label().WithClass("ad-picker__badge"));
            row.Add(new Label().WithClass("ad-picker__label"));
            row.Add(new Label().WithClass("ad-picker__detail"));
            row.Add(new VisualElement().WithClass("ad-picker__chevron"));
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            PickerItem item = m_Shown[index];
            row.tooltip = item.Detail;

            var icon = row.Q<Image>(className: "ad-picker__icon");
            icon.image = item.Icon;
            icon.style.display = item.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;

            var badge = row.Q<Label>(className: "ad-picker__badge");
            foreach (PickerBadge kind in Enum.GetValues(typeof(PickerBadge)))
            {
                badge.EnableInClassList(BadgeClass(kind), kind == item.Badge);
            }

            badge.text = BadgeLetter(item.Badge);
            badge.style.display = item.Badge != PickerBadge.None && item.Icon == null ? DisplayStyle.Flex : DisplayStyle.None;

            row.Q<Label>(className: "ad-picker__label").text = item.Label;
            row.Q<Label>(className: "ad-picker__detail").text = item.Detail;
            row.Q(className: "ad-picker__chevron").style.visibility = item.Children != null ? Visibility.Visible : Visibility.Hidden;
        }

        private static string BadgeClass(PickerBadge badge) => "ad-picker__badge--" + badge.ToString().ToLowerInvariant();

        private static string BadgeLetter(PickerBadge badge) => badge switch
        {
            PickerBadge.None => string.Empty,
            PickerBadge.Constructor => "C",
            _ => badge.ToString().Substring(0, 1),
        };

        private void ShowPage()
        {
            Page page = m_Pages.Peek();
            m_Title.text = page.Title;
            m_Back.style.visibility = m_Pages.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            m_Search.SetValueWithoutNotify(page.Search);
            Filter(keepSelection: true);
        }

        // Every word must appear in the label or the detail, so "player jump" finds Game.Player.Jump.
        private void Filter(bool keepSelection)
        {
            Page page = m_Pages.Peek();
            page.Search = m_Search.value ?? string.Empty;
            string[] words = page.Search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<PickerItem> matches = page.Items.Where(item => words.All(word =>
                item.Label.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || (item.Detail?.IndexOf(word, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0));
            m_Shown.Clear();
            m_Shown.AddRange(matches.Take(k_MaxShown));
            m_List.RefreshItems();
            int selected = m_Shown.Count == 0 ? -1 : keepSelection ? Mathf.Clamp(page.Selected, 0, m_Shown.Count - 1) : 0;
            m_List.selectedIndex = selected;
            if (selected >= 0)
            {
                m_List.ScrollToItem(selected);
            }

            m_Note.text = m_Shown.Count == 0 ? "Nothing matches." : m_Shown.Count == k_MaxShown ? $"First {k_MaxShown} matches; type to narrow down." : string.Empty;
            m_Note.style.display = string.IsNullOrEmpty(m_Note.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            bool searchEmpty = string.IsNullOrEmpty(m_Search.value);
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
                    Choose(m_List.selectedItem as PickerItem);
                    break;
                case KeyCode.RightArrow when m_List.selectedItem is PickerItem { Children: not null } && IsCaretAtEnd():
                    Choose((PickerItem)m_List.selectedItem);
                    break;
                case KeyCode.LeftArrow when m_Pages.Count > 1 && searchEmpty:
                case KeyCode.Backspace when m_Pages.Count > 1 && searchEmpty:
                    GoBack();
                    break;
                case KeyCode.Escape:
                    Close();
                    break;
                default:
                    return;
            }

            evt.StopPropagation();
        }

        private bool IsCaretAtEnd()
        {
            TextField field = m_Search.Q<TextField>();
            return field == null || field.cursorIndex >= (field.value ?? string.Empty).Length;
        }

        private void Choose(PickerItem item)
        {
            if (item == null)
            {
                return;
            }

            if (item.Children != null)
            {
                m_Pages.Peek().Selected = m_List.selectedIndex;
                m_Pages.Push(new Page { Title = item.Title ?? item.Label, Items = item.Children() });
                ShowPage();
                return;
            }

            m_Done = true;
            Action<PickerItem> picked = m_Picked;
            Close();

            // After this dropdown is gone, so the pick may open the next one.
            EditorApplication.delayCall += () => picked?.Invoke(item);
        }

        private void GoBack()
        {
            if (m_Pages.Count > 1)
            {
                m_Pages.Pop();
                ShowPage();
                m_Search.Q<TextField>()?.Focus();
            }
        }

        private void OnDestroy()
        {
            if (!m_Done && m_Pages.Count > 0)
            {
                Action cancelled = m_Cancelled;
                EditorApplication.delayCall += () => cancelled?.Invoke();
            }
        }
    }
}

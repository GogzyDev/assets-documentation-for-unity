using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Search;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Writes links into a Markdown text field: by dragging assets, scene objects or scripts onto it, or by picking an
    /// asset, a type, a member or a file. The link goes in at the cursor; selected text becomes the link's text.
    /// </summary>
    internal sealed class LinkAuthoring
    {
        private readonly EditorWindow m_Owner;
        private readonly TextField m_Field;
        private int m_Cursor;
        private int m_Select;

        private LinkAuthoring(EditorWindow owner, TextField field)
        {
            m_Owner = owner;
            m_Field = field;
            // The field resets its caret to the start when its window loses focus, which happens as soon as the user
            // starts a drag in another window or opens a picker. So the caret is remembered as it moves: after each
            // click and key in the field, once the field has handled them.
            field.RegisterCallback<PointerUpEvent>(_ => field.schedule.Execute(RememberSelection), TrickleDown.TrickleDown);
            field.RegisterCallback<KeyUpEvent>(_ => field.schedule.Execute(RememberSelection), TrickleDown.TrickleDown);
            field.RegisterCallback<DragUpdatedEvent>(OnDragUpdated, TrickleDown.TrickleDown);
            field.RegisterCallback<DragPerformEvent>(OnDragPerform, TrickleDown.TrickleDown);
        }

        /// <summary>
        /// Lets <paramref name="field"/>, in the window <paramref name="owner"/>, take links by drag and drop, and returns
        /// the authoring for its Insert Link menu.
        /// </summary>
        public static LinkAuthoring Attach(EditorWindow owner, TextField field) => new LinkAuthoring(owner, field);

        /// <summary>
        /// Opens the Insert Link chooser under <paramref name="anchor"/>: pick the kind of link, then its target. Works
        /// from the keyboard alone, and returns to the text at the caret whether something is picked or not.
        /// </summary>
        public void ShowInsertMenu(VisualElement anchor)
        {
            RememberSelection();
            var kinds = new List<PickerItem>
            {
                new PickerItem("Asset", "an asset, folder, or object in a prefab", (Action)(() => PickAsset(anchor))),
                new PickerItem("Type", "a class, struct, interface or enum", (Action)(() => PickType(anchor, pickMember: false))),
                new PickerItem("Member", "a method, property, field or event of a type", (Action)(() => PickType(anchor, pickMember: true))),
                new PickerItem("File", "any file in the project folder", (Action)PickFile),
            };
            PickerPopup.Show(ScreenRect(anchor), "Insert Link", kinds, picked => ((Action)picked.Value)(), RestoreFocus);
        }

        /// <summary>The Markdown of a link, with its text escaped and its URL kept whole when it has spaces.</summary>
        public static string Markdown(string text, Link link)
        {
            string escaped = text.Replace("\\", "\\\\").Replace("[", "\\[").Replace("]", "\\]");
            string url = link.Url.IndexOfAny(new[] { ' ', '(', ')', '<', '>' }) >= 0 ? $"<{link.Url.Replace("<", "%3C").Replace(">", "%3E")}>" : link.Url;
            return $"[{escaped}]({url})";
        }

        /// <summary>The link a dragged object makes: a script links to its type, anything else to the object.</summary>
        public static Link? LinkFor(Object target, out string text, out string problem)
        {
            if (target is MonoScript script && script.GetClass() is { } type && ProjectTypes.Find(Link.NameOf(type)) != null)
            {
                text = DisplayName(type);
                problem = null;
                return Link.ForType(type);
            }

            text = target is Component component ? component.gameObject.name : target.name;
            return Link.ForObject(target, out problem);
        }

        // Focus may sit on the field's inner text element.
        private bool HasFocus =>
            EditorWindow.focusedWindow == m_Owner
            && m_Field.focusController?.focusedElement is VisualElement focused
            && (focused == m_Field || m_Field.Contains(focused));

        private void RememberSelection()
        {
            if (HasFocus)
            {
                m_Cursor = m_Field.cursorIndex;
                m_Select = m_Field.selectIndex;
            }
        }

        private void OnDragUpdated(DragUpdatedEvent evt)
        {
            if (DragAndDrop.objectReferences.Length == 0)
            {
                return;
            }

            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            evt.StopPropagation();
        }

        private void OnDragPerform(DragPerformEvent evt)
        {
            Object[] dragged = DragAndDrop.objectReferences;
            if (dragged.Length == 0)
            {
                return;
            }

            DragAndDrop.AcceptDrag();
            evt.StopPropagation();
            var links = new List<string>();
            var problems = new List<string>();
            foreach (Object target in dragged)
            {
                Link? link = LinkFor(target, out string text, out string problem);
                if (link.HasValue)
                {
                    links.Add(Markdown(text, link.Value));
                }
                else
                {
                    problems.Add($"{target.name}: {problem}");
                }
            }

            // Dropping within the field itself, it still has focus and its caret is current.
            if (HasFocus)
            {
                RememberSelection();
            }

            if (links.Count > 0)
            {
                InsertText(string.Join(", ", links));
            }

            if (problems.Count > 0)
            {
                m_Owner.ShowNotification(new GUIContent("Can't link " + string.Join("\n", problems)), 4);
            }
        }

        private void PickAsset(VisualElement anchor)
        {
            SearchContext context = SearchService.CreateContext("asset", string.Empty);
            var state = new SearchViewState(context)
            {
                title = "Asset",
                windowTitle = new GUIContent("Link to an Asset"),
                selectHandler = (item, canceled) =>
                {
                    if (!canceled && item?.ToObject() is { } target && Link.ForObject(target, out _) is { } link)
                    {
                        Insert(target.name, link);
                    }
                    else
                    {
                        RestoreFocus();
                    }
                },
            };
            state.position = ScreenRect(anchor);
            SearchService.ShowPicker(state);
        }

        private void PickType(VisualElement anchor, bool pickMember)
        {
            List<PickerItem> types = ProjectTypes.All.Select(type => new PickerItem(DisplayName(type), type.Namespace, type)).ToList();
            PickerPopup.Show(ScreenRect(anchor), pickMember ? "Type of the Member" : "Link to a Type", types, picked =>
            {
                var type = (Type)picked.Value;
                if (!pickMember)
                {
                    Insert(DisplayName(type), Link.ForType(type));
                    return;
                }

                List<PickerItem> members = ProjectTypes.MembersOf(type)
                    .GroupBy(member => member is ConstructorInfo ? "#ctor" : member.Name)
                    .Select(group => group.First())
                    .OrderBy(member => member.Name, StringComparer.Ordinal)
                    .Select(member => new PickerItem(MemberName(member), member.MemberType.ToString(), member))
                    .ToList();
                PickerPopup.Show(ScreenRect(anchor), $"Link to a Member of {DisplayName(type)}", members, chosen =>
                {
                    var member = (MemberInfo)chosen.Value;
                    Insert($"{DisplayName(type)}.{MemberName(member)}", Link.ForMember(member));
                }, RestoreFocus);
            }, RestoreFocus);
        }

        private void PickFile()
        {
            string root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            string chosen = EditorUtility.OpenFilePanel("Link to a File", root, string.Empty)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(chosen))
            {
                RestoreFocus();
                return;
            }

            if (!chosen.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Link to a File", "Pick a file inside the project folder: links name files by their path in the project, so they work on every machine.", "OK");
                RestoreFocus();
                return;
            }

            Insert(Path.GetFileNameWithoutExtension(chosen), Link.ForFile(chosen.Substring(root.Length)));
        }

        // The selected text, if any, becomes the link's text.
        private void Insert(string text, Link link)
        {
            int start = Mathf.Min(m_Cursor, m_Select);
            int length = Mathf.Abs(m_Cursor - m_Select);
            string value = m_Field.value ?? string.Empty;
            string selected = length > 0 && start + length <= value.Length ? value.Substring(start, length) : null;
            InsertText(Markdown(string.IsNullOrWhiteSpace(selected) ? text : selected, link));
        }

        private void InsertText(string text)
        {
            string value = m_Field.value ?? string.Empty;
            int start = Mathf.Clamp(Mathf.Min(m_Cursor, m_Select), 0, value.Length);
            int end = Mathf.Clamp(Mathf.Max(m_Cursor, m_Select), 0, value.Length);
            m_Field.value = value.Substring(0, start) + text + value.Substring(end);
            m_Cursor = m_Select = start + text.Length;
            RestoreFocus();
        }

        // Back to the text, with the caret where it was, so writing goes on without the mouse.
        private void RestoreFocus()
        {
            if (m_Owner == null)
            {
                return;
            }

            m_Owner.Focus();
            m_Field.Focus();
            int cursor = m_Cursor;
            int select = m_Select;
            m_Field.schedule.Execute(() => m_Field.SelectRange(cursor, select));
        }

        // An element's world bound is relative to its window's content; popups take screen rectangles.
        private Rect ScreenRect(VisualElement anchor)
        {
            Rect bound = anchor.worldBound;
            return new Rect(m_Owner.position.position + bound.position, bound.size);
        }

        private static string DisplayName(Type type)
        {
            int tick = type.Name.IndexOf('`');
            return tick < 0 ? type.Name : type.Name.Substring(0, tick);
        }

        private static string MemberName(MemberInfo member) => member is ConstructorInfo ? DisplayName(member.DeclaringType) : member.Name;
    }
}

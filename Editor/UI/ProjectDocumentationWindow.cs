using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Lists everything documented in the project in a tree that mirrors the Project window, with search and actions to
    /// edit, select and remove documentation, and to clean up documentation whose object no longer exists. Selecting a
    /// row shows its page beside the tree, so documentation can be browsed without opening anything.
    /// </summary>
    internal sealed class ProjectDocumentationWindow : EditorWindow
    {
        private const string k_MissingFolder = "Missing assets";

        private TreeView m_Tree;
        private ToolbarSearchField m_Search;
        private Label m_Empty;
        private VisualElement m_Page;
        private bool m_RebuildQueued;

        // The selected row's document, kept across rebuilds and domain reloads.
        [SerializeField] private string m_SelectedGuid;
        [SerializeField] private string m_SelectedKey;

        // The paths of collapsed rows, kept across rebuilds and domain reloads; everything else is expanded.
        [SerializeField] private List<string> m_Collapsed = new List<string>();
        private bool m_Restoring;

        [MenuItem("Window/Assets Documentation/Project Documentation")]
        public static void Open()
        {
            var window = GetWindow<ProjectDocumentationWindow>();
            window.titleContent = new GUIContent("Project Documentation", EditorGUIUtility.IconContent("d_TextAsset Icon").image);
            window.minSize = new Vector2(420, 200);
        }

        private void OnEnable()
        {
            DocumentationStore.Changed += QueueRebuild;
            DocumentationStore.Changed += OnPageChanged;
            GeneratedSections.Changed += OnPageChanged;
            EditorApplication.projectChanged += QueueRebuild;
            EditorApplication.hierarchyChanged += QueueRebuild;
        }

        private void OnDisable()
        {
            DocumentationStore.Changed -= QueueRebuild;
            DocumentationStore.Changed -= OnPageChanged;
            GeneratedSections.Changed -= OnPageChanged;
            EditorApplication.projectChanged -= QueueRebuild;
            EditorApplication.hierarchyChanged -= QueueRebuild;
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");

            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-window__toolbar");
            m_Search = new ToolbarSearchField().WithClass("ad-project__search");
            m_Search.RegisterValueChangedCallback(_ => Rebuild());
            toolbar.Add(IconButton(ExpandAll, "PreviewExpand", "Expand All"));
            toolbar.Add(IconButton(CollapseAll, "PreviewCollapse", "Collapse All"));
            toolbar.Add(m_Search);
            toolbar.Add(new Button(RemoveOrphans) { text = "Remove Orphans…", tooltip = "Find documentation whose object no longer exists, and remove it." });
            rootVisualElement.Add(toolbar);

            var split = new TwoPaneSplitView(0, 260, TwoPaneSplitViewOrientation.Horizontal) { viewDataKey = "ad-project-split" }.WithClass("ad-grow");
            var list = new VisualElement().WithClass("ad-project__list");
            m_Tree = new TreeView { fixedItemHeight = 20, selectionType = SelectionType.Single }.WithClass("ad-grow");
            m_Tree.makeItem = MakeRow;
            m_Tree.itemExpandedChanged += OnExpandedChanged;
            m_Tree.bindItem = (element, index) => BindRow(element, m_Tree.GetItemDataForIndex<Node>(index));
            m_Tree.itemsChosen += items =>
            {
                if (items.FirstOrDefault() is Node { Id: { } id })
                {
                    DocumentationEditWindow.Open(id);
                }
            };
            m_Tree.selectionChanged += items =>
            {
                DocumentId? id = (items.FirstOrDefault() as Node)?.Id;
                m_SelectedGuid = id?.AssetGuid;
                m_SelectedKey = id?.Key;
                ShowPage();
            };
            list.Add(m_Tree);

            m_Empty = new Label("Nothing is documented yet. Select an asset or GameObject and tick Documentation in the Inspector.").WithClass("ad-empty");
            m_Empty.style.whiteSpace = WhiteSpace.Normal;
            list.Add(m_Empty);
            split.Add(list);

            m_Page = new VisualElement().WithClass("ad-project__page");
            split.Add(m_Page);
            rootVisualElement.Add(split);
            Rebuild();
            ShowPage();

            // Reopened with a selection (after a domain reload): bring it into view once the tree is laid out.
            if (m_Tree.selectedIndex >= 0)
            {
                m_Tree.schedule.Execute(() => m_Tree.ScrollToItem(m_Tree.selectedIndex));
            }
        }

        private void QueueRebuild(string _) => QueueRebuild();

        private DocumentId? SelectedId => DocumentId.TryParse(m_SelectedGuid, m_SelectedKey, out DocumentId id) ? id : null;

        private void OnPageChanged(string assetGuid)
        {
            if (assetGuid == null || assetGuid == m_SelectedGuid)
            {
                ShowPage();
            }
        }

        // The selected document's page, with its name and buttons to edit it and select its object.
        private void ShowPage()
        {
            if (m_Page == null)
            {
                return;
            }

            m_Page.Clear();
            if (SelectedId is not { } id || !DocumentationStore.Exists(id))
            {
                m_Page.Add(new Label("Select documentation in the list to read it here. Double-click to edit it.").WithClass("ad-empty"));
                return;
            }

            DocumentationEntry entry = DocumentationStore.Read(id);
            bool missing = DocumentTargets.AssetPathOf(DocumentId.ForAsset(id.AssetGuid)) == null;
            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-window__toolbar");
            toolbar.Add(new Label(entry?.Name ?? id.ToString()).WithClass("ad-popup__title").WithClass("ad-grow"));
            var select = new Button(() => DocumentTargets.Reveal(id)) { text = "Select", tooltip = "Select it in the Project or Hierarchy window." };
            select.SetEnabled(!missing);
            toolbar.Add(select);
            toolbar.Add(new Button(() => DocumentationEditWindow.Open(id)) { text = "Edit" });
            m_Page.Add(toolbar);
            m_Page.Add(DocumentationPage.Create(id));
        }

        // Changes come in bursts (a folder move, an orphan cleanup): rebuild once, on the next editor update.
        private void QueueRebuild()
        {
            if (m_RebuildQueued || m_Tree == null)
            {
                return;
            }

            m_RebuildQueued = true;
            EditorApplication.delayCall += () =>
            {
                m_RebuildQueued = false;
                if (this != null)
                {
                    Rebuild();
                }
            };
        }

        private void Rebuild()
        {
            if (m_Tree == null)
            {
                return;
            }

            List<TreeViewItemData<Node>> roots = BuildTree(m_Search.value);
            m_Tree.SetRootItems(roots);
            m_Tree.Rebuild();

            RestoreExpansion();
            if (SelectedId is { } selected && FindItem(roots, selected) is { } item)
            {
                m_Tree.SetSelectionByIdWithoutNotify(new[] { item });
            }

            bool empty = roots.Count == 0;
            m_Tree.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            m_Empty.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            m_Empty.text = string.IsNullOrEmpty(m_Search.value)
                ? "Nothing is documented yet. Select an asset or GameObject and tick Documentation in the Inspector."
                : "No documentation matches the search.";
        }

        private static Button IconButton(Action clicked, string icon, string tooltip)
        {
            var button = new Button(clicked) { tooltip = tooltip }.WithClass("ad-icon-button");
            button.Add(new Image { image = EditorGUIUtility.IconContent(icon).image }.WithClass("ad-icon-button__icon"));
            return button;
        }

        // Expanded but for the rows the user collapsed; a search shows every match.
        private void RestoreExpansion()
        {
            m_Restoring = true;
            m_Tree.ExpandAll();
            if (string.IsNullOrEmpty(m_Search.value))
            {
                var collapsed = new HashSet<string>(m_Collapsed);
                foreach (int id in m_Tree.viewController.GetAllItemIds())
                {
                    if (collapsed.Contains(m_Tree.GetItemDataForId<Node>(id).Path))
                    {
                        m_Tree.CollapseItem(id);
                    }
                }
            }

            m_Restoring = false;
        }

        private void OnExpandedChanged(TreeViewExpansionChangedArgs args)
        {
            if (m_Restoring || !string.IsNullOrEmpty(m_Search.value))
            {
                return;
            }

            IEnumerable<int> ids = args.isAppliedToAllChildren
                ? m_Tree.viewController.GetAllItemIds(new[] { args.id })
                : new[] { args.id };
            foreach (int id in ids)
            {
                string path = m_Tree.GetItemDataForId<Node>(id).Path;
                m_Collapsed.Remove(path);
                if (!args.isExpanded)
                {
                    m_Collapsed.Add(path);
                }
            }
        }

        // While searching, the buttons change only what's shown; the folding kept for the full tree stays.
        private void ExpandAll()
        {
            if (!string.IsNullOrEmpty(m_Search.value))
            {
                m_Tree.ExpandAll();
                return;
            }

            m_Collapsed.Clear();
            RestoreExpansion();
        }

        private void CollapseAll()
        {
            if (!string.IsNullOrEmpty(m_Search.value))
            {
                m_Tree.CollapseAll();
                return;
            }

            m_Collapsed.Clear();
            foreach (int id in m_Tree.viewController.GetAllItemIds())
            {
                if (m_Tree.viewController.HasChildren(id))
                {
                    m_Collapsed.Add(m_Tree.GetItemDataForId<Node>(id).Path);
                }
            }

            RestoreExpansion();
        }

        private static int? FindItem(IEnumerable<TreeViewItemData<Node>> items, DocumentId id)
        {
            foreach (TreeViewItemData<Node> item in items)
            {
                if (item.data.Id is { } itemId && itemId.Equals(id))
                {
                    return item.id;
                }

                if (FindItem(item.children, id) is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>One row: a folder or asset on the way to documentation, or a documented object.</summary>
        private sealed class Node
        {
            public string Name;
            public string Path;
            public DocumentId? Id;
            public bool Missing;
            public bool IsObject;
            public readonly List<Node> Children = new List<Node>();
        }

        private static List<TreeViewItemData<Node>> BuildTree(string search)
        {
            var folders = new Dictionary<string, Node>();
            var roots = new List<Node>();
            foreach (string guid in DocumentationStore.GetDocumentedAssets())
            {
                List<DocumentId> ids = DocumentationStore.GetDocumentedIds(guid).ToList();
                string path = DocumentTargets.AssetPathOf(DocumentId.ForAsset(guid));
                Node asset = path != null
                    ? NodeAt(path)
                    : NodeAt(k_MissingFolder + "/" + (DocumentationStore.Read(ids.FirstOrDefault(i => i.IsAsset))?.Name ?? guid));
                asset.Missing = path == null;
                foreach (DocumentId id in ids)
                {
                    if (id.IsAsset)
                    {
                        asset.Id = id;
                        continue;
                    }

                    string name = DocumentationStore.Read(id)?.Name ?? id.Key;
                    asset.Children.Add(new Node { Name = name, Path = asset.Path + "/" + name, Id = id, IsObject = true, Missing = asset.Missing });
                }
            }

            int nextId = 0;
            return Filter(roots).Select(ToItem).ToList();

            Node NodeAt(string path)
            {
                if (folders.TryGetValue(path, out Node node))
                {
                    return node;
                }

                int slash = path.LastIndexOf('/');
                node = new Node { Name = slash < 0 ? path : path.Substring(slash + 1), Path = path };
                folders[path] = node;
                (slash < 0 ? roots : NodeAt(path.Substring(0, slash)).Children).Add(node);
                return node;
            }

            IEnumerable<Node> Filter(IEnumerable<Node> nodes)
            {
                foreach (Node node in nodes.OrderBy(n => n.IsObject).ThenBy(n => n.Children.Count == 0).ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
                {
                    List<Node> children = Filter(node.Children).ToList();
                    bool matches = string.IsNullOrEmpty(search) || node.Id != null && node.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matches && children.Count == 0)
                    {
                        continue;
                    }

                    node.Children.Clear();
                    node.Children.AddRange(children);
                    yield return node;
                }
            }

            TreeViewItemData<Node> ToItem(Node node) =>
                new TreeViewItemData<Node>(nextId++, node, node.Children.Select(ToItem).ToList());
        }

        private VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ad-project__row");
            row.Add(new Image().WithClass("ad-project__icon"));
            row.Add(new Label().WithClass("ad-grow"));
            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (row.userData is not Node { Id: { } id } node)
                {
                    return;
                }

                evt.menu.AppendAction("Edit", _ => DocumentationEditWindow.Open(id));
                evt.menu.AppendAction("Select", _ => DocumentTargets.Reveal(id), node.Missing ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendSeparator();
                evt.menu.AppendAction("Remove Documentation…", _ => Remove(id, node.Name));
            }));
            return row;
        }

        private static void BindRow(VisualElement row, Node node)
        {
            row.userData = node;
            var icon = row.Q<Image>();
            var label = row.Q<Label>();
            label.text = node.Name;
            icon.image = node.IsObject ? EditorGUIUtility.IconContent("GameObject Icon").image
                : node.Missing || node.Path == k_MissingFolder ? EditorGUIUtility.IconContent("console.warnicon.sml").image
                : AssetDatabase.GetCachedIcon(node.Path);
            label.EnableInClassList("ad-project__name--undocumented", node.Id == null);
            label.EnableInClassList("ad-project__name--missing", node.Missing);
            row.tooltip = node.Missing ? "This asset no longer exists. Remove orphans to clean up its documentation." : node.Id == null ? "Not documented itself." : "Select to read, double-click to edit.";
        }

        private static void Remove(DocumentId id, string name)
        {
            if (EditorUtility.DisplayDialog("Remove Documentation", $"Remove the documentation of {name}? This can't be undone, except through version control.", "Remove", "Cancel"))
            {
                DocumentationEditWindow.CloseFor(id);
                DocumentationStore.Delete(id);
            }
        }

        private static void RemoveOrphans()
        {
            List<DocumentId> orphans;
            try
            {
                EditorUtility.DisplayProgressBar("Assets Documentation", "Looking for orphaned documentation…", 0.5f);
                orphans = DocumentationStore.FindOrphans();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (orphans.Count == 0)
            {
                EditorUtility.DisplayDialog("Remove Orphans", "No orphaned documentation found: every documented object still exists.", "OK");
                return;
            }

            string list = string.Join("\n", orphans.Take(10).Select(id => "• " + (DocumentationStore.Read(id)?.Name ?? id.ToString())));
            if (orphans.Count > 10)
            {
                list += $"\n… and {orphans.Count - 10} more";
            }

            if (EditorUtility.DisplayDialog("Remove Orphans", $"{orphans.Count} documented objects no longer exist:\n\n{list}\n\nRemove their documentation?", "Remove", "Cancel"))
            {
                foreach (DocumentId id in orphans)
                {
                    DocumentationEditWindow.CloseFor(id);
                    DocumentationStore.Delete(id);
                }
            }
        }
    }
}

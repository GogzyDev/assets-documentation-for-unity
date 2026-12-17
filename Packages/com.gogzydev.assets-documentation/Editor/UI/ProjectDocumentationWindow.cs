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
    /// edit, select and remove documentation, and to clean up documentation whose object no longer exists.
    /// </summary>
    internal sealed class ProjectDocumentationWindow : EditorWindow
    {
        private const string k_MissingFolder = "Missing assets";

        private TreeView m_Tree;
        private ToolbarSearchField m_Search;
        private Label m_Empty;
        private bool m_RebuildQueued;

        [MenuItem("Window/Assets Documentation/Project Documentation")]
        public static void Open()
        {
            var window = GetWindow<ProjectDocumentationWindow>();
            window.titleContent = new GUIContent("Project Documentation", EditorGUIUtility.IconContent("d_TextAsset Icon").image);
            window.minSize = new Vector2(280, 200);
        }

        private void OnEnable()
        {
            DocumentationStore.Changed += QueueRebuild;
            EditorApplication.projectChanged += QueueRebuild;
            EditorApplication.hierarchyChanged += QueueRebuild;
        }

        private void OnDisable()
        {
            DocumentationStore.Changed -= QueueRebuild;
            EditorApplication.projectChanged -= QueueRebuild;
            EditorApplication.hierarchyChanged -= QueueRebuild;
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");

            var toolbar = new VisualElement().WithClass("ad-toolbar").WithClass("ad-window__toolbar");
            m_Search = new ToolbarSearchField().WithClass("ad-project__search");
            m_Search.RegisterValueChangedCallback(_ => Rebuild());
            toolbar.Add(m_Search);
            toolbar.Add(new Button(RemoveOrphans) { text = "Remove Orphans…", tooltip = "Find documentation whose object no longer exists, and remove it." });
            rootVisualElement.Add(toolbar);

            m_Tree = new TreeView { fixedItemHeight = 20, selectionType = SelectionType.Single }.WithClass("ad-grow");
            m_Tree.makeItem = MakeRow;
            m_Tree.bindItem = (element, index) => BindRow(element, m_Tree.GetItemDataForIndex<Node>(index));
            m_Tree.itemsChosen += items =>
            {
                if (items.FirstOrDefault() is Node { Id: { } id })
                {
                    DocumentationEditWindow.Open(id);
                }
            };
            rootVisualElement.Add(m_Tree);

            m_Empty = new Label("Nothing is documented yet. Select an asset or GameObject and tick Documentation in the Inspector.").WithClass("ad-empty");
            m_Empty.style.whiteSpace = WhiteSpace.Normal;
            rootVisualElement.Add(m_Empty);
            Rebuild();
        }

        private void QueueRebuild(string _) => QueueRebuild();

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

            // Only documented things are listed, so the tree is small enough to show whole.
            m_Tree.ExpandAll();

            bool empty = roots.Count == 0;
            m_Tree.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            m_Empty.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            m_Empty.text = string.IsNullOrEmpty(m_Search.value)
                ? "Nothing is documented yet. Select an asset or GameObject and tick Documentation in the Inspector."
                : "No documentation matches the search.";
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
            row.tooltip = node.Missing ? "This asset no longer exists. Remove orphans to clean up its documentation." : node.Id == null ? "Not documented itself." : "Double-click to edit.";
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

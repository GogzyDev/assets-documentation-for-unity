using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AssetsDocumentation
{
    /// <summary>
    /// Keeps documentation of scene objects in step with their scenes: moves it with a GameObject moved to another
    /// scene, and updates stored names when a scene is saved.
    /// </summary>
    /// <remarks>
    /// Names follow the saved scene rather than every edit, so documentation never describes changes that were
    /// discarded. A move is followed at once: the GameObject keeps its file id in the other scene, so its documentation
    /// only changes folders, and waiting for both scenes to be saved would lose track of it.
    /// </remarks>
    internal static partial class SceneChangeTracker
    {
        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            EditorSceneManager.sceneSaved += OnSceneSaved;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
        }

        private static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectParent)
                {
                    continue;
                }

                stream.GetChangeGameObjectParentEvent(i, out ChangeGameObjectParentEventArgs change);
                if (change.previousScene != change.newScene)
                {
                    MoveToScene(EditorUtility.EntityIdToObject(change.entityId) as GameObject, change.previousScene.path);
                }
            }
        }

        /// <summary>
        /// Moves the documentation of <paramref name="moved"/> and everything under it from the scene at
        /// <paramref name="previousScenePath"/> to the scene it's in now.
        /// </summary>
        internal static void MoveToScene(GameObject moved, string previousScenePath)
        {
            string previousGuid = AssetDatabase.AssetPathToGUID(previousScenePath);
            if (moved == null || string.IsNullOrEmpty(previousGuid) || !DocumentationStore.IsDocumented(previousGuid))
            {
                return;
            }

            foreach (Transform transform in moved.GetComponentsInChildren<Transform>(true))
            {
                if (DocumentId.TryGet(transform.gameObject, out DocumentId id, out _) && id.AssetGuid != previousGuid)
                {
                    DocumentationStore.Move(new DocumentId(previousGuid, id.FileId), id);
                }
            }
        }

        private static void OnSceneSaved(Scene scene)
        {
            string guid = AssetDatabase.AssetPathToGUID(scene.path);
            List<DocumentId> documented = DocumentationStore.GetDocumentedIds(guid).Where(id => !id.IsAsset).ToList();
            if (documented.Count == 0)
            {
                return;
            }

            var names = new Dictionary<ulong, string>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                {
                    if (DocumentId.TryGet(transform.gameObject, out DocumentId id, out _))
                    {
                        names[id.FileId] = transform.gameObject.name;
                    }
                }
            }

            foreach (DocumentId id in documented)
            {
                if (names.TryGetValue(id.FileId, out string name))
                {
                    DocumentationStore.UpdateName(id, name);
                }
            }
        }
    }
}

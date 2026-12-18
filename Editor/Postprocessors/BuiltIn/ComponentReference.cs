using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Names one component of a documented GameObject. Postprocessor settings are saved outside <c>Assets/</c>, where
    /// a reference to an object in a scene can't be saved, so it keeps the component's file id (the same in every view
    /// of it, as for documented objects) and its type name, which also finds it if the file id changes.
    /// </summary>
    [Serializable]
    internal struct ComponentReference
    {
        [SerializeField] private string m_Type;
        [SerializeField] private ulong m_FileId;

        public ComponentReference(Component component)
        {
            m_Type = component.GetType().FullName;
            m_FileId = DocumentId.TryGetStored(component, out _, out ulong fileId) ? fileId : 0;
        }

        /// <summary>The type's full name, shown when the object isn't loaded.</summary>
        public string TypeName => m_Type;

        public bool IsSet => !string.IsNullOrEmpty(m_Type);

        /// <summary>The component on <paramref name="gameObject"/>: by file id, else the first of its type.</summary>
        public Component Find(GameObject gameObject)
        {
            if (!IsSet)
            {
                return null;
            }

            Component[] components = gameObject.GetComponents<Component>().Where(c => c != null).ToArray();
            ulong wanted = m_FileId;
            string type = m_Type;
            return components.FirstOrDefault(c => wanted != 0 && DocumentId.TryGetStored(c, out _, out ulong fileId) && fileId == wanted)
                ?? components.FirstOrDefault(c => c.GetType().FullName == type);
        }
    }

    /// <summary>
    /// Picks a <see cref="ComponentReference"/> from the documented object's scripts in its edit window; shows the
    /// saved type name when the object isn't loaded, as in a scene that isn't open.
    /// </summary>
    [CustomPropertyDrawer(typeof(ComponentReference))]
    internal sealed class ComponentReferenceDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty type = property.FindPropertyRelative("m_Type");
            var window = property.serializedObject.targetObject as DocumentationEditWindow;
            var target = window != null ? DocumentTargets.Find(window.Id) as GameObject : null;
            if (target == null)
            {
                var label = new TextField(property.displayName) { value = string.IsNullOrEmpty(type.stringValue) ? "(none)" : type.stringValue, isReadOnly = true };
                label.tooltip = "Open the object's scene to choose another component.";
                return label;
            }

            List<MonoBehaviour> choices = SerializedFieldsPostprocessor.ScriptsOn(target);
            List<string> names = choices.Select((c, i) => choices.Count(o => o.GetType() == c.GetType()) > 1 ? $"{c.GetType().Name} ({i + 1})" : c.GetType().Name).ToList();
            var current = new ComponentReference();
            object boxed = property.boxedValue;
            if (boxed is ComponentReference saved)
            {
                current = saved;
            }

            int index = choices.IndexOf(current.Find(target) as MonoBehaviour);
            var dropdown = new DropdownField(property.displayName, names, Math.Max(index, 0)) { tooltip = "The component whose fields are listed." };
            dropdown.RegisterValueChangedCallback(_ =>
            {
                property.boxedValue = new ComponentReference(choices[dropdown.index]);
                property.serializedObject.ApplyModifiedProperties();
            });
            return dropdown;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Lists the serialized fields of a ScriptableObject, or of one script on a GameObject, in a table: name, type,
    /// tooltip and, optionally, value. Data assets and configurable components are often documented field by field;
    /// this keeps that list in step with the code and the object.
    /// </summary>
    [Serializable]
    public sealed class SerializedFieldsPostprocessor : BuiltInPostprocessor
    {
        private const int k_MaxDepth = 3;
        private const int k_MaxItems = 8;
        private const string k_Separator = "; ";

        private static readonly string[] s_UnityNamespaces = { "UnityEngine", "UnityEditor", "Unity.", "TMPro" };

        [Tooltip("On a GameObject: the script whose fields are listed.")]
        [SerializeField] private ComponentReference m_Component;

        [Tooltip("Show each field's value.")]
        [SerializeField] private bool m_Values = true;

        [Tooltip("The fields to list, by their name in the Inspector or in code. Leave it empty to list every field.")]
        [SerializeField] private List<string> m_Fields = new List<string>();

        public SerializedFieldsPostprocessor()
            : base("Fields")
        {
        }

        public override string DisplayName => "Serialized Fields";

        public override string Description => "a table of the fields of a ScriptableObject or of one of its scripts";

        public override Texture Icon => TypeIcon(typeof(ScriptableObject));

        /// <summary>The scripts of the project's own types on <paramref name="gameObject"/>, which this can describe.</summary>
        internal static List<MonoBehaviour> ScriptsOn(GameObject gameObject) =>
            gameObject.GetComponents<MonoBehaviour>().Where(c => c != null && IsOwnType(c.GetType())).ToList();

        public override bool AppliesTo(Object target) =>
            target is ScriptableObject scriptableObject && EditorUtility.IsPersistent(target) && IsOwnType(scriptableObject.GetType())
            || target is GameObject gameObject && ScriptsOn(gameObject).Count > 0;

        public override void OnAdded(PostprocessContext context)
        {
            if (context.Target is GameObject gameObject && ScriptsOn(gameObject).FirstOrDefault() is { } first)
            {
                m_Component = new ComponentReference(first);
            }
        }

        private protected override void Write(PostprocessContext context, StringBuilder text)
        {
            Object target = context.Target;
            if (target is GameObject gameObject)
            {
                target = m_Component.Find(gameObject);
                if (target == null)
                {
                    text.Append(m_Component.IsSet
                        ? $"*{Escape(m_Component.TypeName)} isn't on this object any more. Choose another script in the settings.*\n"
                        : "*Choose a script in the settings.*\n");
                    return;
                }
            }

            context.DependsOnType(target.GetType());
            var rows = new List<IReadOnlyList<string>>();
            using (var serializedObject = new SerializedObject(target))
            {
                SerializedProperty property = serializedObject.GetIterator();
                bool enterChildren = true;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (property.propertyPath != "m_Script" && IsListed(property))
                    {
                        rows.Add(Row(context, property, target.GetType()));
                    }
                }
            }

            if (rows.Count == 0)
            {
                text.Append(m_Fields.Count > 0 ? "*None of the chosen fields exist.*\n" : "*No serialized fields.*\n");
                return;
            }

            if (context.Target is GameObject)
            {
                text.Append("Fields of ").Append(context.Link(target.GetType())).Append(":\n\n");
            }

            AppendTable(text, m_Values ? new[] { "Field", "Type", "Description", "Value" } : new[] { "Field", "Type", "Description" }, rows);
        }

        private static bool IsOwnType(Type type)
        {
            string ns = type.Namespace ?? string.Empty;
            return !s_UnityNamespaces.Any(prefix => ns.StartsWith(prefix, StringComparison.Ordinal));
        }

        private bool IsListed(SerializedProperty property) =>
            m_Fields.Count == 0 || m_Fields.Any(field => field.Trim() == property.name || field.Trim() == property.displayName);

        private IReadOnlyList<string> Row(PostprocessContext context, SerializedProperty property, Type ownerType)
        {
            FieldInfo field = FieldOf(ownerType, property.propertyPath);
            DependsOnCode(context, field);
            Type fieldType = field?.FieldType;
            var row = new List<string> { Escape(property.displayName), TypeName(context, fieldType, property), Escape(property.tooltip) };
            if (m_Values)
            {
                row.Add(Value(context, property, fieldType, 0));
            }

            return row;
        }

        // Display names, tooltips and enum names come from code, which can live in other scripts than the target's.
        private static void DependsOnCode(PostprocessContext context, FieldInfo field)
        {
            if (field == null)
            {
                return;
            }

            context.DependsOnType(field.DeclaringType);
            Type type = ElementTypeOf(field.FieldType) ?? field.FieldType;
            if (type.IsEnum || !type.IsPrimitive && type != typeof(string) && !typeof(Object).IsAssignableFrom(type))
            {
                context.DependsOnType(type);
            }
        }

        // Every named type in it is a link: array elements and generic arguments too. Names are code; the punctuation
        // between them is plain text, since code spans side by side would merge.
        private static string TypeName(PostprocessContext context, Type type, SerializedProperty property)
        {
            if (type == null)
            {
                return $"`{(property.propertyType == SerializedPropertyType.ManagedReference ? "SerializeReference" : property.type)}`";
            }

            if (type.IsArray)
            {
                return TypeName(context, type.GetElementType(), property) + "\\[\\]";
            }

            if (type.IsGenericType)
            {
                Type definition = type.GetGenericTypeDefinition();
                IEnumerable<string> arguments = type.GetGenericArguments().Select(argument => TypeName(context, argument, property));
                return context.Link(definition, $"`{definition.Name.Split('`')[0]}`") + "&lt;" + string.Join(", ", arguments) + "&gt;";
            }

            return context.Link(type, $"`{FriendlyName(type)}`");
        }

        private static string FriendlyName(Type type) => type == typeof(float) ? "float"
            : type == typeof(int) ? "int"
            : type == typeof(bool) ? "bool"
            : type == typeof(string) ? "string"
            : type == typeof(double) ? "double"
            : type == typeof(long) ? "long"
            : type.Name;

        private static string Value(PostprocessContext context, SerializedProperty property, Type fieldType, int depth)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return property.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean:
                    return property.boolValue ? "true" : "false";
                case SerializedPropertyType.Float:
                    return property.doubleValue.ToString("0.###", CultureInfo.InvariantCulture);
                case SerializedPropertyType.String:
                    return string.IsNullOrEmpty(property.stringValue) ? "*(empty)*" : $"\"{Escape(property.stringValue)}\"";
                case SerializedPropertyType.Color:
                    return Swatch(property.colorValue);
                case SerializedPropertyType.ObjectReference:
                    Object reference = property.objectReferenceValue;
                    return reference == null ? "*(none)*" : context.Link(reference);
                case SerializedPropertyType.Enum:
                    return property.enumValueIndex >= 0 && property.enumValueIndex < property.enumDisplayNames.Length
                        ? $"`{property.enumDisplayNames[property.enumValueIndex]}`"
                        : $"`{property.intValue}`";
                case SerializedPropertyType.Vector2:
                    return Vector(property.vector2Value.x, property.vector2Value.y);
                case SerializedPropertyType.Vector3:
                    return Vector(property.vector3Value.x, property.vector3Value.y, property.vector3Value.z);
                case SerializedPropertyType.Vector4:
                    return Vector(property.vector4Value.x, property.vector4Value.y, property.vector4Value.z, property.vector4Value.w);
                case SerializedPropertyType.Gradient:
                    Gradient gradient = property.gradientValue;
                    return gradient == null || gradient.colorKeys.Length == 0 ? "*(empty)*" : string.Join(" ", gradient.colorKeys.Select(key => Swatch(key.color)));
                case SerializedPropertyType.Vector2Int:
                case SerializedPropertyType.Vector3Int:
                case SerializedPropertyType.Rect:
                case SerializedPropertyType.Bounds:
                case SerializedPropertyType.Quaternion:
                    return Escape(property.boxedValue?.ToString() ?? string.Empty);
                case SerializedPropertyType.AnimationCurve:
                    return $"*(curve, {property.animationCurveValue.length} keys)*";
                case SerializedPropertyType.ManagedReference:
                    return ManagedReference(context, property, depth);
                case SerializedPropertyType.Generic when fieldType != null && typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(fieldType):
                    return Listeners(context, property);
                case SerializedPropertyType.Generic:
                    return property.isArray ? Collection(context, property, fieldType, depth) : Nested(context, property, fieldType, depth);
                default:
                    return Escape(property.boxedValue?.ToString() ?? property.type);
            }
        }

        private static string Vector(params float[] components) => "(" + string.Join(", ", components.Select(Number)) + ")";

        // A UnityEvent's persistent listeners, as "Target.Method".
        private static string Listeners(PostprocessContext context, SerializedProperty property)
        {
            SerializedProperty calls = property.FindPropertyRelative("m_PersistentCalls.m_Calls");
            if (calls == null || calls.arraySize == 0)
            {
                return "*(no listeners)*";
            }

            var listeners = new List<string>();
            for (int i = 0; i < calls.arraySize; i++)
            {
                SerializedProperty call = calls.GetArrayElementAtIndex(i);
                Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                string method = call.FindPropertyRelative("m_MethodName").stringValue;
                listeners.Add((target == null ? "*(none)*" : context.Link(target)) + (string.IsNullOrEmpty(method) ? string.Empty : $".`{method}`"));
            }

            return string.Join(", ", listeners);
        }

        private static string Collection(PostprocessContext context, SerializedProperty property, Type fieldType, int depth)
        {
            int count = property.arraySize;
            if (count == 0)
            {
                return "*(empty)*";
            }

            Type elementType = ElementTypeOf(fieldType);
            bool simple = elementType == null || elementType.IsPrimitive || elementType.IsEnum || elementType == typeof(string) || typeof(Object).IsAssignableFrom(elementType);
            var items = new List<string>();
            for (int i = 0; i < Math.Min(count, k_MaxItems); i++)
            {
                string item = Value(context, property.GetArrayElementAtIndex(i), elementType, depth + 1);
                items.Add(simple ? item : $"[{i}] {item}");
            }

            string joiner = simple ? ", " : k_Separator;
            string more = count > k_MaxItems ? $"{joiner}*(+{count - k_MaxItems} more)*" : string.Empty;
            return $"**{count} item{(count == 1 ? "" : "s")}:** {string.Join(joiner, items)}{more}";
        }

        private static string Nested(PostprocessContext context, SerializedProperty property, Type fieldType, int depth)
        {
            if (depth >= k_MaxDepth)
            {
                return "(…)";
            }

            var fields = new List<string>();
            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            bool enterChildren = true;
            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
            {
                enterChildren = false;
                FieldInfo field = FieldOf(fieldType, child.propertyPath.Substring(property.propertyPath.Length + 1));
                DependsOnCode(context, field);
                fields.Add($"**{Escape(child.displayName)}:** {Value(context, child, field?.FieldType, depth + 1)}");
            }

            return fields.Count == 0 ? "(…)" : string.Join(k_Separator, fields);
        }

        private static string ManagedReference(PostprocessContext context, SerializedProperty property, int depth)
        {
            object value = property.managedReferenceValue;
            if (value == null)
            {
                return "*(none)*";
            }

            string name = $"**{Escape(value.GetType().Name)}**";
            return depth >= k_MaxDepth ? name + " (…)" : name + k_Separator + Nested(context, property, value.GetType(), depth);
        }

        private static Type ElementTypeOf(Type type) =>
            type == null ? null : type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : null;

        // The field behind a property path, through nested types and collection elements.
        private static FieldInfo FieldOf(Type type, string path)
        {
            FieldInfo field = null;
            string[] parts = path.Split('.');
            for (int i = 0; i < parts.Length && type != null; i++)
            {
                if (parts[i] == "Array" && i + 1 < parts.Length && parts[i + 1].StartsWith("data[", StringComparison.Ordinal))
                {
                    type = ElementTypeOf(type);
                    i++;
                    continue;
                }

                field = null;
                for (Type declaring = type; declaring != null && field == null; declaring = declaring.BaseType)
                {
                    field = declaring.GetField(parts[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                }

                type = field?.FieldType;
            }

            return field;
        }

    }
}

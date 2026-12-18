using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;

namespace AssetsDocumentation
{
    /// <summary>
    /// The types a link can point at: those compiled from the project's own scripts, under <c>Assets/</c> or in a
    /// package that isn't Unity's (<c>com.unity.*</c>) or this one. Also finds the script that declares a type, to open it.
    /// </summary>
    /// <remarks>
    /// Project assemblies come from <see cref="CompilationPipeline"/>, loaded ones from <see cref="TypeCache"/>, both public and
    /// stable across Unity versions; source paths are compared after normalising, as they may be relative or absolute.
    /// Cached until the next domain reload, which any script change causes.
    /// </remarks>
    internal static class ProjectTypes
    {
        private static List<Type> s_Types;
        private static Dictionary<string, Type> s_ByName;
        private static Dictionary<string, string[]> s_SourcesByAssembly;

        /// <summary>Every linkable type, ordered by full name.</summary>
        public static IReadOnlyList<Type> All
        {
            get
            {
                Build();
                return s_Types;
            }
        }

        /// <summary>Finds a type by its name in links (<see cref="Link.NameOf"/>).</summary>
        public static Type Find(string name)
        {
            Build();
            return name != null && s_ByName.TryGetValue(name, out Type type) ? type : null;
        }

        /// <summary>The members a link can point at: declared methods, properties, fields, events and constructors.</summary>
        public static IEnumerable<MemberInfo> MembersOf(Type type) =>
            type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(member => member.MemberType is MemberTypes.Method or MemberTypes.Property or MemberTypes.Field or MemberTypes.Event or MemberTypes.Constructor)
                .Where(member => !Attribute.IsDefined(member, typeof(CompilerGeneratedAttribute)) && member.Name.IndexOf('<') < 0)
                .Where(member => member is not MethodInfo { IsSpecialName: true })
                .Where(member => member is not ConstructorInfo { IsStatic: true });

        /// <summary>Finds a member by its name in links, <c>Type.Member</c>; overloads share a name, so the first is returned.</summary>
        public static MemberInfo FindMember(string name, out Type declaringType)
        {
            declaringType = null;
            int dot = name?.LastIndexOf('.') ?? -1;
            if (dot <= 0)
            {
                return null;
            }

            // Constructors are "#ctor", which contains no dot, so the last dot always separates type and member.
            declaringType = Find(name.Substring(0, dot));
            string memberName = name.Substring(dot + 1);
            return declaringType == null ? null
                : MembersOf(declaringType).FirstOrDefault(member => (member is ConstructorInfo ? "#ctor" : member.Name) == memberName);
        }

        /// <summary>The script declaring <paramref name="type"/>, or null when none is found.</summary>
        public static MonoScript ScriptOf(Type type, out int line)
        {
            line = -1;
            Type outer = type;
            while (outer.DeclaringType != null)
            {
                outer = outer.DeclaringType;
            }

            // Fast path: a script whose class is the type (one type per file, named after it).
            foreach (string guid in AssetDatabase.FindAssets($"t:MonoScript {StripArity(outer.Name)}"))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script != null && script.GetClass() == outer && type == outer)
                {
                    return script;
                }
            }

            // Otherwise search the sources of the type's assembly for its declaration.
            Build();
            if (!s_SourcesByAssembly.TryGetValue(type.Assembly.GetName().Name, out string[] sources))
            {
                return null;
            }

            var declaration = new Regex($@"\b(class|struct|interface|enum|record)\s+{Regex.Escape(StripArity(type.Name))}\b");
            foreach (string source in sources)
            {
                int found = FindLine(source, declaration);
                if (found >= 0)
                {
                    line = found;
                    return AssetDatabase.LoadAssetAtPath<MonoScript>(source);
                }
            }

            return null;
        }

        /// <summary>The line of a member's declaration in its type's script, or -1.</summary>
        public static int LineOf(MonoScript script, MemberInfo member)
        {
            string name = member is ConstructorInfo ? StripArity(member.DeclaringType.Name) : member.Name;
            return FindLine(AssetDatabase.GetAssetPath(script), new Regex($@"\b{Regex.Escape(name)}\s*(\(|<|\{{|=|;|$)"));
        }

        private static int FindLine(string path, Regex pattern)
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (IOException)
            {
                return -1;
            }
            catch (UnauthorizedAccessException)
            {
                return -1;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].TrimStart();
                if (!trimmed.StartsWith("//") && pattern.IsMatch(lines[i]))
                {
                    return i + 1;
                }
            }

            return -1;
        }

        private static string StripArity(string name)
        {
            int tick = name.IndexOf('`');
            return tick < 0 ? name : name.Substring(0, tick);
        }

        private static void Build()
        {
            if (s_Types != null)
            {
                return;
            }

            string root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            s_SourcesByAssembly = new Dictionary<string, string[]>();
            foreach (UnityEditor.Compilation.Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.Editor))
            {
                string[] sources = assembly.sourceFiles.Select(path => ToProjectPath(path, root)).Where(IsProjectSource).ToArray();
                if (sources.Length > 0)
                {
                    s_SourcesByAssembly[assembly.name] = sources;
                }
            }

            // TypeCache gives the loaded assemblies without walking the app domain; each project assembly then lists
            // all its types, interfaces included (they don't derive from object, so TypeCache doesn't return them).
            s_Types = TypeCache.GetTypesDerivedFrom<object>()
                .Select(type => type.Assembly)
                .Distinct()
                .Where(assembly => s_SourcesByAssembly.ContainsKey(assembly.GetName().Name))
                .SelectMany(LoadableTypes)
                .Where(IsLinkable)
                .ToList();
            s_Types.Sort((a, b) => string.CompareOrdinal(Link.NameOf(a), Link.NameOf(b)));
            s_ByName = new Dictionary<string, Type>();
            foreach (Type type in s_Types)
            {
                s_ByName[Link.NameOf(type)] = type;
            }
        }

        private static string ToProjectPath(string path, string root)
        {
            string normalized = path.Replace('\\', '/');
            return normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? normalized.Substring(root.Length) : normalized;
        }

        // This package's own editor code isn't the user's to document.
        private static bool IsProjectSource(string path) =>
            path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("Packages/com.unity.", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("Packages/" + PackageStyles.PACKAGE_NAME + "/Editor/", StringComparison.OrdinalIgnoreCase);

        private static IEnumerable<Type> LoadableTypes(System.Reflection.Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(type => type != null);
            }
        }

        // Leaves out what the compiler and Unity's tooling generate: closures, state machines, array helpers.
        private static bool IsLinkable(Type type) =>
            type.FullName != null
            && type.FullName.IndexOf('<') < 0
            && !type.Name.StartsWith("__", StringComparison.Ordinal)
            && type.Name != "MonoScriptData"
            && !type.IsGenericParameter
            && !Attribute.IsDefined(type, typeof(CompilerGeneratedAttribute));
    }
}

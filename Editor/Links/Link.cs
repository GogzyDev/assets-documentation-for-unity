using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>What a <see cref="Link"/> points at.</summary>
    internal enum LinkKind
    {
        /// <summary>An asset, or an object inside one: <c>asset:&lt;guid&gt;</c> or <c>asset:&lt;guid&gt;/&lt;fileId&gt;</c>.</summary>
        Asset,

        /// <summary>A type by its full name: <c>type:Game.Player</c>.</summary>
        Type,

        /// <summary>A type's member: <c>member:Game.Player.Jump</c>.</summary>
        Member,

        /// <summary>A file by its path from the project folder: <c>file:Docs/guide.md</c>.</summary>
        File,
    }

    /// <summary>
    /// A link in documentation, stored as an ordinary Markdown link with a short scheme naming its kind, such as
    /// <c>[Crate](asset:&lt;guid&gt;)</c> or <c>[Player](type:Game.Player)</c>. It names its target, not a page, so
    /// it works in the editor before any export, and the export rewrites it for the documentation site.
    /// </summary>
    /// <remarks>
    /// Type and member names are DocFX uids without the parameter list: nested types joined with <c>.</c>, generic
    /// types with their arity (<c>Pool`1</c>), constructors as <c>#ctor</c>. Overloads share one link. This is a saved
    /// format: change it only with a migration.
    /// </remarks>
    internal readonly struct Link : IEquatable<Link>
    {
        private Link(LinkKind kind, string target)
        {
            Kind = kind;
            Target = target;
        }

        public LinkKind Kind { get; }

        /// <summary>What follows the scheme: a GUID with an optional file id, a type or member name, or a path.</summary>
        public string Target { get; }

        /// <summary>The URL written into Markdown.</summary>
        public string Url => Scheme(Kind) + ":" + Target;

        public static bool TryParse(string url, out Link link)
        {
            link = default;
            int colon = url?.IndexOf(':') ?? -1;
            if (colon <= 0 || colon == url.Length - 1)
            {
                return false;
            }

            string target = url.Substring(colon + 1);
            switch (url.Substring(0, colon))
            {
                case "asset":
                    if (!TryParseAsset(target, out _))
                    {
                        return false;
                    }

                    link = new Link(LinkKind.Asset, target);
                    return true;
                case "type":
                    link = new Link(LinkKind.Type, target);
                    return true;
                case "member":
                    link = new Link(LinkKind.Member, target);
                    return true;
                case "file":
                    link = new Link(LinkKind.File, target.Replace('\\', '/'));
                    return true;
                default:
                    return false;
            }
        }

        public static Link ForDocument(DocumentId id) =>
            new Link(LinkKind.Asset, id.IsAsset ? id.AssetGuid : id.AssetGuid + "/" + id.Key);

        /// <summary>A link to an asset or an object in one, or null with a <paramref name="problem"/> when it can't have one.</summary>
        public static Link? ForObject(Object target, out string problem)
        {
            if (target is Component component)
            {
                target = component.gameObject;
            }

            return DocumentId.TryGet(target, out DocumentId id, out problem) ? ForDocument(id) : null;
        }

        public static Link ForType(Type type) => new Link(LinkKind.Type, NameOf(type));

        public static Link ForMember(MemberInfo member) =>
            new Link(LinkKind.Member, NameOf(member.DeclaringType) + "." + (member is ConstructorInfo ? "#ctor" : member.Name));

        /// <summary>A link to a file, by its path from the project folder.</summary>
        public static Link ForFile(string projectPath) => new Link(LinkKind.File, projectPath.Replace('\\', '/'));

        /// <summary>The documented object an asset link points at.</summary>
        public bool TryGetDocument(out DocumentId id)
        {
            id = default;
            return Kind == LinkKind.Asset && TryParseAsset(Target, out id);
        }

        /// <summary>A type's name in links: its full name with nested types joined by a dot.</summary>
        public static string NameOf(Type type) => type.FullName?.Replace('+', '.') ?? type.Name;

        public bool Equals(Link other) => Kind == other.Kind && Target == other.Target;

        public override bool Equals(object obj) => obj is Link other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, Target);

        public override string ToString() => Url;

        private static string Scheme(LinkKind kind) => kind.ToString().ToLowerInvariant();

        private static bool TryParseAsset(string target, out DocumentId id)
        {
            int slash = target.IndexOf('/');
            string guid = slash < 0 ? target : target.Substring(0, slash);
            string key = slash < 0 ? DocumentId.ASSET_KEY : target.Substring(slash + 1);
            id = default;
            return GUID.TryParse(guid, out GUID parsed) && !parsed.Empty() && guid.Length == 32 && DocumentId.TryParse(guid, key, out id);
        }
    }
}

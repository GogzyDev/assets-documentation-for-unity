using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetsDocumentation
{
    /// <summary>
    /// Identifies a documentable object, even one that isn't loaded, such as an object in a closed scene: the asset that
    /// stores it, and the object within that asset. It doesn't change when the asset is renamed or moved, and it's the
    /// address of an <c>asset:</c> link.
    /// </summary>
    /// <remarks>
    /// <see cref="GlobalObjectId"/> alone isn't stable enough. The same prefab object has a different identifier type in
    /// the Project window than in Prefab Mode, and objects of a nested prefab or a variant are a pair (source object,
    /// prefab instance) in Prefab Mode but one combined file id in the asset. This id uses the combined file id, the one
    /// the asset itself stores, so every view of an object maps to the same documentation. The asset's own object (its
    /// main asset, which for a prefab is its root GameObject) has file id 0.
    /// </remarks>
    public readonly struct DocumentId : IEquatable<DocumentId>
    {
        /// <summary>The key of the asset's own documentation, used as its file name.</summary>
        internal const string ASSET_KEY = "asset";

        private const ulong k_FileIdMask = 0x7FFFFFFFFFFFFFFF;

        internal DocumentId(string assetGuid, ulong fileId)
        {
            AssetGuid = assetGuid;
            FileId = fileId;
        }

        /// <summary>The GUID of the asset that stores the object: the asset itself, its prefab or its scene.</summary>
        public string AssetGuid { get; }

        /// <summary>The object's file id within the asset; 0 for the asset itself.</summary>
        public ulong FileId { get; }

        /// <summary>Whether this is the asset itself rather than an object inside it.</summary>
        public bool IsAsset => FileId == 0;

        /// <summary>The object's key within its asset: <see cref="ASSET_KEY"/> or the file id.</summary>
        internal string Key => IsAsset ? ASSET_KEY : FileId.ToString(CultureInfo.InvariantCulture);

        /// <summary>The id of an asset itself, by its GUID.</summary>
        /// <param name="assetGuid">The asset's GUID, as <c>AssetDatabase.AssetPathToGUID</c> gives it.</param>
        public static DocumentId ForAsset(string assetGuid) => new DocumentId(assetGuid, 0);

        /// <summary>
        /// Reads an id from its <see cref="ToString"/> form, the address of an <c>asset:</c> link:
        /// <c>asset:&lt;guid&gt;</c> for an asset, <c>asset:&lt;guid&gt;/&lt;fileId&gt;</c> for an object in it.
        /// </summary>
        public static bool TryParse(string text, out DocumentId id)
        {
            id = default;
            return text != null && Link.TryParse(text.Trim(), out Link link) && link.TryGetDocument(out id);
        }

        /// <summary>Reads an id back from an asset GUID and a <see cref="Key"/>.</summary>
        internal static bool TryParse(string assetGuid, string key, out DocumentId id)
        {
            if (key == ASSET_KEY)
            {
                id = ForAsset(assetGuid);
                return true;
            }

            bool parsed = ulong.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out ulong fileId) && fileId != 0;
            id = parsed ? new DocumentId(assetGuid, fileId) : default;
            return parsed;
        }

        /// <summary>
        /// Gets the id of <paramref name="target"/>: an asset or folder, or a GameObject in a prefab or a saved scene. A
        /// component gives no id; document its GameObject. Returns false with a <paramref name="problem"/> that says why
        /// when the object can't be documented.
        /// </summary>
        public static bool TryGet(Object target, out DocumentId id, out string problem)
        {
            id = default;
            if (target == null)
            {
                problem = "Nothing is selected.";
                return false;
            }

            if (target is Component)
            {
                problem = "Components aren't documented on their own. Document their GameObject instead.";
                return false;
            }

            if (!TryGetStored(target, out string assetGuid, out ulong fileId))
            {
                problem = target is GameObject gameObject && gameObject.scene.IsValid() && string.IsNullOrEmpty(gameObject.scene.path)
                    ? "This scene hasn't been saved yet. Save it, then document its objects."
                    : "Only objects saved in the project can be documented.";
                return false;
            }

            id = new DocumentId(assetGuid, IsMainAsset(target, new GUID(assetGuid)) ? 0 : fileId);
            problem = null;
            return true;
        }

        /// <summary>
        /// Where <paramref name="target"/>, any object including a component, is stored: its asset's GUID and its
        /// combined file id there, the same in every view of the object. False for an object that isn't saved.
        /// </summary>
        internal static bool TryGetStored(Object target, out string assetGuid, out ulong fileId)
        {
            GlobalObjectId globalId = GlobalObjectId.GetGlobalObjectIdSlow(target);
            if (target == null || globalId.identifierType == 0 || globalId.assetGUID.Empty())
            {
                assetGuid = null;
                fileId = 0;
                return false;
            }

            assetGuid = globalId.assetGUID.ToString();
            fileId = globalId.targetPrefabId == 0
                ? globalId.targetObjectId
                : (globalId.targetObjectId ^ globalId.targetPrefabId) & k_FileIdMask;
            return true;
        }

        // An asset object knows whether it's the main asset. A prefab's root opened in Prefab Mode isn't an asset
        // object, but it is the prefab asset: the root GameObject of anything stored in a prefab.
        private static bool IsMainAsset(Object target, GUID assetGuid)
        {
            if (EditorUtility.IsPersistent(target))
            {
                return AssetDatabase.IsMainAsset(target);
            }

            return target is GameObject gameObject
                && gameObject.transform.parent == null
                && AssetDatabase.GetMainAssetTypeFromGUID(assetGuid) == typeof(GameObject);
        }

        public bool Equals(DocumentId other) => AssetGuid == other.AssetGuid && FileId == other.FileId;

        public override bool Equals(object obj) => obj is DocumentId other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(AssetGuid, FileId);

        public static bool operator ==(DocumentId left, DocumentId right) => left.Equals(right);

        public static bool operator !=(DocumentId left, DocumentId right) => !left.Equals(right);

        /// <summary>The address of an <c>asset:</c> link to the object; <see cref="TryParse(string, out DocumentId)"/> reads it back.</summary>
        public override string ToString() => AssetGuid == null ? string.Empty : Link.ForDocument(this).Url;
    }
}

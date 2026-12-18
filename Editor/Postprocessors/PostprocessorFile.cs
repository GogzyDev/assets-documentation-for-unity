using System;
using System.Collections.Generic;
using UnityEngine;

namespace AssetsDocumentation
{
    /// <summary>
    /// The postprocessors of one asset's documented objects, saved as <c>postprocessors.asset</c> in its companion
    /// folder by Unity's serializer, so postprocessor settings keep Unity's serialization rules and property fields.
    /// </summary>
    /// <remarks>Lives in a file of its own: Unity finds a ScriptableObject's script by its file name.</remarks>
    internal sealed class PostprocessorFile : ScriptableObject
    {
        [SerializeField] private List<PostprocessorList> m_Lists = new List<PostprocessorList>();

        public List<PostprocessorList> Lists => m_Lists;
    }

    /// <summary>The postprocessors of one documented object, in page order.</summary>
    [Serializable]
    internal sealed class PostprocessorList
    {
        [SerializeField] private string m_Key;

        // A type that no longer exists loads as null; its data stays in the file until the user removes it.
        [SerializeReference] private List<DocumentationPostprocessor> m_Postprocessors = new List<DocumentationPostprocessor>();

        public PostprocessorList(string key) => m_Key = key;

        /// <summary>The object's <see cref="DocumentId.Key"/>.</summary>
        public string Key
        {
            get => m_Key;
            set => m_Key = value;
        }

        public List<DocumentationPostprocessor> Postprocessors => m_Postprocessors;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// A ScriptableObject for tests to create assets of, with a field of each kind the fields postprocessor formats.
    /// In a file of its own: Unity finds a ScriptableObject's script by its file name.
    /// </summary>
    internal sealed class FixtureSettings : ScriptableObject
    {
        internal enum Mood
        {
            Calm,
            Angry,
        }

        [Tooltip("How fast it moves.")]
        public float Speed = 2.5f;

        public Mood Temper = Mood.Angry;

        public List<string> Names = new List<string> { "a", "b" };

        public TextAsset Notes;
    }
}

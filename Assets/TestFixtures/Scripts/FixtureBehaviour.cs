using UnityEngine;

namespace AssetsDocumentation.TestFixtures
{
    /// <summary>
    /// A script for tests to add to fixture GameObjects, for postprocessors that describe a component's fields. In a
    /// runtime assembly: Unity can't attach scripts from editor assemblies, which the tests are.
    /// </summary>
    public sealed class FixtureBehaviour : MonoBehaviour
    {
        [Tooltip("Seconds before the lid opens.")]
        public float Delay = 1.5f;
    }
}

using NUnit.Framework;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace AssetsDocumentation.Tests
{
    /// <summary>
    /// Smoke test that proves the test assembly compiles against the package and runs, locally and in CI. Replace it
    /// with real tests once the package has behaviour to protect.
    /// </summary>
    internal sealed class PackageTests
    {
        [Test]
        public void Package_IsInstalledUnderItsName()
        {
            PackageInfo package = PackageInfo.FindForAssetPath("Packages/com.gogzydev.assets-documentation/package.json");

            Assert.That(package, Is.Not.Null);
            Assert.That(package.displayName, Is.EqualTo("Assets Documentation"));
        }
    }
}
